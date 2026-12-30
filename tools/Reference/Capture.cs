// Optional, off-screen catalogue of the Windows client. Only uses synthetic
// data. No Show(), native input, desktop observations or release artwork.
using System;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Windows.Automation;
using System.Threading;
using System.Windows;
using System.Windows.Controls;

namespace Orbit {
    static class Reference {
        [STAThread] public static int Main(string[] args) {
            var app=new Application { ShutdownMode=ShutdownMode.OnExplicitShutdown };
            try {
                if(args.Length==2 && args[0]=="--hints-video") {
                    new Island(true,false).ReferenceFilm(args[1]);
                    return 0;
                }
                var checks=new Island(true,false);
                checks.Check();
                var ui=new Island(true,false);
                ui.ReferenceScenes();
                return 0;
            } catch(Exception error) {Console.Error.WriteLine(error);return 1;}
            finally {app.Shutdown();}
        }
    }

    partial class Island {
        void PanelShot(string name) {
            Settle();
            Assert(checking && !IsVisible && ChatFaces(surface,true)<=1,"Only one mascot: "+name);
            Snapshot(name);
            // Real control bounds become links between stills, never commands.
            var bounds=new System.Collections.Generic.List<string>();
            foreach(var button in VisibleButtons(surface)) {
                if(!button.IsEnabled || button.ActualWidth<=0 || button.ActualHeight<=0) continue;
                var origin=button.TranslatePoint(new Point(0,0),surface);
                var edge=button.TranslatePoint(new Point(button.ActualWidth,button.ActualHeight),surface);
                if(!CanReachButton(button)) continue;
                var title=AutomationProperties.GetName(button).Replace("\r"," ").Replace("\n"," ").Replace("\t"," ");
                bounds.Add(String.Format(CultureInfo.InvariantCulture,"{0:0.##}\t{1:0.##}\t{2:0.##}\t{3:0.##}\t{4}",
                    origin.X,origin.Y,edge.X-origin.X,edge.Y-origin.Y,title));
            }
            File.WriteAllLines(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,name+".tsv"),bounds);
        }
        public void ReferenceScenes() {
            hotKey=voiceKey=true;ShowVoiceKey();
            var machine=new Hardware {GPU="NVIDIA GeForce RTX 4060",VRam=8,Ram=32,FreeRam=16,FreeDisk=48,Threads=20,Vulkan=true};
            machine.Recommend();
            modelStore=new ModelStore(machine,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fixture-models"));
            if(Lite) {
                OpenPanel(Page.Agent);EditCommand();NewChat();
                ReferenceLitePrompts();
                foreach(var section in new[]{Section.Home,Section.Performance,Section.Models}) {
                    OpenCenter(Section.Home);
                    if(section!=Section.Home) center.Page(section);
                    CheckSettingsPage(section);PanelShot("lite-"+section);
                    for(int back=0;InSettings && back<4;back++) SettingsBack();
                    Assert(IsChat,"Return to Lite chat from "+section);
                }
                StartTour(false);TourFrame(1.38);PanelShot("lite-tour");EndTour();
                return;
            }
            ReferenceCompact();
            ReferenceChat();
            ReferenceSettings();
            ReferencePrompts();
            ReferenceSteps();
            Assert(shield==null && flight==null && !IsVisible && !shieldTimer.IsEnabled &&
                weatherFetch==null && ai==null && chatGeneration==null && downloading==null,
                "No running task, download or capture");
        }
        void ReferenceCompact() {
            ClosePanel();
            prefs.Appearance=0;Rebuild();PanelShot("alone");
            prefs.Appearance=1;temperature="+18°";sky="Ясно";Rebuild();PanelShot("weather-sun");
            temperature="—";sky="";weatherHint="Нет данных. Попробую снова через 10 минут.";RefreshClock();PanelShot("weather-missing");
            prefs.Appearance=2;Rebuild();CompactClock("18:42");PanelShot("clock-face");
            GalleryState(Page.Time);PanelShot("time-dial");
            countdown.Toggle(Now-386.2);RefreshTime();PanelShot("count-running");ClosePanel();PanelShot("count-small");
            GalleryState(Page.Time);ToggleTime();PanelShot("count-paused");ResetTime();
            watch=true;TimeMode();stopwatch.Toggle(Now-70.1);RecordLap();
            stopwatch.Toggle(Now);stopwatch.Toggle(Now-12.5);RefreshTime();PanelShot("watch-live");
            ClosePanel();PanelShot("watch-small");ResetTime();watch=false;TimeMode();
            alarm=true;Banner("timer","Время вышло","Нажми, чтобы закрыть",0);PanelShot("time-over");ClearAlarm();
            prefs.Appearance=0;Rebuild();
            Banner("volume","","",1.4);indicator.Value=.62;bannerValue.Text="62%";PanelShot("level");ClearBanner();
            Banner("mute","","",1.4);PanelShot("muted");ClearBanner();
            Banner("bolt","Низкий заряд  ·  15%","Подключи зарядное устройство",6);PanelShot("battery");ClearBanner();
            Banner("bolt","Питание подключено","Заряд  ·  68%",3);PanelShot("charging");ClearBanner();
            prefs.Private=true;
            NoticeReceived("Команда","Роман","Отправил макет",false);PanelShot("message-private");ClearNotice();
            NoticeReceived("Команда","Роман","Звонок",true);PanelShot("call-private");ClearNotice();
            prefs.Private=false;
            NoticeReceived("Команда","Роман","Отправил макет",false);PanelShot("message-open");ClearNotice();prefs.Private=true;
            SyncQuick(true,true,CoverDemo,"Тихий вечер","Полевая запись");PanelShot("new-track");ClearBanner();
            DrawProgress(.64);PanelShot("track-disc");QuickEnter();PanelShot("track-controls");
            MusicHighlight(.70);PanelShot("track-hold");
            SyncQuick(true,false,CoverDemo,"Тихий вечер","Полевая запись");PanelShot("track-pause");
            SyncQuick(true,true,CoverDemo,"Млечный Путь","Полевая запись");PanelShot("track-swap");
            QuickExit(true);ClearBanner();
            prefs.MusicLook=1;RefreshClock();DrawProgress(.67);PanelShot("track-wave");
            prefs.MusicLook=2;RefreshClock();PanelShot("track-line");
            prefs.MusicLook=3;prefs.Appearance=1;temperature="+8°";sky="Дождь";
            RefreshClock();PanelShot("track-regular");
            prefs.Appearance=0;SyncQuick(false,false,null,"","");prefs.MusicLook=0;
            GalleryState(Page.Music);
            timeline.IsEnabled=true;timeline.Opacity=1;UI.Name(play,"Пауза");PanelShot("player-live");
            play.Content=UI.Icon("play",26,UI.Dark);UI.Name(play,"Воспроизвести");PanelShot("player-pause");
            Switch(Page.Stats);GalleryState(Page.Stats);PanelShot("system");
            ClosePanel();
        }
        // Use the real refresh button. End on a set that can loop to the first
        // without repeating a card, including a partial last bag in Lite.
        void ReferenceLitePrompts() {
            var names=new System.Collections.Generic.List<string>();
            var seen=new System.Collections.Generic.HashSet<ChatHint>();
            var first=hintDeck.Visible.ToArray();
            int available=ChatHint.Ready.Count(h=>!h.Full);
            for(int i=0;i<available*3;i++) {
                string key=i==0?"lite-chat":"lite-refresh-"+i;
                names.Add(key);PanelShot(key);
                seen.UnionWith(hintDeck.Visible);
                if(seen.Count==available && !first.Intersect(hintDeck.Visible).Any()) {
                    File.WriteAllLines(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"rotation.txt"),names);
                    return;
                }
                var last=hintDeck.Visible.ToArray();
                otherHints.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert(!last.Intersect(hintDeck.Visible).Any(),"Other hints in Lite");
            }
            throw new InvalidOperationException("No non-repeating loop for Lite");
        }
        void ReferenceChat() {
            prefs.Brain="mini";prefs.Appearance=0;Rebuild();
            OpenPanel(Page.Agent);EditCommand();NewChat();SetChatDimensions(394,604);ZoomChat(100);
            hintDeck=new HintDeck(false,new Random(137));
            for(int j=0;j<HintDeck.Rows;j++) PaintHint(j);
            LayoutWelcome(chatArea.Width,chatArea.Height);
            PanelShot("chat-home");
            var initial=hintDeck.Visible.ToArray();
            ShowHistory(true);PanelShot("recent-empty");ShowHistory(false);
            var names=new System.Collections.Generic.List<string> {"chat-home"};
            int turns=ChatHint.Ready.Length-HintDeck.Rows;
            for(int i=1;i<=turns || hintDeck.Next!=0 || initial.Intersect(hintDeck.Visible).Any();i++) {
                Assert(i<=turns*5,"No non-repeating loop for the full edition");
                TickHints(nextHint+.2,true);Assert(fadingHint!=null,"Fading row "+i);
                FinishHintFade(true);tips[(i-1)%HintDeck.Rows].BeginAnimation(OpacityProperty,null);
                names.Add("rotate-"+i);PanelShot("rotate-"+i);
            }
            // Loop a reference playback back into its original still. Only
            // these two bridge frames have a deliberately selected order.
            for(int j=0;j<HintDeck.Rows;j++) {
                hintDeck.Visible[j]=initial[j];PaintHint(j);LayoutWelcome(chatArea.Width,chatArea.Height);
                if(j+1<HintDeck.Rows) {
                    var key="rotate-"+names.Count;
                    names.Add(key);PanelShot(key);
                }
            }
            File.WriteAllLines(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"rotation.txt"),names);
            otherHints.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(!initial.Intersect(hintDeck.Visible).Any(),"Manual refresh in the full edition");
            PanelShot("chat-refresh");
            chatPin.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));PanelShot("pinned");
            chatPin.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            ToggleChatMenu();PanelShot("chat-menu");CloseChatMenu(false);
            StartTour(false);
            for(int i=0;i<tourSteps.Length;i++) {
                TourFrame(i*StepSeconds+1.38);
                PanelShot("tour-"+(i+1));
            }
            EndTour();
            NewChat();phraseBox.Text="Поставь таймер";VoicePhrase("на двенадцать минут");
            PanelShot("dictated");phraseBox.Clear();
            NewChat();Request("Настрой погоду");Choose(choices.First());PanelShot("city-ask");
            NewChat();Request("Настрой всё под меня");
            Choose(choices.First());PanelShot("work-preset");
            NewChat();Request("Поставь таймер на 12 минут");PanelShot("timer-confirm");EditCommand();
            NewChat();phraseBox.Text="Как лучше подготовиться к встрече?";
            NewChat();ShowHistory(true);PanelShot("recent");ShowHistory(false);
            prefs.Brain="Qwen3.5-4B";Rebuild();NewChat();EditCommand();
            const string question="Разложи по дням. В пятницу Лена сдаёт макет, в среду Олег пришлёт смету, в четверг Ира покажет демо.";
            Ask(question);
            using(var reply=new CancellationTokenSource()) {
                chatGeneration=reply;ChatPaint();AssistantStatus(null);PanelShot("thinking");
                BeginWriting();
                ChatBook.Current.Add(new Message(false,"**Среда**\nОлег пришлёт смету.","Qwen 3.5 · 4B","model"));
                ChatPaint();PanelShot("answer-start");
                chatGeneration=null;replyStarted=false;
            }
            NewChat();Ask(question);
            ChatBook.Current.Add(new Message(false,"**Среда** — Олег пришлёт смету.\n\n**Четверг** — Ира покажет демо.\n\n**Пятница** — Лена сдаст макет.","Qwen 3.5 · 4B","model"));
            ChatPaint();
            PanelShot("answer");
            SetChatDimensions(640,792);ZoomChat(120);
            ExampleReply("Что проверить перед встречей?",
                "### Перед встречей\n1. Открой последнюю версию макета.\n2. Сравни смету с бюджетом.\n3. Запиши вопросы к команде.\n\n**После встречи**\n\nПроверь, у каждой ли задачи есть ответственный и срок.");
            PanelShot("chat-wide");
            SetChatDimensions(342,476);ZoomChat(100);NewChat();PanelShot("chat-thin");
            SetChatDimensions(394,604);ZoomChat(100);
            NewChat();prefs.Brain="mini";Rebuild();EditCommand();
        }
        void ReferenceSettings() {
            prefs.LearnSkills=true;
            foreach(Section section in Enum.GetValues(typeof(Section))) {
                OpenCenter(Section.Home);
                if(section==Section.Weather) center.Page(Section.Appearance);
                if(section!=Section.Home) center.Page(section);
                CheckSettingsPage(section);
                PanelShot("pref-"+section);
                if(section==Section.Chat) {
                    ClickSetting("Сохранять чаты на ПК");PanelShot("history-confirm");
                    SettingsBack();CheckSettingsPage(Section.Chat);
                    for(int i=0;i<6;i++) ClickSetting("Увеличить текст");
                    PanelShot("text-large");ClickSetting("Вернуть размер текста 100%");
                }
                if(section==Section.Player) {
                    ClickSetting("Во время воспроизведения · Волна");PanelShot("pref-wave");
                    ClickSetting("Во время воспроизведения · Строка");PanelShot("pref-line");
                    ClickSetting("Во время воспроизведения · Круг");
                }
                if(section==Section.Updates) {
                    ClickSetting("Дальше");PanelShot("update-story");
                    updateStatus="Не удалось проверить версию. Проверь интернет.";
                    center.Page(Section.Updates,false);PanelShot("update-offline");updateStatus=null;
                }
                if(section==Section.Weather) {
                    var city=VisibleParts<TextBox>(center.shell).Single();
                    city.Text="Казань";PanelShot("city");
                }
                if(section==Section.Models) {
                    var filterBox=VisibleParts<TextBox>(center.shell).Single();
                    filterBox.Text="Qwen3.5";PanelShot("qwen");
                    filterBox.Text="zzz000000";PanelShot("empty-search");
                    filterBox.Clear();
                }
                if(section==Section.Skills) {
                    Skill learned=null;
                    for(int i=0;i<3;i++) {
                        Book.Observe("volume:20",i*12);
                        learned=Book.Observe("timer:25",i*12+4);
                    }
                    Assert(learned!=null && Book.Name(learned,"Время писать",false),"Fictional skill");
                    center.Page(Section.Skills,false);PanelShot("known-skill");
                    ClickSetting("Переименовать");PanelShot("rename-skill");ClickSetting("Отмена");
                    ClickSetting("Показать план");PanelShot("skill-plan");EditCommand();NewChat();
                    OpenCenter(Section.Home);center.Page(Section.Skills);
                    Book.Forget(learned);Book.BreakChain();
                }
                if(section==Section.Shield) {
                    var sample=new CaptureSource();
                    Assert(sample.Demo && !shieldTimer.IsEnabled,"Synthetic source only");
                    shield=new Shield {Source=sample};
                    if(Masker.Engine()!=null) {
                        var frame=Masker.Snapshot(sample,true,new[]{new System.Drawing.Rectangle(38,28,218,37)},CancellationToken.None);
                        shield.Frame=frame;
                        shield.Status="Масок "+frame.Count+"   ·   обработка "+frame.TimeMs.ToString("0")+" мс";
                        center.RefreshShield();PanelShot("masked");
                    } else throw new InvalidOperationException("Install Windows OCR to render the synthetic preview");
                    CoverShield();PanelShot("covered");CoverShield(true);PanelShot("source-lost");StopShield();
                }
                for(int back=0;InSettings && back<4;back++) SettingsBack();
                Assert(IsChat,"Return from "+section);
            }
            OpenCenter(Section.Models);
            var activeSearch=VisibleParts<TextBox>(center.shell).Single();
            activeSearch.Text="Qwen3.5";
            loadingModel=Model.Find("Qwen3.5-4B");modelStatus=loadingModel.name+"   ·   36%";
            center.Page(Section.Models,false);PanelShot("download");
            loadingModel=null;modelStatus=null;SettingsBack();
            OpenCenter(Section.Home);center.Page(Section.Appearance);ClickSetting("Вид островка · Часы");
            PanelShot("pref-classic");ClickSetting("Вид островка · Айлби");
            ClickSetting("Цвет · Сирень");PanelShot("pref-lilac");
            ClickSetting("Масштаб · 115%");PanelShot("pref-scale");ClickSetting("Масштаб · 85%");
            SettingsBack();SettingsBack();
            prefs.Accent=0;Rebuild();NewChat();
            prefs.WeatherCity="Казань";prefs.Appearance=1;
            temperature="+18°";sky="Ясно";
            OpenCenter(Section.Home);center.Page(Section.Appearance);PanelShot("pref-forecast");
            center.Page(Section.Weather);PanelShot("city-chosen");SettingsChat();
            prefs.WeatherCity="";prefs.Appearance=0;Rebuild();NewChat();
        }
        void ReferencePrompts() {
            prefs.Brain="mini";Rebuild();NewChat();EditCommand();
            var shown=new System.Collections.Generic.List<string>();
            for(int n=0;n<ChatHint.Ready.Length*3 && shown.Count<ChatHint.Ready.Length;n++) {
                NewChat();
                for(int i=0;i<tips.Count;i++) {
                    var item=hintDeck.Visible[i];
                    if(shown.Contains(item.Topic)) continue;
                    tips[i].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Assert(ChatBook.Current.Messages.Count==2 && !actionMode && flight==null,"Local hint "+item.Topic);
                    PanelShot("hint-"+item.Topic);shown.Add(item.Topic);break;
                }
            }
            Assert(shown.Count==ChatHint.Ready.Length,"All available suggestions");
            File.WriteAllLines(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"hints.tsv"),
                ChatHint.Ready.Select(h=>h.Topic+"\t"+h.Label+"\t"+(h.Full?"windows":"all")));
        }
        void ReferenceSteps() {
            prefs.Brain="Qwen3.5-4B";Rebuild();NewChat();OpenPanel(Page.Agent);EditCommand();
            const string request="Отправь «Встречаемся в пять?» в чат «Роман» через Пример";
            var task=new TaskText(request);
            Assert(task.ExactDraft && task.Payload==DemoBody && task.Recipient=="Роман","Consistent synthetic recipient");
            Request(request);PanelShot("task-proposal");
            Assert(!actionMode && choices.First().Label=="Подготовить задачу","A task begins with an offer");
            Choose(choices.First());Assert(actionMode && phraseBox.Text==request && flight==null,"Task draft only");
            PanelShot("goal");
            Assert(phraseBox.LineCount<=2,"Keep the full request visible in the message field");
            var app=new DeskApp {Name="Пример",Window=new IntPtr(1),Pid=1,Started=1};
            var run=flight=new Flight {Step=1,Escape=true,Opening=true};
            var open=new DeskAction {Op=Operation.Open,App=app};
            Review("Шаг 1   ·   Доступ к окну",ApprovalBody(open,request,"",""),ApprovalNote(open,request),
                AuthorizeLabel(open,request),Orbi.Mood.Review);
            PanelShot("window-access");
            run.Opening=false;run.Briefed=true;run.Step=2;
            Busy(run,"Ищу чат «Роман»…",Orbi.Mood.Looking);PanelShot("looking");
            Busy(run,"Выбираю поле сообщения…",Orbi.Mood.Planning);PanelShot("planning");
            run.Step=3;
            Busy(run,"Ввожу текст сообщения…",Orbi.Mood.Acting);PanelShot("acting");
            Busy(run,"Проверяю черновик…",Orbi.Mood.Waiting);PanelShot("waiting");
            CompactFlight(false);run.Step=4;
            DemoConfirmation(app,request,DemoBody);PanelShot("send-review");
            workStop.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if(flight!=null) EditCommand();
            PanelShot("stopped");run.Stop.Dispose();
            ClosePanel();
        }
    }
}
