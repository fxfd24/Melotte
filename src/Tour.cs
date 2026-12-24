using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Automation;
using System.Windows.Threading;

namespace Orbit {
    partial class Island {
        // A drawn pointer lives inside the chat. The tutorial does not send input,
        // activate programs or obtain a desktop observation.
        const double StepSeconds=4.2;
        sealed class Stopover {
            public readonly string Name,Text;
            public readonly Rect Target;
            public readonly Point Tip;
            public Stopover(string name,string text,double x,double y,double w,double h) {
                Name=name;Text=text;Target=new Rect(x,y,w,h);
                Tip=new Point(x+w*.70,y+h*.68);
            }
        }
        Stopover[] tourSteps=new Stopover[6];
        Canvas tourGuide;
        void LayoutTour() {
            if(tourLayer==null) return;
            double w=commandPage.Width,h=commandPage.Height,cy=Canvas.GetTop(composer);
            tourLayer.Width=w;tourLayer.Height=h;
            tourPointer.Width=w;tourPointer.Height=h;
            double scale=Math.Min(1,w/360);
            tourGuide.RenderTransform=new ScaleTransform(scale,scale);
            Canvas.SetLeft(tourGuide,(w-360*scale)*.5);
            Canvas.SetTop(tourGuide,cy-195*scale);
            double dots=Canvas.GetLeft(chatOptions),button=chatOptions.Width;
            double keys=cy+Canvas.GetTop(modeButton);
            tourSteps=new[]{
                new Stopover("С чего начнём?","Напиши, что хочешь сделать. Например, «Оставь только планетку». Я помогу с настройкой.",1,cy,w-2,keys-cy-4),
                new Stopover("Можно голосом","Нажми на микрофон. При первом запуске предложу скачать распознавание русской речи. Запись останется на ПК.",w-106,keys,41,41),
                new Stopover("Выбери модель","Orbit Mini уже здесь. Для беседы я подберу модель по памяти твоего компьютера.",9,keys,modeButton.Width,41),
                new Stopover("Работа в приложениях","Дай задачу в режиме «Действия». Объясню следующий шаг и попрошу подтвердить его. Esc останавливает задачу.",Canvas.GetLeft(actionToggle),keys,actionToggle.Width,41),
                new Stopover("Всё под рукой","Нажми на три точки. Здесь собраны виджеты, навыки, защита эфира и этот обзор. Здесь же можно менять размер текста.",dots,10+Canvas.GetTop(chatOptions),button,button),
                new Stopover("Удобное место","Потяни за шапку, чтобы перенести островок. За угол с точками можно растянуть чат. Ctrl и колесо меняют размер текста.",48,10,Canvas.GetLeft(historyButton)-51,43)
            };
            if(touring) {tourStep=-1;TourFrame(tourElapsed);}
        }
        bool touring,tourPaused;
        int tourStep;
        double tourEpoch,tourElapsed;
        Canvas tourLayer,pointerLabel;
        RingPointer tourPointer;
        readonly DispatcherTimer cueTimer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(33)};
        double cueEpoch;
        bool CursorMotion {get{return Motion && prefs.AnimateOrbi;}}
        Point PlanetCenter {
            get {
                return new Point(Canvas.GetLeft(chatFace)+27.2,Canvas.GetTop(chatHead)+22.68+headerPlanet.Lift*.412);
            }
        }
        void CueActions() {
            if(!CursorMotion || checking || !IsChat || !IsVisible || !actionMode) return;
            cueEpoch=Now;
            cueTimer.Start();CueFrame(0);
        }
        void AdvanceCue(object sender,EventArgs e) {
            double elapsed=Now-cueEpoch;
            if(elapsed>=1.82 || !CursorMotion || touring || !IsChat || !IsVisible || !actionMode || historyOpen || menuShown) {
                EndCue();return;
            }
            CueFrame(elapsed);
        }
        void CueFrame(double t) {
            var end=new Point(Canvas.GetLeft(actionToggle)+actionToggle.Width*.68,
                Canvas.GetTop(composer)+Canvas.GetTop(actionToggle)+24);
            planet.FocusPoint=Orbi.Target(end.X-commandPage.Width*.5,end.Y-130,124);
            tourPointer.Frame(headerPlanet,PlanetCenter,end,Math.Min(1,Math.Min(t/1.03,(1.82-t)/.55)),.85,26.35/.85);
        }
        void EndCue() {
            cueTimer.Stop();
            if(tourPointer!=null && headerPlanet!=null && !touring) {
                tourPointer.Reset(headerPlanet);
                if(planet!=null) planet.FocusPoint=null;
            }
        }
        Border tourRing;
        Button tourNext,tourPause;
        TextBlock tourHead,tourNote,tourIndex;
        Border[] tourDots;
        readonly DispatcherTimer tourTimer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(33)};
        void MakeTour() {
            if(touring) EndTour();
            EndCue();cueTimer.Tick-=AdvanceCue;cueTimer.Tick+=AdvanceCue;
            tourTimer.Tick-=AdvanceTour;
            tourTimer.Tick+=AdvanceTour;
            tourLayer=UI.Box(commandPage,0,0,360,600);
            tourRing=UI.Panel(tourLayer,0,0,1,1,16,UI.Clear);
            tourRing.BorderBrush=Accent;tourRing.BorderThickness=new Thickness(2);tourRing.IsHitTestVisible=false;
            var guide=tourGuide=UI.Box(tourLayer,0,241,360,180);
            var border=UI.Panel(guide,0,0,360,180,22,Artwork.Ink("#161D2C"));
            border.BorderBrush=Artwork.Ink("#465474");border.BorderThickness=new Thickness(1);
            tourIndex=UI.Text(guide,"",17,13,157,12.5,Accent,true);
            tourDots=new Border[tourSteps.Length];
            for(int i=0;i<tourDots.Length;i++) tourDots[i]=UI.Panel(guide,188+i*26,20,20,4,2,UI.Soft);
            tourHead=UI.Text(guide,"",17,36,329,18,UI.White,true);
            tourNote=UI.Text(guide,"",17,64,330,14.1,sideInk);
            tourNote.Height=62;tourNote.TextWrapping=TextWrapping.Wrap;
            AutomationProperties.SetLiveSetting(tourNote,AutomationLiveSetting.Polite);
            UI.Button(guide,9,130,119,40,"Завершить","Завершить знакомство",EndTour).Foreground=sideInk;
            tourPause=UI.Symbol(guide,156,130,40,"pause","Приостановить показ",PauseTour,UI.White,UI.Soft);
            tourNext=UI.Button(guide,205,130,141,40,"Дальше","Следующий шаг",delegate {
                if(tourStep+1>=tourSteps.Length) {EndTour();return;}
                tourElapsed=(tourStep+1)*StepSeconds+(tourPaused?1.38:0);
                tourEpoch=Now-tourElapsed;
                TourFrame(tourElapsed);
            },Accent);
            tourNext.Foreground=UI.Dark;
            tourPointer=UI.Put(commandPage,new RingPointer(Accent){Width=360,Height=600,Opacity=0},0,0);
            var tag=pointerLabel=UI.Box(commandPage,16,12,56,23);
            tag.IsHitTestVisible=false;UI.Show(tag,false);
            UI.Panel(tag,0,0,56,23,11,Accent);
            UI.Text(tag,"Орби",0,2,56,12.5,UI.Dark,true,TextAlignment.Center);
            UI.Show(tourLayer,false);
        }
        void StartTour(bool automatic) {
            if(page!=Page.Agent || speech.Busy || ai!=null || chatGeneration!=null || downloading!=null || !expanded) return;
            CloseChatMenu(false);EndTour();ShowHistory(false);
            if(!prefs.MetOrbi) {prefs.MetOrbi=true;Save();}
            tourPaused=!CursorMotion;
            tourStep=-1;tourElapsed=0;tourEpoch=Now;touring=true;
            UI.Show(tourLayer,true);UI.Show(tourPause,CursorMotion);
            tourPause.Content=UI.Icon("pause",18,UI.White);
            UI.Name(tourPause,"Приостановить показ");
            AssistantStatus(null);
            UpdateTourBackground();TourFrame(0);
            if(CursorMotion && !checking) tourTimer.Start();
        }
        void PauseTour() {
            tourPaused=!tourPaused;
            if(tourPaused) tourTimer.Stop();
            else if(CursorMotion && !checking) {tourEpoch=Now-tourElapsed;tourTimer.Start();}
            tourPause.Content=UI.Icon(tourPaused?"play":"pause",18,UI.White);
            UI.Name(tourPause,tourPaused?"Продолжить показ":"Приостановить показ");
        }
        void AdvanceTour(object sender,EventArgs e) {
            tourElapsed=Now-tourEpoch;
            if(!touring || !CursorMotion || page!=Page.Agent || tourElapsed>=tourSteps.Length*StepSeconds) {EndTour();return;}
            TourFrame(tourElapsed);
        }
        void TourFrame(double seconds) {
            int n=(int)Math.Max(0,Math.Min(tourSteps.Length-1,seconds/StepSeconds));
            Stopover step=tourSteps[n];
            if(tourStep!=n) {
                tourStep=n;
                tourHead.Text=step.Name;tourNote.Text=step.Text;
                tourIndex.Text="Знакомство    "+(n+1)+" / "+tourSteps.Length;
                tourNext.Content=n==tourSteps.Length-1?"В чат":"Дальше";
                UI.Name(tourNext,n==tourSteps.Length-1?"Завершить и вернуться в чат":"Следующая подсказка");
                for(int i=0;i<tourDots.Length;i++) tourDots[i].Background=i<=n?Accent:chatEdge;
                var r=step.Target;
                tourRing.Width=r.Width+4;tourRing.Height=r.Height+4;
                Canvas.SetLeft(tourRing,r.X-2);Canvas.SetTop(tourRing,r.Y-2);
            }
            bool moving=CursorMotion;
            double local=seconds-n*StepSeconds;
            double fraction=moving?RingPointer.Ease(local/(n==0?1.18:.82)):1;
            var target=n==0?step.Tip:RingPointer.At(tourSteps[n-1].Tip,step.Tip,fraction);
            double phase=moving?Math.Max(0,Math.Min(1,Math.Min(seconds/1.18,(StepSeconds*tourSteps.Length-seconds)/.66))):1;
            tourPointer.Frame(headerPlanet,PlanetCenter,target,phase);
            if(!moving) {
                headerPlanet.Departure=0;headerPlanet.FocusPoint=null;
            }
            Point tip=tourPointer.Tip;
            if(moving && phase>0) planet.FocusPoint=Orbi.Target(tip.X-commandPage.Width*.5,tip.Y-130,124);
            else planet.FocusPoint=null;
            // The label travels with the arrow. Leave the controls uncovered at rest.
            double opacity=moving?RingPointer.Ease((phase-.51)/.2)*(1-RingPointer.Ease((local-1.05)/.32)):0;
            UI.Show(pointerLabel,opacity>.001);
            pointerLabel.Opacity=opacity;
            Canvas.SetLeft(pointerLabel,tip.X>commandPage.Width-79?tip.X-58:tip.X+19);
            Canvas.SetTop(pointerLabel,tip.Y>commandPage.Height-54?tip.Y-14:tip.Y+19);
            tourRing.Opacity=.2+.8*fraction;
        }
        void UpdateTourBackground() {
            bool intro=touring || (ChatBook.Current.Messages.Count==0 && choices.Count==0);
            UI.Show(welcome,intro);UI.Show(transcript,!intro);
            LayoutWelcome(chatArea.Width,chatArea.Height);
        }
        void EndTour() {
            if(!touring) {EndCue();return;}
            touring=false;tourTimer.Stop();tourPointer.Reset(headerPlanet);planet.FocusPoint=null;
            UI.Show(pointerLabel,false);UI.Show(tourLayer,false);UpdateTourBackground();
            UpdateChatNote();AnimateAgent();
        }
    }
}
