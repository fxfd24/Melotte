using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Threading;
using System.Windows.Media;

namespace Orbit {
    partial class Island {
        sealed class Flight {
            public readonly CancellationTokenSource Stop=new CancellationTokenSource();
            public TaskCompletionSource<string> Approval;
            public readonly List<string> Trail=new List<string>();
            public bool Ask,Asked,Compact,Escape,Opening,ReadImage,Briefed,LostFocus;
            public WindowSight Sight;
            public bool Choosing;
            public DeskAction Proposal;
            public string ProposalGoal;
            public bool WithoutImage,ShowPicture,Looked;
            public AgentOverlay Overlay;
            public void Cancel() {
                Stop.Cancel();ReleaseScreen();
                if(Permit!=null) Permit.EndVision();
                if(Approval!=null) Approval.TrySetCanceled();
            }
            public void ReleaseScreen() {
                if(Overlay==null) return;
                Overlay.Dispose();Overlay=null;
            }
            public DeskApp Window;
            public WindowPermit Permit;
            public int Step;
            public Orbi.Mood State=Orbi.Mood.Looking;
            public string LastInput="",LastTarget="";
        }
        Flight flight;
        Canvas working;
        TextBlock progressTitle,progressCaption,progressState;
        Orbi workPlanet;
        RingPointer workPointer;
        FrameworkElement workSignal;
        Button workStop;
        readonly MotionClock progressTimer=new MotionClock();
        double progressEpoch;
        bool Observing {get{return flight!=null && flight.Compact;}}
        void MakeProgress() {
            progressTimer.Stop();progressTimer.Tick-=AdvanceProgress;progressTimer.Tick+=AdvanceProgress;
            working=UI.Box(dashboard,17,0,360,136);
            var head=UI.Box(working,0,9,360,46);
            head.Background=UI.Clear;DragHandle(head,false);
            workPlanet=UI.Put(head,new Orbi(true),-9,2);
            workPlanet.RenderTransform=new ScaleTransform(.94,.94);
            UI.Text(head,"Айлби",49,-1,154,19.5,UI.White,true);
            progressState=UI.Text(head,"Смотрю",50,24,189,12.5,Accent,true);
            AutomationProperties.SetLiveSetting(progressState,AutomationLiveSetting.Polite);
            workStop=UI.Button(head,271,4,89,38,"■   Стоп","Остановить задачу",EditCommand,UI.Tone("#482637","#FCE4E7"));
            workStop.Foreground=UI.Tone("#FFB1BE","#942D4A");
            UI.Panel(working,0,60,360,60,18,UI.Tone("#161A26","#ECF3FF"));
            UI.Panel(working,11,72,36,36,18,UI.Tone("#30294A","#E7DFFF"));
            workSignal=UI.Put(working,UI.Icon("pulse",20,UI.Tone("#94DCFF","#12589D")),19,80);
            progressTitle=UI.Text(working,"",57,66,286,15,UI.White,true);
            progressCaption=UI.Text(working,"",57,92,286,12.5,UI.Grey);
            workPointer=UI.Put(working,new RingPointer(Accent){Width=360,Height=136,Opacity=0},0,0);
            UI.Show(working,false);
        }
        void ProgressFrame(double phase) {
            workPointer.Frame(workPlanet,new Point(19.2,31.68+workPlanet.Lift*.412),new Point(21.3,80),phase,.77,26.35/.77);
            if(!CursorMotion) workPlanet.Departure=0;
        }
        void AdvanceProgress(object sender,EventArgs e) {
            if(!Observing || !IsVisible || !working.IsVisible) {EndProgress();return;}
            double t=CursorMotion?(Now-progressEpoch)/.78:1;
            ProgressFrame(Math.Min(1,t));
            if(t>=1) progressTimer.Stop();
        }
        void EndProgress() {
            progressTimer.Stop();
            workPointer.Reset(workPlanet);
        }
        void SetProgressFace() {
            if(workPlanet==null) return;
            workPlanet.Set(Model.Neural(BrainKey),Observing?flight.State:Orbi.Mood.Ready,
                FaceMotion && expanded && page==Page.Agent && Observing && IsVisible);
        }
        void CompactFlight(bool compact) {
            if(flight!=null) flight.Compact=compact;
            UI.Show(panelHead,page!=Page.Agent);
            if(compact) {
                EndTour();
                progressEpoch=Now;
                UI.Show(workSignal,flight.Briefed);
                if(flight.Briefed) EndProgress();
                else if(CursorMotion && !checking && IsVisible) {ProgressFrame(0);progressTimer.Start();}
                else ProgressFrame(1);
            } else EndProgress();
            UI.Show(working,compact);
            UI.Show(assistant,!compact && page==Page.Agent);
            if(expanded && page==Page.Agent) Retarget();
            AnimateAgent();
        }
        void Busy(Flight run,string text,Orbi.Mood state=Orbi.Mood.Looking) {
            if(flight!=run) return;
            run.State=state;progressTitle.Text=text;
            progressState.Text=state==Orbi.Mood.Planning?"Думаю":state==Orbi.Mood.Acting?"Делаю":
                state==Orbi.Mood.Waiting?"Жду изменений":"Смотрю";
            progressCaption.Text="Шаг "+Math.Min(run.Step,AgentPlan.Limit)+(run.Escape?"   ·   Esc для остановки":"   ·   Действия");
            if(!run.Compact) CompactFlight(true);
            else SetProgressFace();
        }
        void CheckScreen() {
            var run=flight;
            if(run==null || run.Overlay==null || run.Overlay.Active) return;
            run.LostFocus=!run.Stop.IsCancellationRequested;
            run.Cancel();
        }
        async Task ShowScreen(Flight run,DeskAction next) {
            var token=run.Stop.Token;
            token.ThrowIfCancellationRequested();
            var app=run.Window;
            if(run.Overlay==null) {
                if(!await Task.Run(()=>DesktopActions.Restore(app,token),token))
                    throw new InvalidDataException("Сменилось активное окно. Действие остановлено.");
                token.ThrowIfCancellationRequested();
                if(flight!=run || !Observing || !workPlanet.IsVisible) throw new OperationCanceledException();
                try {run.Overlay=new AgentOverlay(app.Window,dpi,map.Scale,workPlanet,CursorMotion,token);}
                catch(InvalidOperationException) {throw new InvalidDataException("Не получилось включить указатель. Действие остановлено.");}
            }
            if(next!=null) await run.Overlay.Aim(next);
            else {
                RECT box;
                if(!GetWindowRect(app.Window,out box) || box.Left>=box.Right || box.Top>=box.Bottom)
                    throw new InvalidDataException("Не вижу границы окна.");
                var inside=Rect.Intersect(AgentOverlay.DisplayOf(app.Window),new Rect(new Point(box.Left,box.Top),new Point(box.Right,box.Bottom)));
                if(inside.IsEmpty) throw new InvalidDataException("Окно за пределами экрана.");
                await run.Overlay.Aim(new Point(inside.X+inside.Width*.42,inside.Y+Math.Min(inside.Height*.3,50*dpi)));
            }
        }
        void StopFlight() {
            var run=flight;
            if(run==null) return;
            HideWindowChoice();
            flight=null;ai=null;
            if(run.Escape) UnregisterHotKey(hwnd,101);
            run.Cancel();
            CompactFlight(false);
        }
        void ApproveStep() {
            var run=flight;
            if(run==null || run.Approval==null || run.Compact || run.Choosing || !applyPlan.IsEnabled ||
                run.Proposal!=null && run.Proposal.App==null) return;
            string answer=run.Ask?clarification.Text.Trim():"OK";
            if(answer.Length==0) {clarification.Focus();return;}
            // Freeze the visible choice at the keystroke. A different task or
            // window gets a new card. Nothing is stored in user preferences.
            if(run.Opening) {
                run.ReadImage=OfferVision && !run.WithoutImage;
                run.ShowPicture=run.ReadImage && run.Sight!=WindowSight.Labels;
                run.Opening=false;
                changeWindow.IsEnabled=false;
                sightChoice.IsEnabled=false;
            }
            applyPlan.IsEnabled=false;
            run.Approval.TrySetResult(answer);
        }
        async Task<string> Permission(Flight run,string title,string detail,string note,string button,bool ask=false) {
            var token=run.Stop.Token;
            token.ThrowIfCancellationRequested();
            run.ReleaseScreen();
            run.Ask=ask;
            run.Approval=new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            CompactFlight(false);
            Review(title,detail,note,button,Orbi.Mood.Review,ask);
            if(run.Opening && run.Proposal!=null && run.Proposal.App==null) ChooseWindow();
            string reply=await run.Approval.Task;
            run.Approval=null;run.Briefed=true;run.Proposal=null;run.ProposalGoal=null;
            token.ThrowIfCancellationRequested();
            if(flight!=run || page!=Page.Agent || !expanded || reviewBrain!=BrainKey || original!=phraseBox.Text)
                throw new OperationCanceledException();
            Busy(run,"Проверяю окно…");
            await Task.Delay(Motion?260:40,token);
            for(int i=0;i<60 && Keyboard.IsKeyDown(Key.Return);i++) await Task.Delay(20,token);
            if(Keyboard.IsKeyDown(Key.Return)) throw new InvalidDataException("Отпусти Enter и повтори просьбу.");
            return reply;
        }
        static string ApprovalBody(DeskAction action,string goal,string target,string entered,WindowPermit permit=null) {
            if(permit!=null && permit.FieldReview(action))
                return action.View.App.Name+"  ·  "+action.View.Title+"\n\n"+permit.FieldSummary;
            if(action.FromPicture) return action.View.App.Name+"\nКнопка «"+action.Item.Name+"»\n\n"+goal;
            if(permit!=null && permit.Submission(action) && permit.HasDraft) {
                var draft=permit.CheckedDraft(action.View);
                if(draft==null) throw new InvalidDataException("Черновик изменился. Отправка остановлена.");
                if(permit.Text.ExactDraft)
                    return action.View.App.Name+"\nКому · "+action.View.Title+"\nТекст · «"+draft.Value+"»";
                string name=permit.Text.Recipient;
                if(name.Length==0) name=action.View.VisibleSelection;
                if(name.Length==0) name=target;
                return action.View.App.Name+"  ·  "+(name.Length>0?name:action.View.Title)+
                    (name.Length>0 && action.View.Title!=name?"\n"+action.View.Title:"")+"\n\n«"+draft.Value+"»";
            }
            if(action.Op==Operation.Open) {
                if(action.App==null) return goal;
                var message=new TaskText(goal);
                if(message.Addressed) return action.Detail+"\nКому · "+message.Recipient+"\nТекст · «"+message.Payload+"»";
                return action.Detail+"\n\n"+goal;
            }
            if(action.Op==Operation.Scan) return action.View.App.Name+"\nПрочитать текст изображения окна средствами Windows? Снимок останется в памяти этого ПК.";
            if(action.Op==Operation.Ask) return action.Argument;
            string detail=action.Detail;
            if(action.MaySubmit && target.Length>0 && !detail.Contains(target)) detail+="\nПоследний выбор  ·  "+target;
            if(action.Op==Operation.Click && entered.Length>0) detail+="\nВведено  ·  «"+entered+"»";
            return detail;
        }
        static string ApprovalNote(DeskAction action,string goal=null,WindowPermit permit=null) {
            if(permit!=null && permit.FieldReview(action))
                return "Проверь все значения. Айлби заполнит только эти пустые поля без отправки.";
            if(action.Op==Operation.Open && action.App==null) return "Выбери окно для этой задачи.";
            if(action.OpensOnly(goal))
                return "Только открою приложение. Содержимое окна читать не буду.";
            if(action.Op==Operation.Open && new TaskText(goal).Fields!=null)
                return "Проверю поля без снимка. Перед вводом покажу весь список.";
            if(action.Op==Operation.Open && new TaskText(goal).RequestedTab!="")
                return "Проверю открытые вкладки и выберу указанную без снимка. Новую открывать не буду.";
            if(action.FromPicture)
                return "Проверь название. Айлби нажмёт эту кнопку один раз и остановится.";
            if(permit!=null && permit.ConfirmField(action))
                return "Айлби показал поле без подписи. Проверь его перед вводом. Отправка требует отдельного решения.";
            if(permit!=null && permit.HasDraft && permit.Submission(action))
                return action.Op==Operation.Enter?"Проверь адресата и текст. Айлби нажмёт Enter в этом поле один раз.":
                    "Проверь адресата и текст. Айлби нажмёт «Отправить» один раз.";
            var playback=action.Op==Operation.Open?PlaybackGoal.Read(goal):null;
            if(playback!=null)
                return "Разреши прочитать окно, "+(playback.Destination(action.App)==""?"":"выбрать указанную вкладку, ")+
                    "один раз нажать «"+playback.Button+"» и проверить плеер.";
            if(action.Op==Operation.Open && PictureRequest.Indicate(new TaskText(goal)))
                return "Покажу, где находится цель. Ничего нажимать и вводить не буду.";
            if(action.Op==Operation.Open) return new TaskText(goal).ExactDraft?
                "Айлби проверит окно, найдёт адресата и подготовит черновик. Для отправки спросит ещё раз.":
                "Айлби сможет читать окно, искать и открывать точные совпадения. Ввод текста потребует подтверждения.";
            if(action.Op==Operation.Scan) return "Модель получит только подписи. Для нажатия потребуется отдельное разрешение.";
            if(action.Op==Operation.Enter && action.Item.Search)
                return "Проверь запрос. Приложение может отправить его в интернет.";
            if(action.Op==Operation.Click && permit!=null && permit.Playback!=null)
                return "Проверь окно и кнопку. Айлби нажмёт её один раз.";
            if(action.MaySubmit) return "Проверь окно, адресата и текст. Это действие может отправить данные.";
            return "Проверь, в какое поле попадёт текст. Он может стать виден другим.";
        }
        static string AuthorizeLabel(DeskAction action,string goal=null) {
            if(action.OpensOnly(goal)) return "Открыть";
            if(action.FromPicture) return "Нажать один раз";
            switch(action.Op) {
                case Operation.Open:return new TaskText(goal).ExactDraft?"Подготовить":"Начать";
                case Operation.Type:return "Ввести текст";
                case Operation.Scan:return "Прочитать окно";
                case Operation.Ask:return "Продолжить";
                case Operation.Enter:return "Передать Enter";
                default:return "Разрешить нажатие";
            }
        }
        async void StartFlight(string goal) {
            if(checking || flight!=null || !Model.Neural(BrainKey) || !expanded || page!=Page.Agent) return;
            await RunWindowTask(goal);
        }
        async Task RunWindowTask(string goal) {
            var intent=new TaskText(goal);
            var run=flight=new Flight();
            ai=run.Stop;
            run.Escape=RegisterHotKey(hwnd,101,0x4000,0x1B);
            var token=run.Stop.Token;
            string key=BrainKey;
            // WM_ACTIVATE reports the previous foreground window. This is a
            // routing hint only. Inspect its live identity and ask on every task.
            var start=PreviousHandle();
            run.Step=1;AssistantStatus(null);
            Busy(run,"Ищу приложения…");
            string result="Достигнут предел шагов. Проверь результат в приложении.";
            bool finished=false,verified=false;
            bool keepFocus=false;
            try {
                var apps=await Task.Run(()=>DesktopActions.Discover(goal,start,token),token);
                DeskApp app=null;
                bool scan=false;
                int waiting=0,unready=0;
                var performed=new HashSet<string>();
                for(run.Step=1;run.Step<=AgentPlan.Limit || run.Permit!=null && run.Permit.Submitted;run.Step++) {
                    token.ThrowIfCancellationRequested();
                    Busy(run,app==null?"Выбираю программу…":"Читаю окно…");
                    Scene scene=null;
                    if(app!=null) {
                        if(run.Overlay==null) await ShowScreen(run,null);
                        scene=await Task.Run(delegate {
                            if(!DesktopActions.Restore(app,token)) throw new InvalidDataException("Сменилось активное окно. Продолжи вручную.");
                            return DesktopActions.Observe(app,scan,token,run.ReadImage && !run.ShowPicture);
                        },token);
                    }
                    token.ThrowIfCancellationRequested();
                    if(scene!=null && scene.Visual) scan=true;
                    if(run.Permit!=null && run.Permit.Submitted) {
                        // A single attempt is final, even when the result is ambiguous.
                        finished=verified=run.Permit.DraftCleared(scene);
                        result=finished?"Поле сообщения очистилось. Проверь статус отправки в приложении.":
                            "Проверь результат в приложении. Повторно отправлять не буду.";
                        break;
                    }
                    if(run.Permit!=null && run.Permit.HasDraft && run.Permit.Text.ExactDraft) {
                        if(run.Permit.CheckedDraft(scene)==null) {
                            result="Не удалось сверить введённый текст и адресата. Проверь черновик в приложении.";break;
                        }
                        if(!run.Permit.Text.Send) {
                            finished=verified=true;result="Черновик готов. Текст совпадает с твоей просьбой.";break;
                        }
                    }
                    if(run.Permit!=null) {
                        var reason=run.Permit.ManualReason(scene);
                        if(reason!=null) {
                            // A title can update before its editor. Re-observe the same
                            // window briefly. Ambiguous or occupied fields stop at once.
                            if(++unready<=2 && run.Step<AgentPlan.Limit && run.Permit.WaitForEditor(scene)) {
                                Busy(run,"Жду поле сообщения…",Orbi.Mood.Waiting);
                                await Task.Delay(350,token);continue;
                            }
                            result=reason;break;
                        }
                        unready=0;
                    }
                    var plan=new AgentPlan(goal,run.Trail,apps,scene,run.Permit);
                    if(plan.NeedsModel) Busy(run,"Выбираю следующий шаг…",Orbi.Mood.Planning);
                    int step=run.Step;
                    var log=new Progress<string>(text=>{
                        if(flight==run && run.Compact && run.Step==step && run.State==Orbi.Mood.Planning) progressTitle.Text=text;
                    });
                    DeskAction action;
                    var named=scene==null?null:PictureRequest.NamedControl(run.Permit,scene,goal);
                    if(named!=null)
                        action=await PointToControl(run,scene,named,goal,key);
                    else if(scene!=null && !run.Looked && PictureRequest.ShouldLocate(run.Permit,scene,goal,key,plan))
                        action=await FindInWindow(run,scene,apps,goal,key,log);
                    else if(scene!=null && PictureRequest.Indicate(run.Permit.Text)) {
                        result=run.WithoutImage?"Без снимка не удалось показать цель. Окно осталось без изменений.":
                            "Для поиска по картинке нужна локальная Qwen 3.5 4B, свободная память и полное окно.";
                        break;
                    } else action=await plan.Next(plan.NeedsModel?Brain:null,key,log,token);
                    token.ThrowIfCancellationRequested();
                    if(app==null && run.Permit==null && !intent.Refusal &&
                        (action==null || action.Op==Operation.Ask && !run.Asked) &&
                        (PictureRequest.Relevant(intent) || PlaybackGoal.Read(goal)!=null ||
                        !intent.Negated && !intent.ReadOnly && !intent.UnclearSymbol))
                        action=new DeskAction {Op=Operation.Open};
                    if(action==null) {result="Модель не выбрала допустимый шаг. Уточни задачу.";break;}
                    if(action.Op==Operation.Done || action.Op==Operation.Stop) {
                        result=action.Argument;finished=action.Op==Operation.Done;verified=action.Observed;break;
                    }
                    if(action.Op==Operation.Wait) {
                        bool player=run.Permit!=null && run.Permit.Playback!=null;
                        if(++waiting>(player?4:2)) {
                            result=!player?"Изменений не видно. Проверь приложение.":run.Permit.Pressed!=null?
                                "Не увидел смену кнопки. Проверь плеер. Повторно нажимать не буду.":
                                "Не вижу доступной кнопки плеера. Открой его на экране и повтори просьбу.";
                            break;
                        }
                        Busy(run,action.Argument.Length>0?action.Argument:"Жду ответа приложения…",Orbi.Mood.Waiting);
                        if(waiting==1) run.Trail.Add(action.Text);
                        await Task.Delay(player?Math.Min(1100,waiting*300):900,token);continue;
                    }
                    waiting=0;
                    if(action.Op==Operation.Ask && run.Asked) {
                        result="Не удалось определить одну цель. Открой нужный элемент и повтори просьбу.";break;
                    }
                    if(action.Op==Operation.Scan && run.WithoutImage) {
                        result="Среди элементов Windows цель не нашлась. Снимок не делал.";break;
                    }
                    bool submit=run.Permit!=null && run.Permit.Submission(action) && run.Permit.HasDraft;
                    if(run.Permit!=null && action.Item!=null) run.Permit.CheckStep(action,goal);
                    bool review=action.Review(goal,run.Permit);
                    if(review) {
                        bool field=run.Permit!=null && run.Permit.ConfirmField(action);
                        if((submit || field) && run.Overlay!=null && run.Overlay.Active) {
                            Busy(run,field?"Показываю поле…":"Проверяю перед отправкой…",Orbi.Mood.Looking);
                            await run.Overlay.Aim(action,false);
                        }
                        run.Opening=action.Op==Operation.Open;
                        run.Proposal=run.Opening?action:null;
                        run.ProposalGoal=run.Opening?goal:null;
                        if(run.Opening) {
                            run.Sight=Models.SightFor(key,goal);
                            run.WithoutImage=false;run.Looked=false;
                            sightChoice.IsEnabled=true;
                        }
                        string title=action.Op==Operation.Ask?"Вопрос Айлби":run.Opening?"Доступ к окну":"Шаг "+run.Step+"   ·   "+action.Text;
                        if(action.FromPicture) title="Нажать эту кнопку?";
                        if(submit) title="Отправить сообщение?";
                        if(field) title="Ввести в это поле?";
                        bool form=run.Permit!=null && run.Permit.FieldReview(action);
                        if(form) title="Заполнить поля?";
                        string reply=await Permission(run,title,ApprovalBody(action,goal,run.LastTarget,run.LastInput,run.Permit),
                            ApprovalNote(action,goal,run.Permit),
                            submit?"Отправить":form?"Заполнить":AuthorizeLabel(action,goal),action.Op==Operation.Ask);
                        if(action.Op==Operation.Ask) {
                            if(run.Permit!=null && run.Permit.HasDraft) {
                                result="Черновик остался в приложении. Проверь текст перед новой задачей.";break;
                            }
                            if(!intent.AcceptsClarification(reply)) {
                                result="Задача остановлена. Если нужны изменения, отредактируй просьбу.";break;
                            }
                            run.Asked=true;
                            run.Trail.Add("Уточнение пользователя: "+AgentPlan.Short(reply,200));
                            if(!intent.ExactDraft) goal=planned+"\nУточнение: "+AgentPlan.Short(reply,200);
                            if(app==null) apps=await Task.Run(()=>DesktopActions.Discover(goal,start,token),token);
                            if(app!=null) {
                                run.ShowPicture=false;
                                run.Permit=new WindowPermit(app,goal,run.Permit.Vision,false);
                            }
                            continue;
                        }
                    }
                    if(action.Op==Operation.Scan) {run.Permit.AllowVision();scan=true;run.Trail.Add(action.Text);continue;}
                    string mark=action.Op+"|"+(action.Op==Operation.Open?action.App.Name:scene.App.Name+"|"+scene.Title+"|"+action.Item.Signature+"|"+action.Argument);
                    if(action.Op!=Operation.Up && action.Op!=Operation.Down && !performed.Add(mark)) {
                        result="Модель повторила прежний шаг. Остановился, чтобы не выполнить его дважды.";break;
                    }
                    double began=Now;
                    Busy(run,action.Text,Orbi.Mood.Acting);
                    if(action.Item!=null) await ShowScreen(run,action);
                    await Task.Run(delegate {DesktopActions.Act(action,review,goal,token,run.Permit);},token);
                    token.ThrowIfCancellationRequested();
                    if(action.Op==Operation.Open) {
                        app=action.App;run.Window=app;scan=false;run.LastTarget=run.LastInput="";
                        if(action.OpensOnly(goal)) {
                            // StartSelected already verified the foreground HWND and process.
                            run.Trail.Add(action.Trace);
                            result="Открыл «"+app.Name+"».";
                            keepFocus=finished=verified=true;
                            break;
                        }
                        run.Permit=new WindowPermit(app,goal,run.ReadImage,picture:run.ShowPicture);
                        await ShowScreen(run,null);
                    } else run.Permit.Record(action);
                    if(action.Op==Operation.Type && !action.Item.Search) run.LastInput=action.Argument;
                    if(action.Op==Operation.Click) run.LastTarget=action.Item.Label;
                    run.Trail.Add(action.Trace);
                    if(action.FromPicture) {
                        result="Нажал «"+action.Item.Name+"» один раз. Проверь результат в окне.";
                        finished=true;break;
                    }
                    // Share the existing settling delay with the activity indicator.
                    // A fast UI Automation call may finish before a single render.
                    int settle=action.Op==Operation.Open?(int)Math.Max(100,850-(Now-began)*1000):420;
                    int hold=(int)Math.Max(0,350-(Now-began)*1000);
                    if(hold>0) await Task.Delay(hold,token);
                    Busy(run,"Проверяю результат…");
                    await Task.Delay(settle-hold,token);
                }
            } catch(OperationCanceledException) {
                result=run.LostFocus?"Активное окно сменилось. Проверь результат в приложении перед повтором.":"Задача остановлена.";
            }
            catch(InvalidDataException ex){result=ex.Message;}
            catch(Exception){result="Не могу проверить следующий шаг. Убедись, что модель доступна и окно открыто.";}
            finally {
                if(flight==run) {
                    run.ReleaseScreen();
                    if(!keepFocus && IsVisible && expanded && page==Page.Agent && run.Window!=null &&
                        GetForegroundWindow()==run.Window.Window) Activate();
                    StopFlight();
                    AssistantStatus(null);
                    if(expanded && page==Page.Agent) {
                        localAction=EditCommand;
                        Review(finished?"Ответ Айлби":"Остановлено",result+(run.Trail.Count>0?"\n\nШаги\n"+String.Join("\n",run.Trail):""),
                            verified?"Окно приложения осталось открытым.":finished?"Это оценка модели. Сверь результат с приложением.":
                                "Уже выполненные действия остаются в приложении.",
                            "Готово",finished?Orbi.Mood.Done:Orbi.Mood.Ready,false,true);
                        returnButton.Content="К задаче";
                    }
                }
                run.Stop.Dispose();
            }
        }
    }
}
