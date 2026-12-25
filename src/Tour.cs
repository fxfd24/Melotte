using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Automation;
using System.Windows.Media.Animation;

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
                Tip=new Point(x+w*(w>190?.867:.61),y+h-(w>190?Math.Min(h*.44,30):7));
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
                new Stopover("Выбери модель","Aylbi Mini уже здесь. Для беседы я подберу модель по памяти твоего компьютера.",9,keys,modeButton.Width,41),
                new Stopover("Работа в приложениях","Включи «Действия» и опиши задачу. Перед работой покажу окно и спрошу разрешение. Esc останавливает задачу.",Canvas.GetLeft(actionToggle),keys,actionToggle.Width,41),
                new Stopover("Всё под рукой","Нажми на три точки. Здесь собраны виджеты, навыки, защита эфира и этот обзор. Здесь же можно менять размер текста.",dots,10+Canvas.GetTop(chatOptions),button,button),
                new Stopover("Удобное место","Потяни за шапку, чтобы перенести островок. За угол с точками можно растянуть чат. Ctrl и колесо меняют размер текста.",48,10,Canvas.GetLeft(historyButton)-51,43)
            };
            Canvas.SetLeft(actionCue,Canvas.GetLeft(actionToggle)-2);
            Canvas.SetTop(actionCue,Canvas.GetTop(actionToggle)-2);
            actionCue.Width=actionToggle.Width+4;actionCue.Height=actionToggle.Height+4;
            if(touring) {tourStep=-1;TourFrame(tourElapsed);}
        }
        bool touring,tourPaused;
        int tourStep;
        double tourEpoch,tourElapsed;
        Canvas tourLayer;
        RingPointer tourPointer;
        Border actionCue;
        Point? skippedFrom;
        double skippedPhase,tourPhase;
        int skippedStep;
        bool CursorMotion {get{return Motion && prefs.AnimateOrbi;}}
        Point PlanetCenter {
            get {
                return new Point(Canvas.GetLeft(chatFace)+27.2,Canvas.GetTop(chatHead)+22.68+headerPlanet.Lift*.412);
            }
        }
        // Preparing a draft grants no access. Keep the ring on the planet
        // and highlight just the button, without crossing the conversation.
        void CueActions() {
            EndCue();
            if(!CursorMotion || checking || !IsChat || !IsVisible || !actionMode) return;
            var pulse=new DoubleAnimationUsingKeyFrames {FillBehavior=FillBehavior.Stop};
            pulse.KeyFrames.Add(new LinearDoubleKeyFrame(0,KeyTime.FromTimeSpan(TimeSpan.Zero)));
            pulse.KeyFrames.Add(new SplineDoubleKeyFrame(.96,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(185)),new KeySpline(.2,0,0,1)));
            pulse.KeyFrames.Add(new LinearDoubleKeyFrame(.96,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(430))));
            pulse.KeyFrames.Add(new SplineDoubleKeyFrame(0,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(1070)),new KeySpline(.25,0,.2,1)));
            actionCue.BeginAnimation(OpacityProperty,pulse);
        }
        void EndCue() {
            if(actionCue!=null) actionCue.BeginAnimation(OpacityProperty,null);
        }
        Border tourRing;
        Button tourNext,tourPause;
        TextBlock tourHead,tourNote,tourIndex;
        Border[] tourDots;
        readonly MotionClock tourTimer=new MotionClock();
        void MakeTour() {
            if(touring) EndTour();
            EndCue();
            actionCue=UI.Panel(composer,0,0,1,1,23,UI.Clear);
            actionCue.BorderBrush=Accent;actionCue.BorderThickness=new Thickness(1.7);
            actionCue.Opacity=0;actionCue.IsHitTestVisible=false;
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
                // Continue from the position actually shown, even on rapid clicks.
                skippedStep=tourStep+1;
                skippedFrom=!tourPaused && CursorMotion?(Point?)tourPointer.Tip:null;
                skippedPhase=tourPhase;
                tourElapsed=skippedStep*StepSeconds+(tourPaused?1.38:0);
                if(CursorMotion && !tourPaused && !checking) tourTimer.Start();
                tourEpoch=Now-tourElapsed;
                TourFrame(tourElapsed);
            },Accent);
            tourNext.Foreground=UI.Dark;
            tourPointer=UI.Put(commandPage,new RingPointer(Accent){Width=360,Height=600,Opacity=0},0,0);
            UI.Show(tourLayer,false);
        }
        void StartTour(bool automatic) {
            if(page!=Page.Agent || speech.Busy || ai!=null || chatGeneration!=null || downloading!=null || !expanded) return;
            CloseChatMenu(false);EndTour();ShowHistory(false);
            if(!prefs.MetOrbi) {prefs.MetOrbi=true;Save();}
            tourPaused=!CursorMotion;
            tourStep=-1;tourElapsed=0;tourEpoch=Now;touring=true;skippedFrom=null;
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
            if(!touring || !CursorMotion || page!=Page.Agent || !IsVisible || !IsChat || tourElapsed>=tourSteps.Length*StepSeconds) {EndTour();return;}
            TourFrame(tourElapsed);
        }
        double TourPointerSize(Point tip) {
            double clearance=Math.Min(tip.X,commandPage.Width-tip.X);
            return .60+.24*RingPointer.Ease(clearance/23);
        }
        Point TourPath(Point from,Point target,double t) {
            if(t<=0) return from;
            if(t>=1) return target;
            double top=Canvas.GetTop(tourGuide);
            double bottom=top+180*Math.Min(1,commandPage.Width/360);
            bool down=target.Y>=bottom && from.Y<bottom;
            bool up=target.Y<top && from.Y>=top;
            if(!down && !up) return RingPointer.At(from,target,RingPointer.Ease(t));
            // The chat has a 17 DIP gutter on either side. Approach the gutter
            // before crossing the text, even when Next interrupts the first trip.
            bool left=from.Y>=top && from.Y<bottom ? from.X<commandPage.Width*.5 : down;
            double lane=left?Math.Min(0,Canvas.GetLeft(tourGuide)-6):commandPage.Width-8;
            double start=RingPointer.Ease(t/.27),end=RingPointer.Ease((t-.72)/.28);
            double along=RingPointer.Ease((t-.22)/.55);
            return new Point(from.X+(lane-from.X)*start+(target.X-lane)*end,
                from.Y+(target.Y-from.Y)*along);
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
            bool skip=n==skippedStep && skippedFrom.HasValue;
            double enter=n==0?1.12:.64;
            double remaining=StepSeconds*tourSteps.Length-seconds;
            var center=PlanetCenter;
            var from=skip?skippedFrom.Value:n==0?center:tourSteps[n-1].Tip;
            double fraction=moving?RingPointer.Ease(local/enter):1;
            double arrival=skip?skippedPhase+(1-skippedPhase)*fraction:n==0?local/enter:1;
            tourPhase=moving?Math.Max(0,Math.Min(1,Math.Min(arrival,remaining/.76))):1;
            Point tip;
            if(moving && remaining<.76) tip=RingPointer.At(center,step.Tip,RingPointer.Ease((tourPhase-.1)/.9));
            else if(!moving || fraction>=1) tip=step.Tip;
            else tip=TourPath(from,step.Tip,n==0?(arrival-.09)/.91:local/enter);
            double size=TourPointerSize(tip);
            tourPointer.Pose(moving?headerPlanet:null,center,tip,tourPhase,size,26.35/size);
            if(!moving) {headerPlanet.Departure=0;headerPlanet.FocusPoint=null;}
            planet.FocusPoint=moving && tourPhase>0?(Vector?)Orbi.Target(tip.X-commandPage.Width*.5,tip.Y-130,124):null;
            tourRing.Opacity=.18+.82*fraction;
            if(local>=enter && remaining>.76) tourTimer.Rest(StepSeconds-local-(n==tourSteps.Length-1?.76:0));
        }
        void UpdateTourBackground() {
            bool intro=touring || (ChatBook.Current.Messages.Count==0 && choices.Count==0);
            UI.Show(welcome,intro);UI.Show(transcript,!intro);
            LayoutWelcome(chatArea.Width,chatArea.Height);
        }
        void EndTour() {
            if(!touring) {EndCue();return;}
            touring=false;tourTimer.Stop();tourPointer.Reset(headerPlanet);planet.FocusPoint=null;
            skippedFrom=null;UI.Show(tourLayer,false);UpdateTourBackground();
            UpdateChatNote();AnimateAgent();
        }
    }
}
