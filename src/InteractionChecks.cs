using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Orbit {
    partial class Island {
        void CheckPointerArtwork() {
            const int size=144;
            var target=new Point(20,20);
            var pointer=new RingPointer(Brushes.Cyan){Width=72,Height=72};
            var surface=new Canvas{Width=72,Height=72};
            surface.Children.Add(pointer);
            pointer.Frame(null,target,target,1);
            surface.Measure(new Size(72,72));
            surface.Arrange(new Rect(0,0,72,72));
            var bitmap=new RenderTargetBitmap(size,size,192,192,PixelFormats.Pbgra32);
            bitmap.Render(surface);
            var pixels=new byte[size*size*4];
            bitmap.CopyPixels(pixels,size*4,0);
            Func<int,int,int,int> sample=(x,y,c)=>pixels[((20+y)*2*size+(20+x)*2)*4+c];
            Assert(!pointer.IsHitTestVisible && !pointer.Focusable && pointer.Tip==target &&
                sample(0,0,2)>220 && sample(0,0,3)>240,"White tip at the exact target");
            Assert(sample(9,9,3)>240 && sample(9,9,2)<45 && sample(9,9,0)>sample(9,9,2),
                "Opaque violet core readable on light and dark surfaces");
            Assert(sample(-3,-2,3)>8 && sample(-3,-2,0)>sample(-3,-2,2) && sample(24,24,3)<10,
                "Soft glow and open tail without a second pointer");
        }
        void CheckConversation() {
            string key=prefs.Brain;
            const string request="Можешь помочь в Excel и заполнить данные по описанию?";
            string[] questions={request,"Можешь объяснить, как заполнить данные в приложении?",
                "Нужна помощь с расчётами","Дай подсказки для презентации","Как написать вступление для обзора?",
                "Покажи обзор ноутбуков","Составь экскурсию по Москве","Не показывай обзор","Спасибо",
                "Подскажи, как начать разговор?","Какие возможности у редактора?","Что такое навыки в резюме?",
                "Напиши инструкцию для пользователя","Помоги разобраться с задачей, я тебе её сейчас дам"};
            foreach(string text in questions) {
                Assert(Mini.Intent(text)!="tour" && !Mini.WantsTour(Mini.Clean(text)) && GuideTopic(text,Mini.Clean(text))!="tour",
                    "An ordinary question cannot open the tour: "+text);
            }
            Assert(CanOfferTask(request) && !CanOfferTask("Можешь помочь с рецептом салата?") &&
                !CanOfferTask("Можешь заполнить форму? Только объясни") && !CanOfferTask("Открой окно") &&
                !CanOfferTask("Можешь открыть бутылку?"),"Offer actions only on a relevant user question");
            foreach(string address in new[]{"Айлби", "Aylbi", "Орби", "Orbi"}) {
                var greeting=address+", привет";
                Assert(GuideTopic(greeting,Mini.Clean(greeting))==GuideTopic("привет","привет"),"Assistant alias "+address);
                var command=address+", оставь только планету";
                Assert(GuideTopic(command,Mini.Clean(command))=="design" && RelevantToOrbit("design",Mini.Clean(command)),
                    "Assistant name in local settings "+address);
                var task=new TaskText(address+", в приложении Пример отправь «Orbit и Айлби» в чат «Роман»");
                Assert(task.ExactDraft && task.Recipient=="Роман" && task.Payload=="Orbit и Айлби",
                    "Do not replace quoted text while recognizing "+address);
            }
            foreach(string name in new[]{"Atleyra","Атлейра","Melotte","Мелотт","Orbit"}) {
                Assert(Mini.WantsTour(Mini.Clean("Покажи обзор "+name)), "Product tour alias "+name);
                var about="Лицензия "+name;
                Assert(GuideTopic(about,Mini.Clean(about))=="about","About alias "+name);
            }
            Assert(Brand.ModelLabel("Orbit Mini")=="Aylbi Mini" && Brand.ModelLabel("My Orbit model")=="My Orbit model",
                "Only the built-in model source label changes");
            NewChat();Request("Покажи обзор Atleyra");
            Assert(touring && flight==null && choices.Count==0 && !actionMode,"Explicit tour is local");
            phraseBox.Text="Другой вопрос";Assert(!touring && !tourTimer.IsEnabled,"Typing ends a requested tour");
            NewChat();
            SetChatDimensions(394,604);ZoomChat(100);
            const string sample="Найди чат с Нико и отправь ей «Таймер на 10 минут»";
            foreach(var local in new[]{"","mini","rules","Qwen3-0.6B"}) {
                prefs.Brain=local;
                NewChat();ChatPaint(false);ArrangeTestSurface();
                Assert(!AgentReady && modelEntry.Visibility==Visibility.Visible && composer.Visibility!=Visibility.Visible &&
                    !touring && !actionMode,"Missing, legacy or unavailable model needs a choice");
                Request(sample);ToggleActions();Talk();Plan(sample,true);StartTour(false);
                Assert(!actionMode && !touring && !speech.Busy && flight==null && modelDownload==null && ai==null &&
                    choices.Count==0 && ChatBook.Current.Messages.Count==0,"No model means no recording, download, action, or tutorial");
            }
            Snapshot("model-missing");
            prefs.Brain="";ChatPaint(false);
            Assert(welcomeTitle.Text.Contains("Айлби") && heroNote.Text.Contains("локальная модель") &&
                tips.All(t=>t.Visibility!=Visibility.Visible),"First use explains the local model without command examples");
            Snapshot("model-welcome");
            SetChatDimensions(342,450);Snapshot("model-welcome-small");
            CheckControlHit(chooseLocal);CheckControlHit(continueIsland);
            Assert(Canvas.GetTop(heroNote)+heroNote.ActualHeight<=chatArea.Height,"Intro fits at minimum height");
            SetChatDimensions(394,604);ArrangeTestSurface();
            CheckControlHit(chooseLocal);CheckControlHit(continueIsland);
            var fixtureModels=testModelFiles;
            testModelFiles=delegate {return false;};
            chooseLocal.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));CheckSettingsPage(Section.Models);
            Snapshot("model-catalog-first");
            int startingSelection=modelSelection;
            var suggested=Model.Find("Qwen3.5-4B");
            Assert(!SelectDownloaded(suggested,startingSelection),"Missing files never activate a model");
            SettingsBack();
            Assert(IsChat && !AgentReady && modelDownload==null,"Closing the catalog skips setup");
            continueIsland.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(!IsChat && expanded && flight==null,"Widgets work without a model");
            testModelFiles=fixtureModels;
            Assert(SelectDownloaded(suggested,startingSelection) && AgentReady && !actionMode && flight==null,
                "A confirmed first setup can choose a complete model without granting access to the desktop");
            SelectBrain("Qwen3.5-2B",true);
            Assert(!SelectDownloaded(suggested,startingSelection) && BrainKey=="Qwen3.5-2B","A late transfer cannot replace a later choice");
            OpenPanel(Page.Agent);NewChat();
            testModelFiles=delegate {return false;};
            phraseBox.Text="Открыть тестовое окно";SendChat();
            Assert(!AgentReady && !actionMode && flight==null && phraseBox.Text=="Открыть тестовое окно" &&
                modelEntry.Visibility==Visibility.Visible && ChatBook.Current.Messages.Count==0,"Missing files leave the draft untouched");
            testModelFiles=fixtureModels;SelectBrain(suggested.key,true);NewChat();CheckWidgetGuide();
            {
                NewChat();Request(sample);
                var stale=choices.First();
                phraseBox.Text="другой вопрос";
                SelectBrain("Qwen3.5-2B",true);Choose(stale);
                Assert(IsChat && !actionMode && phraseBox.Text=="другой вопрос" && choices.Count==0 && flight==null,
                    "Changing model in the island cancels previous action offers");
                prefs.Brain="Qwen3.5-4B";
                foreach(var goal in new[]{"Открой Полярную Музыку в Nimbus","Включи музыку в браузере","Включи музыку",
                    "Включи музыку в этом окне","Открой Радио и включи воспроизведение"}) {
                    NewChat();Request(goal);
                    Assert(choices.Count==0 && !actionMode && planned==goal && phraseBox.Text==goal &&
                        localAction==null && flight==null,"Explicit playback goes straight to window proposal");
                    Assert(localAction==null && description==null && flight==null && ai==null,"No Mini interception in Actions");
                    EditCommand();
                }
                NewChat();PrepareTask("Включи музыку");Plan(phraseBox.Text,true);
                Assert(localAction==null && description==null,"A one-line task still belongs to the approved window");
                EditCommand();
                foreach(var goal in new[]{
                    "Надо открыть мр на моём ПК, найти чат с Нико и отправить ей смайлик ❤️",
                    "Надо открыть мр, найти чат «Роман Север» и отправить ему «Покажи обзор Атлейры»",
                    "Отправь «Таймер на 10 минут» в чат «Роман» через Meridian"
                }) {
                    NewChat();Request(goal);
                    Assert(choices.Count==0 && planned==goal && phraseBox.Text==goal && !touring &&
                        !actionMode && flight==null && ai==null,
                        "A named destination goes to review without changing the original request");
                    Assert(!touring && localAction==null && description==null && flight==null,
                        "Quoted text cannot start local actions");
                }
                foreach(string goal in new[]{"Покажи кнопку поиска в Nimbus","Открой Meridian",
                    "Переключись на Север","Open Atlas","Найди поиск в Меридиане"}) {
                    NewChat();Request(goal);
                    Assert(choices.Count==0 && planned==goal && !touring && !actionMode && flight==null &&
                        localAction==null && phraseBox.Text==goal,"Explicit request prepares window review only");
                }
                foreach(string text in questions) {
                    NewChat();Request(text);
                    var current=ChatBook.Current;
                    Assert(current.Messages.Count==1 && current.Messages[0].User && current.Messages[0].Text==text &&
                        !touring && choices.Count==0 && !actionMode && flight==null && IsChat && !pendingCity &&
                        current.Context(text).Count==2,"Selected model receives ordinary chat: "+text);
                }
                NewChat();
                Ask("Предложи рецепт салата.");
                ChatBook.Current.Add(new Message(false,"Нарежь овощи.","Локальная модель","model"));
                Request(request);
                var d=ChatBook.Current;
                Assert(d.Messages.Count==3 && d.Messages.Last().User && d.Context(request).Count==4 &&
                    d.Context(request).Last()["content"]==request && choices.Count==0 && !touring && flight==null,
                    "Changing topic in a thread reaches the model without starting a tour");
                d.Add(new Message(false,"Напиши, какие столбцы нужны. Открой программу.","Локальная модель","model"));
                SuggestHandoff(request);ChatPaint();Snapshot("handoff");
                var row=(Canvas)conversation.Children[conversation.Children.Count-1];
                var link=(Button)row.Children[0];
                Assert(handoff==request && choices.Count==0 && !AnswerChoice("да") && !actionMode && flight==null,
                    "The shortcut cannot interpret a conversational reply as consent");
                phraseBox.Text="Важный текст";
                link.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert(phraseBox.Text=="Важный текст" && !actionMode,"Existing draft protected");
                phraseBox.Clear();link.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert(phraseBox.Text==request && actionMode && flight==null && ai==null && IsChat &&
                    handoff==null && !touring,"Only the user's question transfers as a draft");
                NewChat();link.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert(phraseBox.Text=="" && !actionMode && !touring,"No stale action across threads");
                Request("Заполни форму в программе");
                Assert(choices.Count==2 && !actionMode && phraseBox.Text=="" && ChatBook.Current.Messages.First().User &&
                    flight==null,"Direct request is recorded and waits for mode selection");
                Request("Как приготовить рис?");
                Assert(choices.Count==0 && !touring && !actionMode && ChatBook.Current.Messages.Last().User,
                    "A follow-up question exits the suggestion");
                NewChat();Request("Настрой всё под меня");
                Assert(choices.Count>1 && !touring,"Explicit setup still works with a chat model");
            }
            prefs.Brain=key;NewChat();
        }
        static int ChatFaces(DependencyObject node,bool visibleOnly=false) {
            var part=node as UIElement;
            if(visibleOnly && part!=null && (part.Visibility!=Visibility.Visible || part.Opacity<=0)) return 0;
            int count=node is Orbi?1:0;
            foreach(object item in LogicalTreeHelper.GetChildren(node)) {
                var child=item as DependencyObject;
                if(child!=null) count+=ChatFaces(child,visibleOnly);
            }
            return count;
        }
        // WPF check windows stay off-screen. Inspect what the island will actually draw,
        // including both opacity layers when the spring reverses mid-flight.
        void CheckFaceTransition() {
            double saved=openness.Value;
            try {
                for(int i=0;i<=100;i++) {
                    openness.Value=i/100.0;
                    LayoutSurface();
                    int seen=ChatFaces(surface,true);
                    Assert(seen<=1,"Two Aylbis during transition at "+i+"%, "+page);
                    if(i==100 || i==0 && !hasBanner && !alarm && (!recordVisible || prefs.MusicLook!=0 || prefs.CoverStyle==2))
                        Assert(seen==1,"Missing Aylbi at rest in "+page);
                }
            } finally {openness.Value=saved;LayoutSurface();}
        }
        void CheckTourPath() {
            double left=Canvas.GetLeft(tourGuide),top=Canvas.GetTop(tourGuide);
            double inset=Math.Min(1,commandPage.Width/360);
            var content=new Rect(left+14*inset,top+9*inset,332*inset,(GuideHeight-19)*inset);
            for(int i=0;i<tourSteps.Length;i++) {
                var from=i==0?PlanetCenter:tourSteps[i-1].Tip;
                for(int j=0;j<=90;j++) {
                    var pin=TourPath(from,tourSteps[i].Tip,j/90.0);
                    double side=31*TourPointerSize(pin);
                    var pointer=new Rect(pin.X-1,pin.Y-1,side,side);
                    Assert(!content.IntersectsWith(pointer),"Pointer clears guide text and controls at step "+i);
                    Assert(pointer.Left>=-17 && pointer.Right<=commandPage.Width+17,"Pointer inside chat at step "+i);
                }
            }
        }
        void CheckRing() {
            CheckFaceTransition();
            Assert(ChatFaces(commandPage)==1 && ChatFaces(chatHead)==1 &&
                ChatFaces(reviewPage)==1 && reviewBadge.Parent!=null,"One Aylbi per panel, in the header");
            Assert(welcomeSky.Source==reviewSky.Source && !welcomeSky.IsHitTestVisible &&
                !reviewSky.IsHitTestVisible && !reviewSky.Moving && heroButton.Focusable,"Shared sky, still review and keyboard tour");
            using(var reply=new System.Threading.CancellationTokenSource()) {
                chatGeneration=reply;AssistantStatus(null);
                Assert(headerPlanet.Expression==Orbi.Mood.Planning && topNote.Text=="Думаю…","Waiting for first token");
                BeginWriting();Snapshot("writing");
                Assert(headerPlanet.Expression==Orbi.Mood.Writing && topNote.Text=="Пишу…" &&
                    headerPlanet.Departure==0 && !touring && !actionMode,"Model stream has a distinct face and keeps the ring");
                chatGeneration=null;replyStarted=false;AssistantStatus(null);
            }
            heroButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(!tourPointer.IsHitTestVisible && !actionCue.IsHitTestVisible && touring && headerPlanet.Expression==Orbi.Mood.Looking,
                "Passive pointer and facial cue");
            if(CursorMotion) {
                TourFrame(.08);
                Assert((tourPointer.Tip-PlanetCenter).Length<1 && tourPointer.Shape==0,"Ring starts at Aylbi's face");
                TourFrame(.48);Snapshot("ring-half");
                Assert(headerPlanet.Departure==1 && tourPointer.Shape>0 && tourPointer.Shape<1,"Contour is transforming");
                TourFrame(.67);Snapshot("pointer-down");
                TourFrame(StepSeconds*4+.32);Snapshot("pointer-up");
                TourFrame(1.38);
                Assert(tourPointer.Tip==tourSteps[0].Tip && tourPointer.Shape==1 && headerPlanet.FocusPoint.HasValue,
                    "Arrow and gaze arrive at input");
                TourFrame(tourSteps.Length*StepSeconds-.015);
                Assert(headerPlanet.Departure<.1,"Ring returns at end of tour");
            } else Assert(!tourTimer.IsEnabled && headerPlanet.Departure==0 && tourPointer.Shape==1,"Static tour");
            EndTour();
            Assert(!touring && !tourTimer.IsEnabled && headerPlanet.Departure==0 && !headerPlanet.FocusPoint.HasValue &&
                tourPointer.Opacity==0,"Tour cleanup");
            bool before=prefs.AnimateOrbi;prefs.AnimateOrbi=false;
            StartTour(false);TourFrame(1.65);Snapshot("aylbi-pointer");
            Assert(!actionCue.HasAnimatedProperties && !tourTimer.IsEnabled && headerPlanet.Departure==0 &&
                !headerPlanet.FocusPoint.HasValue && tourPointer.Shape==1,"Manual tour without motion");
            EndTour();prefs.AnimateOrbi=before;
            if(CursorMotion) {
                StartTour(false);TourFrame(.36);
                var during=tourPointer.Tip;
                tourNext.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert((during-tourPointer.Tip).Length<.1,"Next continues from the ring in flight");
                for(int frame=0;frame<60;frame++) {
                    var beforeFrame=tourPointer.Tip;
                    TourFrame(StepSeconds+frame/60.0);
                    Assert((tourPointer.Tip-beforeFrame).Length<47,"Smooth tutorial including manual skips");
                }
                EndTour();
            }
            PrepareTask("Пример");actionCue.Opacity=.94;Snapshot("cue");actionCue.Opacity=0;
            Assert(tourPointer.Opacity==0 && actionMode && flight==null && !touring && headerPlanet.Departure==0 &&
                Canvas.GetLeft(actionCue)==Canvas.GetLeft(actionToggle)-2 && actionCue.Width==actionToggle.Width+4,
                "Preparing a task highlights only the button and cannot start desktop control");
            ToggleActions();Assert(tourPointer.Opacity==0 && !headerPlanet.FocusPoint.HasValue && !actionCue.HasAnimatedProperties && headerPlanet.Departure==0,"Cancel cue");
            var run=flight=new Flight{Step=2};
            foreach(var state in new[]{Orbi.Mood.Looking,Orbi.Mood.Planning,Orbi.Mood.Acting,Orbi.Mood.Waiting}) {
                Busy(run,"Проверяю пример…",state);
                Assert(progressCaption.Text.StartsWith("Шаг 2") && !progressCaption.Text.Contains("из "+AgentPlan.Limit),
                    "A safety ceiling is not a predicted number of steps");
                Assert(workPlanet.Expression==state && Observing && progressState.Text.Length>0 && workStop.IsEnabled &&
                    working.Visibility==Visibility.Visible && panelHead.Visibility!=Visibility.Visible &&
                    workPointer.Opacity==1 && !workPointer.IsHitTestVisible,"Task expression and stop control");
                CheckFaceTransition();Snapshot("task-"+state);
            }
            CompactFlight(false);
            const string goal="Отправь «Буду в 18:00» в чат «Роман» через Meridian";
            var app=new DeskApp {Name="Meridian Desktop",Window=new IntPtr(430),Pid=11,Started=1000};
            var permit=run.Permit=new WindowPermit(app,goal,false);
            var view=new Scene {App=app,Title="Роман @ Пример"};
            var editor=new ControlView {Key="editor",Kind="edit",Name="Сообщение",Value="",Edit=true,Enabled=true};
            view.Controls.Add(editor);
            var write=new DeskAction {Op=Operation.Type,Item=editor,View=view,Argument=permit.Text.Payload};
            permit.CheckStep(write,goal);permit.Record(write);editor.Value=write.Argument;
            var submit=new DeskAction {Op=Operation.Enter,View=view,Item=editor};
            permit.CheckStep(submit,goal);
            Review("Отправить сообщение?",ApprovalBody(submit,goal,"","",permit),
                ApprovalNote(submit,goal,permit),"Отправить",Orbi.Mood.Review);
            Assert(draftBox.Text.Contains(view.Title) && draftBox.Text.Contains("Буду в 18:00") &&
                draftBox.IsReadOnly && preview.Text.Contains("один раз") && !permit.Submitted,
                "The real draft and account must be readable before submission");
            Assert(!Observing && reviewBadge.Expression==Orbi.Mood.Review && reviewStatus.Text=="Жду подтверждения" &&
                !workPlanet.Running && !progressTimer.IsEnabled && workPlanet.Departure==0,"Review restores the ring");
            CheckFaceTransition();Snapshot("task-review");
            Busy(run,"Проверяю результат…");
            workStop.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(run.Stop.IsCancellationRequested && flight==null && !permit.Submitted && !progressTimer.IsEnabled && IsChat &&
                !touring && !workPlanet.Running,"Stop cancels task and motion");
            run.Stop.Dispose();NewChat();
            CheckPlayerPermissionCard();
            CheckPointerArtwork();
        }
        void CheckPlayerPermissionCard() {
            string prior=prefs.Brain;
            prefs.Brain="Qwen3.5-4B";
            const string task="Открой вкладку «Радио» и включи музыку";
            var browser=new DeskApp{Name="Браузер",Pid=111,Started=888,Window=new IntPtr(21),Current=true};
            var open=new DeskAction {Op=Operation.Open,App=browser};
            var run=flight=new Flight {Opening=true,Step=1};
            Review("Шаг 1   ·   Доступ к окну",ApprovalBody(open,task,"",""),ApprovalNote(open,task),
                AuthorizeLabel(open,task),Orbi.Mood.Review);
            Assert(draftBox.Text.Contains(task) && preview.Text.Contains("вкладку") && preview.Text.Contains("один раз") &&
                applyPlan.IsDefault && !run.WithoutImage && sightNote.Text.Contains("Windows") && run.Permit==null,
                "One explicit window grant explains playback and local recognition before any capture");
            Snapshot("player-permission");
            returnButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(run.Stop.IsCancellationRequested && flight==null && IsChat && run.Permit==null,"Cancel before access");
            run.Stop.Dispose();
            CheckSightCards();
            prefs.Brain=prior;NewChat();
        }
    }
}
