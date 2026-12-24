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
                new Stopover("Удобное место","Потяни за шапку, чтобы перенести островок. За угол с точками можно растянуть чат. Ctrl и колесо меняют размер текста.",35,10,Math.Max(76,Canvas.GetLeft(historyButton)-43),43)
            };
            if(touring) {tourStep=-1;TourFrame(tourElapsed);}
        }
        bool touring,tourPaused;
        int tourStep;
        double tourEpoch,tourElapsed;
        Canvas tourLayer,tourPointer;
        Border tourRing;
        Button tourNext,tourPause;
        TextBlock tourHead,tourNote,tourIndex;
        Border[] tourDots;
        readonly DispatcherTimer tourTimer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(33)};
        void MakeTour() {
            if(touring) EndTour();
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
                tourElapsed=(tourStep+1)*StepSeconds;
                tourEpoch=Now-tourElapsed;
                TourFrame(tourElapsed);
            },Accent);
            tourNext.Foreground=UI.Dark;
            tourPointer=UI.Box(tourLayer,0,0,94,34);tourPointer.IsHitTestVisible=false;
            UI.Put(tourPointer,UI.Icon("pointer",32,UI.Dark),-7,-5);
            UI.Put(tourPointer,UI.Icon("pointer",27,Accent),-5,-4);
            var tag=UI.Box(tourPointer,16,12,56,23);
            UI.Panel(tag,0,0,56,23,11,Accent);
            UI.Text(tag,"Орби",0,2,56,12.5,UI.Dark,true,TextAlignment.Center);
            UI.Show(tourLayer,false);
        }
        void StartTour(bool automatic) {
            if(page!=Page.Agent || speech.Busy || ai!=null || chatGeneration!=null || downloading!=null || !expanded) return;
            CloseChatMenu(false);EndTour();ShowHistory(false);
            if(!prefs.MetOrbi) {prefs.MetOrbi=true;Save();}
            if(!automatic && !Motion) tourPaused=true;
            else tourPaused=false;
            tourStep=-1;tourElapsed=0;tourEpoch=Now;touring=true;
            UI.Show(tourLayer,true);UI.Show(tourPause,Motion);
            tourPause.Content=UI.Icon("pause",18,UI.White);
            UI.Name(tourPause,"Приостановить показ");
            ChatStatus(null);
            UpdateTourBackground();TourFrame(0);
            if(Motion && !checking) tourTimer.Start();
        }
        void PauseTour() {
            tourPaused=!tourPaused;
            if(tourPaused) tourTimer.Stop();
            else {tourEpoch=Now-tourElapsed;tourTimer.Start();}
            tourPause.Content=UI.Icon(tourPaused?"play":"pause",18,UI.White);
            UI.Name(tourPause,tourPaused?"Продолжить показ":"Приостановить показ");
        }
        void AdvanceTour(object sender,EventArgs e) {
            tourElapsed=Now-tourEpoch;
            if(!touring || !Motion || page!=Page.Agent || tourElapsed>=tourSteps.Length*StepSeconds) {EndTour();return;}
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
            double t=Motion?Math.Min(1,Math.Max(0,(seconds-n*StepSeconds)/.82)):1;
            double f=t*t*(3-2*t);
            var from=n==0?new Point(commandPage.Width*.5,commandPage.Height*.29):tourSteps[n-1].Tip;
            double x=from.X*(1-f)+step.Tip.X*f,y=from.Y*(1-f)+step.Tip.Y*f-38*Math.Sin(Math.PI*f);
            Canvas.SetLeft(tourPointer,x);Canvas.SetTop(tourPointer,y);
            Canvas.SetLeft((UIElement)tourPointer.Children[2],x>commandPage.Width-79?-56:16);
            Canvas.SetTop((UIElement)tourPointer.Children[2],y>commandPage.Height-54?-14:12);
            tourRing.Opacity=.2+.8*f;
        }
        void UpdateTourBackground() {
            bool intro=touring || (ChatBook.Current.Messages.Count==0 && choices.Count==0);
            UI.Show(welcome,intro);UI.Show(transcript,!intro);
            LayoutWelcome(chatArea.Width,chatArea.Height);
        }
        void EndTour() {
            if(!touring) return;
            touring=false;tourTimer.Stop();UI.Show(tourLayer,false);UpdateTourBackground();
        }
    }
}
