using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Orbit {
    partial class Island {
        bool foldingGreeting;
        readonly ScaleTransform greetingScale=new ScaleTransform(1,1,30,22);
        readonly SolidColorBrush greetingPaper=new SolidColorBrush();
        double greetingTextWidth;
        void MeasureGreeting() {
            var available=new Size(Double.PositiveInfinity,Double.PositiveInfinity);
            bannerTitle.Measure(available);bannerBody.Measure(available);
            greetingTextWidth=Math.Max(bannerTitle.DesiredSize.Width,bannerBody.DesiredSize.Width);
        }
        Brush GreetingPaper(double opacity) {
            // Leave the shared theme brush untouched.
            greetingPaper.Color=((SolidColorBrush)islandBackground).Color;
            greetingPaper.Opacity=opacity;
            return greetingPaper;
        }
        void LayoutGreeting(double w,double h) {
            // Use the actual spring width, including a reversal before it settles.
            double faceX=Math.Max((w-bannerIcon.Width)/2,w-82);
            Canvas.SetLeft(bannerIcon,faceX);
            greetingScale.ScaleX=greetingScale.ScaleY=Math.Min(1,Math.Min(w/68,h/48));
            double extra=faceX-Canvas.GetLeft(bannerTitle)-greetingTextWidth-8;
            double a=WindowMap.Clamp(extra/58,0,1);
            bannerTitle.Opacity=bannerBody.Opacity=a*a*(3-2*a);
        }
        double chatGreetingUntil,returnGreetingAt,lastGreeting=-60;
        bool? StartupChoice {
            get {
                if(Distribution.Store || Distribution.Preview) return null;
                return checking?(bool?)false:Preferences.StartupRegistration;
            }
        }
        string StartupSummary() {
            bool? state=StartupChoice;
            return state.HasValue?(state.Value?"Автозапуск вкл.":"Автозапуск выкл."):
                Distribution.Preview?"Пробная версия":"В Windows";
        }
        static string GreetingAt(int hour) {
            return hour>=5 && hour<12?"Доброе утро!":hour>=12 && hour<18?"Добрый день!":
                hour>=18 && hour<23?"Добрый вечер!":"Привет!";
        }
        void BeginChatGreeting() {
            if(!prefs.Greeting) return;
            lastGreeting=Now;
            chatGreetingUntil=lastGreeting+6;
            welcomeTitle.Text=GreetingAt(DateTime.Now.Hour);
            UpdateChatNote();
        }
        void QueueReturn(double now) {
            if(!prefs.Greeting || now-lastGreeting<45 || returnGreetingAt!=0) return;
            returnGreetingAt=now+1.2;
        }
        void GreetingTick(double now) {
            if(chatGreetingUntil>0 && (now>=chatGreetingUntil || !prefs.Greeting)) {
                chatGreetingUntil=0;
                welcomeTitle.Text="Чем помочь?";
                UpdateChatNote();
            }
            if(returnGreetingAt>0 && now>=returnGreetingAt) {
                double due=returnGreetingAt;returnGreetingAt=0;
                if(now-due<6) ShowGreeting(true);
            }
        }
        void ShowGreeting(bool resumed) {
            if(!prefs.Greeting || expanded || hidden || fullScreen || dialog || movingWindow ||
                quick || alarm || hasBanner || gesture!=null || flight!=null || shield!=null ||
                !checking && !IsVisible) return;
            lastGreeting=Now;
            Banner("welcome",resumed?"С возвращением!":GreetingAt(DateTime.Now.Hour),"Айлби на связи",3.8);
        }
        static string LastStart(long ticks) {
            if(ticks<=0 || ticks>DateTime.UtcNow.Ticks) return "Пока нет отметки о запуске";
            return "Запуск свёрнутым · "+new DateTime(ticks,DateTimeKind.Utc).ToLocalTime().ToString("dd.MM.yyyy  HH:mm");
        }
        void CheckGreetingFrames() {
            Assert(greetingTextWidth>50 && greetingTextWidth<196,"Greeting strings fit one line");
            foreach(double w in new[]{52,68,105,156,202,242,276,306,184,68}) {
                width.Value=w;height.Value=w<70?42:66;
                LayoutSurface();
                double left=Canvas.GetLeft(banner)+Canvas.GetLeft(bannerIcon);
                double inset=(1-greetingScale.ScaleX)*bannerIcon.Width/2;
                Assert(left+inset>=0 && left+bannerIcon.Width-inset<=w && ChatFaces(surface,true)==1,
                    "Greeting stays in frame at "+w);
                Assert(bannerTitle.Opacity==bannerBody.Opacity && (bannerTitle.Opacity==0 ||
                    Canvas.GetLeft(bannerTitle)+greetingTextWidth+8<=left),"Show whole greeting only");
                if(w==306) Assert(bannerTitle.Opacity==1,"Greeting visible on arrival");
            }
            Settle();
        }
        void CheckGreeting() {
            const string exe="\"C:\\Atleyra\\Atleyra.exe\" --tray";
            Assert(Preferences.StartupState(null,exe)==false && Preferences.StartupState(exe.ToLowerInvariant(),exe)==true &&
                Preferences.StartupState(1,exe)==null && Preferences.StartupState(exe+" --extra",exe)==null,"Respect registration ownership");
            Assert(GuideTopic("","отключи приветствие айлби")=="greeting" && GuideTopic("","включи автозапуск")=="start" &&
                GuideTopic("","напиши приветствие для команды")=="","Only direct settings requests");
            Assert(GreetingAt(4)=="Привет!" && GreetingAt(5)=="Доброе утро!" && GreetingAt(12)=="Добрый день!" &&
                GreetingAt(18)=="Добрый вечер!" && GreetingAt(23)=="Привет!","Daypart boundaries");
            ClearBanner();prefs.Greeting=false;ShowGreeting(false);QueueReturn(Now);
            Assert(!hasBanner && returnGreetingAt==0,"No startup greeting after opt-out");
            prefs.Greeting=true;fullScreen=true;ShowGreeting(false);fullScreen=false;
            Assert(!hasBanner,"No greeting in full screen");
            ShowGreeting(false);ArrangeTestSurface();
            Assert(hasBanner && !expanded && bannerIcon.Child is Orbi && ChatFaces(surface,true)==1 && !ShowActivated,"Quiet startup and one visible Aylbi");
            Snapshot("startup-greeting");
            CheckGreetingFrames();
            QueueReturn(Now+3);Assert(returnGreetingAt==0,"Coalesce a wake with recent start");
            width.Value=86;LayoutSurface();
            Banner("timer","Таймер","Тест",2);ShowGreeting(true);
            Assert(bannerTitle.Text=="Таймер" && !(bannerIcon.Child is Orbi) && Canvas.GetLeft(bannerTitle)==64 &&
                bannerTitle.Opacity==1 && bannerBody.Opacity==1,"Timer has priority even during opening");
            ClearBanner();QueueReturn(Now+70);GreetingTick(Now+72);
            Assert(hasBanner && bannerTitle.Text=="С возвращением!" && returnGreetingAt==0,"One delayed interactive wake");
            CheckGreetingFrames();
            ClearBanner();BeginChatGreeting();
            Assert(welcomeTitle.Text==GreetingAt(DateTime.Now.Hour),"Manual launch greets in existing chat UI");
            GreetingTick(Now+8);Assert(welcomeTitle.Text=="Чем помочь?","Manual greeting expires");
            lastGreeting=-60;
        }
        sealed partial class Center {
            void StartupPage() {
                Heading("При запуске",null);
                var prefs=host.prefs;
                bool? state=host.StartupChoice;
                bool active=state==true;
                UI.Panel(body,0,0,360,247,19,card);
                UI.Put(body,UI.Icon("power",20,cyan),17,18);
                UI.Text(body,"Автозапуск",47,14,202,18,UI.White,true);
                UI.Text(body,state.HasValue?(active?"Вкл.":"Выкл."):Distribution.Preview?"Пробная":"Windows",
                    244,17,97,14,active?cyan:UI.Grey,true,TextAlignment.Right);
                string copy=Distribution.Store?"Запуском при входе управляет Windows. Выбери Атлейру в списке автозагрузки.":
                    Distribution.Preview?"Пробная версия сохраняет автозапуск основной Атлейры без изменений.":
                    !state.HasValue?"Не удалось проверить запись или она принадлежит другой копии. Проверь список автозагрузки в Windows.":
                    active?"При входе в Windows островок откроется свёрнутым. Если он не появляется, проверь автозагрузку в Windows.":
                    "При входе в Windows островок сможет запускаться свёрнутым. Чат откроется только по твоей команде.";
                Paragraph(body,17,50,326,68,copy,14);
                if(state.HasValue) {
                    Btn(body,16,124,328,active?"Отключить автозапуск":"Включить автозапуск",delegate {
                        if(!host.checking && !Preferences.SetAutoStart(!active))
                            host.SettingsNotice("Не удалось изменить автозапуск. Проверь настройки Windows.","Автозапуск");
                        Page(Section.Startup,false);
                    },!active,null,43);
                    UI.Text(body,LastStart(prefs.LastTrayUtc),12,178,336,13,UI.Grey,false,TextAlignment.Center);
                }
                if(!Distribution.Preview) {
                    var settings=Btn(body,12,state.HasValue?202:125,336,"Проверить в Windows  ↗",delegate {
                        if(!host.checking && !Distribution.OpenSystemPage(false))
                            host.SettingsNotice("Открой «Автозагрузка» в параметрах Windows.","Автозапуск");
                    },false,cyan,37);
                    settings.Background=state.HasValue?UI.Clear:line;
                }
                UI.Panel(body,0,260,360,246,19,card);
                UI.Put(body,UI.Icon("spark",20,cyan),17,278);
                UI.Text(body,"Приветствие Айлби",47,274,251,18,UI.White,true);
                UI.Text(body,prefs.Greeting?"Вкл.":"Выкл.",274,277,67,14,prefs.Greeting?cyan:UI.Grey,true,TextAlignment.Right);
                Paragraph(body,17,311,326,67,"Айлби поздоровается при запуске Атлейры. После сна покажет приветствие, если островок свёрнут. Всё без звука.",14);
                UI.Panel(body,16,383,328,43,13,line);
                UI.Text(body,GreetingAt(DateTime.Now.Hour),29,393,171,15,UI.White,true);
                UI.Text(body,"Айлби на связи",195,395,135,13,cyan,false,TextAlignment.Right);
                Btn(body,16,446,328,prefs.Greeting?"Выключить приветствие":"Включить приветствие",delegate {
                    prefs.Greeting=!prefs.Greeting;
                    if(!prefs.Greeting) {host.returnGreetingAt=0;host.GreetingTick(Now);}
                    if(!host.Save()) prefs.Greeting=!prefs.Greeting;
                    Page(Section.Startup,false);
                },!prefs.Greeting,null,43);
            }
        }
    }
}
