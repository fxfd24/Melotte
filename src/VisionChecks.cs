using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace Orbit {
    partial class Island {
        void CheckPictureGrant() {
            CheckRegionFinder();
            Assert(!DesktopActions.HasPictureContent(new byte[64]) &&
                !DesktopActions.HasPictureContent(new byte[]{255,255,255,0,255,255,255,255}) &&
                DesktopActions.HasPictureContent(new byte[]{22,22,22,0,22,22,120,0}),
                "A uniform capture with unreliable alpha must not reach the model");
            var locator=LocalBrain.ActionLocator;
            Assert(locator.Parse("NO").Missing && locator.Parse("YES [400, 50]").X==.4 &&
                locator.Parse("YES []")==null && locator.Parse("NO [42,56]")==null &&
                locator.Parse("[420, 20]")==null,"Do not turn uncertainty into a position");
            const string click="Нажми на значок лупы в этом окне";
            const string show="Покажи значок лупы в этом окне";
            Assert(LocalBrain.ForTask(show)==LocalBrain.GuideLocator &&
                LocalBrain.ForTask("Where is the search icon?")==LocalBrain.GuideLocator &&
                LocalBrain.ForTask(click)==locator && LocalBrain.ForTask("Press search")==locator,
                "Only requests for a hint can use the pointing locator");
            const string model=VisionModel.Key;
            var app=new DeskApp {Name="Nimbus",Window=new IntPtr(147),Started=304,Pid=91,Current=true};
            var apps=new[]{app};
            var box=new Rect(-800,20,800,400);
            var view=new Scene {Title="Книги",Visual=true,Bounds=box,App=app};
            var button=TransportControl("search","Поиск");
            button.Box=new Rect(-430,190,60,60);
            view.Controls.Add(button);
            var point=PictureTarget.Parse("[500, 500]");
            var permit=new WindowPermit(app,click,true,picture:true);
            var text=new WindowPermit(app,click,true);
            var off=new WindowPermit(app,click,false);
            var locate=new WindowPermit(app,show,true,picture:true);
            var trail=new string[0];
            const string here="Покажи, где здесь кнопка поиска";
            foreach(string phrase in new[]{here,"Нажми здесь на значок лупы","Show me the search button here",
                "Где кнопка поиска?", "Покажи значок загрузки", "Где меню в активном окне?", "Where is the search button?",
                "Где кнопка поиска в Nimbus?", "Покажи кнопку в браузере", "Show me the icon in Nimbus","Найди поиск в Nimbus",
                "Айлби, где кнопка поиска?","В Nimbus покажи значок поиска","Открой Nimbus и покажи кнопку поиска",
                "Покажи кнопку «Фильтр»","In Nimbus show me the search button","Aylbi, please show me the menu"})
                Assert(PictureRequest.FromChat(new TaskText(phrase)),"An explicit window request opens its review directly");
            foreach(string phrase in new[]{"Где находится Париж?","Покажи погоду","Где здесь ошибка в предложении?",
                "Покажи пример кода кнопки","«Покажи здесь кнопку»","Найди «значок»","Не нажимай здесь кнопку",
                "Покажи пример кода кнопки в браузере", "Где ошибка в тексте?", "В Nimbus не нажимай кнопку",
                "Открой пример кода и покажи кнопку в нём","Он написал «Где кнопка поиска?»"})
                Assert(!PictureRequest.FromChat(new TaskText(phrase)),"Ordinary chat or examples cannot trigger window access");
            var labels=new WindowPermit(app,here,false);
            var namedView=new Scene {Title="Книги",Bounds=box,App=app};
            namedView.Controls.Add(button);
            Assert(PictureRequest.NamedControl(labels,namedView,here)==button && !labels.Vision &&
                PictureRequest.NamedControl(labels,namedView,show)==null,"One exact native match needs no picture");
            namedView.Controls.Add(TransportControl("other","Поиск"));
            Assert(PictureRequest.NamedControl(labels,namedView,here)==null,"No shortcut for a duplicate name");
            namedView.Controls.RemoveAt(1);
            namedView.Truncated=true;
            Assert(PictureRequest.NamedControl(labels,namedView,here)==null,"No shortcut in a partial tree");
            Assert(VisionModel.Spec.For(Model.Find(model)) && !VisionModel.Spec.For(Model.Find("Qwen3.5-2B")) &&
                VisionModel.Spec.digest.Length==64 && VisionModel.Spec.Url.StartsWith("https://huggingface.co/") &&
                !ModelStore.HasVisionSpace(2200000000,VisionModel.Spec.size) &&
                ModelStore.HasVisionSpace(3200000000,VisionModel.Spec.size),"Match the paired model and reserve disk space");
            Assert(PictureTarget.Parse(" [] ").Missing && !point.Missing && point.At(box)==new Point(-400,220) &&
                PictureTarget.Parse("[1000,1000]").At(box)==new Point(-1,419),"Handle negative monitor origin and clamp the edge");
            foreach(string invalid in new[]{null,"","100,200","[0,1001]","[10,-1]","[NaN,25]","[0.2,0.3]",
                "[1,2,3]","[1,2] click","[1,2]\n[3,4]","[01,02]","{\"action\":\"send\"}"})
                Assert(PictureTarget.Parse(invalid)==null,"Only a point or an explicit absence is accepted");
            Assert(!text.CanLocate(view,click,model) && !off.CanLocate(view,click,model) &&
                !permit.CanLocate(view,show,model) && !permit.CanLocate(view,click,"ollama") &&
                !permit.CanLocate(view,click,"Qwen3.5-2B") && permit.CanLocate(view,click,model),
                "No upgrade of OCR, refusal, model, task or external runtime");
            text.AllowVision();
            Assert(!text.CanLocate(view,click,model),"Recognition consent cannot promote itself to pixels");
            var open=new AgentPlan(show,trail,apps,null);
            Assert(open.Options.Single().App==app && open.Options[0].Op==Operation.Open &&
                open.Options[0].Review(show),"The focused app is only a suggestion until Start");
            Assert(new AgentPlan(show,trail,new DeskApp[0],null).Options.Single().Op==Operation.Ask,
                "No focused window means ask, never scan");
            var ui=new AgentPlan(click,trail,apps,view,permit);
            Assert(PictureRequest.ShouldLocate(permit,view,click,model,ui),"Search by the icon when its caption differs");
            var proposed=PictureRequest.Resolve(permit,view,click,point.At(box),ui);
            Assert(proposed!=null && proposed.Item==button && proposed.FromPicture && proposed.Review(click,permit) &&
                !Refused(permit,proposed,click),"A point can nominate only a reviewable, invokable UIA button");
            bool refused=false;
            try {DesktopActions.Act(proposed,false,click,CancellationToken.None,permit);}
            catch(InvalidOperationException){refused=true;}
            Assert(refused,"No click before the human decision");
            Assert(ApprovalBody(proposed,click,"","",permit).Contains("«Поиск»") &&
                ApprovalBody(proposed,click,"","",permit).Contains(click),"Show the actual button and original request together");
            Assert(PictureRequest.Resolve(locate,view,show,point.At(box),new AgentPlan(show,trail,apps,view,locate))==null &&
                PictureRequest.Resolve(permit,view,click,new Point(-500,160),ui)==null,
                "Show never means click, and a bare point is not actionable");
            var duplicate=TransportControl("search2","Поиск");
            duplicate.Box=new Rect(-500,190,60,60);
            view.Controls.Add(duplicate);
            Assert(!PictureRequest.VerifiedButton(permit,view,button,click),"No duplicate names");
            duplicate.Name="Открыть";duplicate.Box=button.Box;
            Assert(!PictureRequest.VerifiedButton(permit,view,button,click),"No overlapping controls");
            view.Controls.Remove(duplicate);
            foreach(string label in new[]{"","Отправить","Удалить","Install","Pay"}) {
                button.Name=label;
                Assert(!PictureRequest.VerifiedButton(permit,view,button,click),"No anonymous or consequential actions");
            }
            button.Name="Поиск";button.Enabled=false;
            Assert(!PictureRequest.VerifiedButton(permit,view,button,click),"Disabled control");
            button.Enabled=true;button.Visual=true;
            Assert(!PictureRequest.VerifiedButton(permit,view,button,click),"OCR is not an invokable button");
            button.Visual=false;view.Truncated=true;
            Assert(!permit.CanLocate(view,click,model),"Partial tree");
            view.Truncated=false;
            app.Started++;
            Assert(!permit.CanLocate(view,click,model),"New process cannot reuse the handle");
            app.Started--;
            foreach(string goal in new[]{"Не нажимай кнопку","Нажми Enter","Нажми удалить","Напиши «спасибо»",
                "Нажми отправить","Покажи пароль","Включи музыку","Найди «Антон»","Нажми кнопку и введи код"})
                Assert(!PictureRequest.Relevant(new TaskText(goal)),"An unrelated task cannot trigger a picture");
            var token=CancellationToken.None;
            using(var pixels=new System.Drawing.Bitmap(800,400)) {
                using(var first=new WindowPicture(pixels,-800,20,view,permit,click,token)) {
                    first.LiveCheck=delegate {};
                    var image=first.Take(model);
                    try {
                        Assert(image.Length>32 && first.Length==0,"One frame held only in memory");
                        first.RememberArea(image,point);
                        var body=LocalBrain.PictureBody("Покажи «лупу»\n[]",image);
                        var request=Encoding.UTF8.GetString(body);
                        Assert(request.Contains("data:image/png;base64,") && request.Contains("Покажи") &&
                            !request.Contains("Книги") && !request.Contains("Поиск"),"No title, controls or labels in the prompt");
                        Array.Clear(body,0,body.Length);
                    } finally {Array.Clear(image,0,image.Length);}
                    refused=false;
                    try {first.Take(model);} catch(InvalidDataException){refused=true;}
                    Assert(refused,"One use of the encoded screenshot");
                    pixels.SetPixel(12,10,System.Drawing.Color.White);
                    var review=first.Reviewed;
                    using(var same=new WindowPicture(pixels,-800,20,view,permit,click,token))
                        Assert(first.Unchanged(same,point) && !first.Unchanged(same,PictureTarget.Parse("[100,100]")) &&
                            review.Matches(same) && review.Hits(button),
                            "The clock outside the target can change");
                    pixels.SetPixel(400,200,System.Drawing.Color.Red);
                    using(var changed=new WindowPicture(pixels,-800,20,view,permit,click,token))
                        Assert(!first.Unchanged(changed,point) && !review.Matches(changed),
                            "Changed pixels invalidate both the response and later confirmation");
                    view.Title="Другая вкладка";
                    refused=false;
                    try {first.Validate(model);} catch(InvalidDataException){refused=true;}
                    Assert(refused,"Changing the title revokes a result");
                    view.Title="Книги";
                }
                refused=false;
                try {using(var ignored=new WindowPicture(pixels,-800,20,view,permit,click,new CancellationToken(true))) {}}
                catch(OperationCanceledException){refused=true;}
                Assert(refused,"Cancel before capture");
                using(var last=new WindowPicture(pixels,-800,20,view,permit,click,token)) {
                    permit.EndVision();refused=false;
                    try {last.Take(model);} catch(InvalidDataException){refused=true;}
                    Assert(refused,"Stop during inference revokes all access");
                }
            }
        }

        void CheckRegionFinder() {
            Assert(ColorRegions.Read("Выбирай по одному красному квадрату за раз")!=null &&
                ColorRegions.Read("Выбери красный квадрат за кругом")==null &&
                ColorRegions.Read("Покажи зелёный прямоугольник за окном")==null,
                "A time interval is not a spatial relation");
            Assert(ColorRegions.Read("Покажи красную и синюю точку")==null &&
                ColorRegions.Read("Выбери фиолетовый круг справа")==null &&
                ColorRegions.Read("Покажи красный круг с галочкой")==null &&
                ColorRegions.Read("Покажи кнопку с красным кругом")==null &&
                ColorRegions.Read("Click the red circle in the corner")==null &&
                ColorRegions.Read("Покажи зелёную плитку «Камера»")==null &&
                ColorRegions.Read("Покажи фильтр")==null,"Ambiguous or relational commands require the model");
            var token=CancellationToken.None;
            using(var image=new System.Drawing.Bitmap(466,279)) {
                using(var g=System.Drawing.Graphics.FromImage(image)) {
                    g.Clear(System.Drawing.Color.White);
                    g.FillEllipse(System.Drawing.Brushes.Crimson,201,128,54,54);
                    g.FillRectangle(System.Drawing.Brushes.Crimson,80,40,39,39);
                    g.FillRectangle(System.Drawing.Brushes.ForestGreen,170,45,63,29);
                    g.FillEllipse(System.Drawing.Brushes.SteelBlue,92,181,31,31);
                }
                var bounds=new Rect(0,0,image.Width,image.Height);
                var margin=PictureTarget.Center(133d/466,196d/279);
                var corrected=IconFocus.Hint(image,margin,token).At(bounds);
                var middle=PictureTarget.Center(107d/466,196d/279);
                Assert((corrected-new Point(108,196)).Length<2 && IconFocus.Hint(image,middle,token)==middle,
                    "A hint may move out of empty padding, never away from ink");
                var diagonal=PictureTarget.Center(129d/466,175d/279);
                Assert(IconFocus.Hint(image,diagonal,token)==diagonal,"Do not jump into a different row or column");
                using(var g=System.Drawing.Graphics.FromImage(image)) g.FillRectangle(System.Drawing.Brushes.SteelBlue,143,185,24,24);
                Assert(IconFocus.Hint(image,margin,token)==margin,"No adjustment between equally close symbols");
                var circle=ColorRegions.Read("Покажи красный круг");
                var hit=circle.Find(image,token);
                Assert(hit!=null && (hit.At(bounds)-new Point(228,155)).Length<2,"Color plus shape, not first matching color");
                Assert((ColorRegions.Read("Find the green rectangle").Find(image,token).At(bounds)-new Point(201,60)).Length<2,
                    "English, different aspect and geometry");
                Assert(ColorRegions.Read("Нажми на оранжевый ромб").Find(image,token)==null,"No matching geometry hands off to sight");
                using(var g=System.Drawing.Graphics.FromImage(image)) g.FillEllipse(System.Drawing.Brushes.Red,332,125,24,24);
                Assert(circle.Find(image,token).Missing &&
                    !ColorRegions.Read("Покажи любой красный круг").Find(image,token).Missing,"Multiple matches require explicit choice");
            }
        }

        void CheckSightCards() {
            const string goal="Покажи, где здесь кнопка поиска";
            var app=new DeskApp {Name="Библиотека",Process="Библиотека",Pid=1,Started=4,Window=new IntPtr(22),Current=true};
            var open=new DeskAction {Op=Operation.Open,App=app};
            var notes=new DeskApp {Name="Заметки",Process="Заметки",Pid=2,Started=5,Window=new IntPtr(23)};
            var privateApp=new DeskApp {Name="Password",Process="Password",Pid=3,Started=8,Window=new IntPtr(24)};
            var alias=new DeskApp {Name="Editor",Process="Editor",Pid=6,Started=2,Window=new IntPtr(25),Path="other"};
            var choices=DesktopActions.ForPicker(new[]{notes,app,null,alias,privateApp,notes,new DeskApp()},app.Window);
            Assert(choices.Length==2 && choices[0]==app && choices[1]==notes,"Only distinct open applications may be proposed");
            var picker=flight=new Flight {Opening=true,Step=1,Sight=WindowSight.Picture,ProposalGoal=goal,
                Proposal=new DeskAction {Op=Operation.Open},Approval=new TaskCompletionSource<string>()};
            Review("Доступ к окну",goal,"Выбери окно","Начать",Orbi.Mood.Review);
            DrawWindowList(picker,choices,"Выбери программу. Содержимое окна станет доступно только после твоего подтверждения.");
            Snapshot("vision-windows");
            Assert(reviewPage.Height<360 && Canvas.GetTop(chooseArea)+chooseArea.Height<=Canvas.GetTop(returnButton),
                "Short window lists do not leave a blank page below the choices");
            ApproveStep();
            Assert(!picker.Approval.Task.IsCompleted && picker.Permit==null && picker.Choosing &&
                applyPlan.Visibility!=Visibility.Visible,"An empty selection cannot approve a task");
            ProposeWindow(picker,notes,"");
            Assert(!picker.Approval.Task.IsCompleted && !picker.Choosing && picker.Proposal.App==notes &&
                draftBox.Text.Contains("Заметки") && !picker.ShowPicture && changeWindow.IsVisible==reviewTitle.IsVisible,
                "Changing window requires an explicit Start");
            StopFlight();
            ProposeWindow(picker,app,"");
            Assert(picker.Approval.Task.IsCanceled && picker.Proposal.App==notes,"Stale picker loses access after Stop");
            picker.Stop.Dispose();NewChat();
            const string fill="Заполни город «Минск» и сезон «Весна»";
            var form=new WindowPermit(notes,fill,false);
            var sheet=new Scene {Title="Выставка",App=notes,Bounds=new Rect(0,0,600,400)};
            foreach(var name in new[]{"Город","Сезон"}) sheet.Controls.Add(new ControlView {
                Name=name,Kind="Edit",Key=name,Value="",Enabled=true,Edit=true,
                Box=new Rect(20,20+sheet.Controls.Count*60,180,40)});
            var action=new AgentPlan(fill,new string[0],new[]{notes},sheet,form).Options.Single();
            var fields=flight=new Flight {Step=2,Permit=form,Approval=new TaskCompletionSource<string>()};
            Review("Заполнить поля?",ApprovalBody(action,fill,"","",form),ApprovalNote(action,fill,form),"Заполнить",Orbi.Mood.Review);
            Snapshot("vision-fields");
            Assert(draftBox.Text.Contains("Минск") && draftBox.Text.Contains("Весна") &&
                sightChoice.Visibility!=Visibility.Visible && changeWindow.Visibility!=Visibility.Visible,"Group review is self-contained");
            StopFlight();
            Assert(fields.Approval.Task.IsCanceled && form.CompletedFields==0,"Stop before the first field");
            fields.Stop.Dispose();NewChat();
            foreach(var kind in new[]{WindowSight.Download,WindowSight.Picture}) {
                var run=flight=new Flight {Opening=true,Step=1,Sight=kind,Proposal=open,ProposalGoal=goal};
                sightChoice.IsEnabled=true;
                Review("Доступ к окну",ApprovalBody(open,goal,"",""),ApprovalNote(open,goal),"Начать",Orbi.Mood.Review);
                Snapshot(kind==WindowSight.Download?"vision-setup":"vision-access");
                Assert(!run.WithoutImage && !run.ReadImage && !run.ShowPicture && run.Permit==null &&
                    sightNote.Text.Contains("окна") && sightNote.ActualHeight<=47 &&
                    (kind==WindowSight.Download)==sightNote.Text.Contains("Hugging Face") &&
                    Canvas.GetTop(sightNote)+sightNote.ActualHeight<=Canvas.GetTop(applyPlan),"Vision on the Start card, no access yet");
                if(kind==WindowSight.Download) {
                    sightChoice.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Assert(run.WithoutImage && !sightNote.Text.Contains("Hugging Face"),"Opt out of download and image");
                }
                run.Approval=new TaskCompletionSource<string>();
                ApproveStep();
                Assert(run.Approval.Task.IsCompleted && run.ShowPicture==(kind==WindowSight.Picture) &&
                    run.ReadImage==run.ShowPicture && !run.Opening,"One decision, only for this run");
                run.Permit=new WindowPermit(app,goal,run.ReadImage,picture:run.ShowPicture);
                StopFlight();
                Assert(!run.Permit.Picture && !run.Permit.Vision && run.Stop.IsCancellationRequested,"Stop revokes the grant");
                run.Stop.Dispose();NewChat();
            }
        }
    }
}
