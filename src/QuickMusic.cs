using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Orbit {
    partial class Island {
        // Only a pointer over the album/title arms the dwell. Transport buttons
        // never start a timer, even when the user leaves the pointer on pause.
        static readonly string[] MusicLooks={"Круг","Волна","Строка","Обычный вид"};
        static readonly string[] DwellNames={"0,5 с","0,9 с","1,5 с","По клику"};
        static readonly double[] DwellSeconds={.5,.9,1.5,0};
        static readonly double[] IntroSeconds={2,4,6};
        const double QuickWidth=366,QuickHeight=60;
        Canvas recordBadge,quickStrip,quickFace,quickInfo,quickKeys;
        Meter coverWave;
        System.Windows.Shapes.Path recordArc;
        int arcMark=-1;
        Image roundCover,wideCover,quickCover;
        Border recordDot,quickLight,quickProgress;
        TextBlock briefTitle,briefArtist,quickTitle,quickArtist;
        Button quickPlay,quickInfoButton;
        readonly DispatcherTimer dwellTimer=new DispatcherTimer(DispatcherPriority.Input);
        bool quick,recordVisible;
        int previousMusicLook=-1;
        double quickLeave,dwellStart,quickIntroUntil;
        // Keep a consistent media snapshot while Windows updates metadata and artwork independently.
        bool HasSession,recordPlaying;
        string recordName="",recordBy="";
        ImageSource recordArt;
        void SyncQuick(bool ready,bool playing,ImageSource art,string title,string who) {
            recordName=title??"";recordBy=who??"";recordArt=art;
            HasSession=ready && (playing || recordName.Length!=0);recordPlaying=ready && playing;
            if(!recordPlaying) {
                quickIntroUntil=0;
                if(trackBanner) ClearBanner();
            }
            RefreshClock();QuickUpdate();
            string signature=recordName+"\n"+recordBy;
            if(recordPlaying && signature!=lastTrack && recordName.Length>0) {
                if(prefs.ShowTrack && prefs.MusicLook!=2) {
                    if(quick) {
                        quickIntroUntil=Now+IntroSeconds[prefs.TrackIntro];
                        FillQuick(recordPlaying,recordArt,recordName,recordBy);
                    } else Banner("music",recordName,recordBy,IntroSeconds[prefs.TrackIntro]);
                }
                lastTrack=signature;
            }
            if(!ready) lastTrack="";
        }
        bool CanPeek {get {return prefs.QuickMusic && HasSession && !expanded && !movingWindow && !draggingOut && !alarm && (!hasBanner || trackBanner);}}
        ImageSource CoverDemo {
            get {
                var image=night;
                return new System.Windows.Media.Imaging.CroppedBitmap(image,new Int32Rect(
                    (int)(image.PixelWidth*.475),0,image.PixelHeight,image.PixelHeight));
            }
        }
        void MakeQuick() {
            quick=false;quickLeave=0;recordVisible=false;previousMusicLook=-1;
            dwellTimer.Stop();dwellTimer.Tick-=MusicDwell;dwellTimer.Tick+=MusicDwell;
            recordBadge=UI.Box(compact,0,0,245,52);
            recordBadge.IsHitTestVisible=false;
            var fallback=CoverDemo;
            roundCover=UI.Picture(recordBadge,fallback,4,4,44,22);
            recordArc=UI.Put(recordBadge,new System.Windows.Shapes.Path {Stroke=Accent,StrokeThickness=2.2,
                StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round},0,0);
            arcMark=-1;
            recordDot=UI.Panel(recordBadge,26,26,21,21,11,islandBackground);
            recordDot.Child=UI.Icon("pause",13,Accent);
            recordDot.Padding=new Thickness(4);
            wideCover=UI.Picture(recordBadge,fallback,6,6,40,16);
            coverWave=UI.Put(recordBadge,new Meter(Accent),58,15);
            briefTitle=UI.Text(recordBadge,"",56,4,150,15.2,UI.White,true);
            briefArtist=UI.Text(recordBadge,"",56,25,150,12.7,UI.Grey);
            UI.Show(recordBadge,false);
            quickStrip=UI.Box(surface,0,0,QuickWidth,QuickHeight);
            quickStrip.Background=UI.Clear;UI.Show(quickStrip,false);

            quickFace=UI.Box(quickStrip,0,5,57,50);
            quickFace.Background=UI.Clear;
            var mascot=UI.Put(quickFace,new Orbi(true),-1,3);
            mascot.Set(Model.Neural(BrainKey),Orbi.Mood.Ready,false);
            DragHandle(quickFace,true);UI.Name(quickFace,"Чат с Орби");

            quickInfo=UI.Box(quickStrip,64,5,150,50);
            quickLight=UI.Panel(quickInfo,0,0,150,50,17,Accent);
            quickLight.Opacity=0;
            quickCover=UI.Picture(quickInfo,fallback,5,5,40,13);
            quickTitle=UI.Text(quickInfo,"",53,4,91,14.4,UI.White,true);
            quickArtist=UI.Text(quickInfo,"",53,25,91,12.3,sideInk);
            quickProgress=UI.Panel(quickInfo,53,45,0,2.4,1.2,Accent);
            quickInfoButton=UI.Button(quickInfo,0,0,150,50,"","Открыть плеер",delegate{OpenMusic(false);},null,17);
            quickInfoButton.MouseEnter+=delegate {BeginMusicDwell();};
            quickInfoButton.MouseLeave+=delegate {ResetMusicDwell();};
            quickInfoButton.PreviewMouseDown+=delegate {ResetMusicDwell();};

            quickKeys=UI.Box(quickStrip,218,6,140,48);
            UI.Symbol(quickKeys,0,2,43,"prev","Предыдущий трек",delegate {SkipMusic(-1);},UI.White,null,21);
            quickPlay=UI.Symbol(quickKeys,45,0,48,"play","Воспроизвести",delegate{SkipMusic(0);},UI.Dark,Accent,22);
            UI.Symbol(quickKeys,95,2,43,"next","Следующий трек",delegate{SkipMusic(1);},UI.White,null,21);
            ArrangeKeys();
        }
        void ArrangeKeys() {
            // Keep the planet under the pointer for left, centre and right docking.
            bool right=prefs.Anchor>=.72,mid=prefs.Anchor>.28 && !right;
            Canvas.SetLeft(quickFace,right?305:mid?155:3);
            Canvas.SetLeft(quickInfo,right?152:mid?6:62);
            Canvas.SetLeft(quickKeys,right?8:220);
        }
        void SkipMusic(int direction) {
            if(!quick || checking || !HasSession) return;
            ResetMusicDwell();
            if(direction<0) media.Previous();
            else if(direction>0) media.Next();
            else media.Toggle();
        }
        void FillQuick(bool playing,ImageSource art,string title,string who) {
            if(!prefs.HoverTitle && quickIntroUntil==0 && prefs.MusicLook!=2) {title="";who=prefs.PlayerDwell==3?"Открыть":"Удерживай";}
            quickTitle.Text=title.Length>0?title:"Плеер";
            quickArtist.Text=who.Length>0?who:playing?"Играет":"На паузе";
            quickCover.Source=art??night;
            quickPlay.Content=UI.Icon(playing?"pause":"play",22,UI.Dark);
            UI.Name(quickPlay,playing?"Пауза":"Продолжить");
            UI.Name(quickInfoButton,(prefs.PlayerDwell==3?"Открыть плеер":"Задержи курсор или нажми, чтобы открыть плеер")+
                (title.Length==0?"":"\n"+title));
            ToolTipService.SetInitialShowDelay(quickInfoButton,1750);
        }
        void ExpireQuickIntro(double now) {
            if(quickIntroUntil<=0 || now<quickIntroUntil) return;
            quickIntroUntil=0;
            if(quick) FillQuick(recordPlaying,recordArt,recordName,recordBy);
        }
        void QuickEnter() {
            quickLeave=0;
            if(quick || !CanPeek) return;
            if(trackBanner) ClearBanner();
            hoverDeadline=0;quick=true;
            ArrangeKeys();
            FillQuick(recordPlaying,recordArt,recordName,recordBy);
            Retarget();
        }
        void QuickExit(bool settle) {
            if(!quick) return;
            quick=false;quickLeave=quickIntroUntil=0;ResetMusicDwell();
            if(settle) Retarget();
        }
        void QuickUpdate() {
            if(quick && !CanPeek) {QuickExit(true);return;}
            if(quick) FillQuick(recordPlaying,recordArt,recordName,recordBy);
            else if(surface.IsMouseOver && CanPeek) QuickEnter();
        }
        bool ShowRecord() {
            bool show=recordPlaying && prefs.MusicLook<3 && !(prefs.Appearance==2 && (countdown.Running || stopwatch.Running));
            if(show) {
                FillRecord(prefs.MusicLook,recordArt,recordName,recordBy);
                if(prefs.MusicLook==0 && !expanded && !quick && !hasBanner) DrawProgress(media.Duration>0?media.Position/media.Duration:0);
                return true;
            }
            if(recordVisible) {
                recordVisible=false;previousMusicLook=-1;
                compact.Height=0;UI.Show(recordBadge,false);
                UI.Name(compact,"Открыть чат с Орби");
            }
            return false;
        }
        void FillRecord(int style,ImageSource cover,string title,string artist) {
            var art=cover??night;
            if(roundCover.Source!=art) roundCover.Source=wideCover.Source=art;
            if(briefTitle.Text!=title) briefTitle.Text=title;
            if(briefArtist.Text!=artist) briefArtist.Text=artist;
            if(recordVisible && previousMusicLook==style) return;
            previousMusicLook=style;recordVisible=true;
            UI.Show(smallMeter,false);UI.Show(smallPlanet,false);UI.Show(weatherLabel,false);
            UI.Show(smallArt,false);UI.Show(compactText,false);UI.Show(recordBadge,true);
            UI.Show(wideCover,style!=0);UI.Show(roundCover,style==0);
            UI.Show(recordArc,style==0);UI.Show(recordDot,style==0);UI.Show(coverWave,style!=0);
            UI.Show(briefTitle,style==2);UI.Show(briefArtist,style==2);
            Canvas.SetLeft(coverWave,style==1?57:214);
            compact.Width=style==0?52:style==1?97:252;compact.Height=52;
            UI.Name(compact,prefs.QuickMusic?"Наведи для управления музыкой. Нажми на Орби для чата.":"Открыть чат с Орби");
            if(!expanded && !hasBanner && !alarm) Retarget();
        }
        void DrawProgress(double fraction) {
            int mark=(int)Math.Round(Math.Min(1,Math.Max(0,fraction))*180);
            if(mark==arcMark) return;
            arcMark=mark;
            if(mark<=0) {recordArc.Data=null;return;}
            if(mark>=180) {recordArc.Data=new EllipseGeometry(new Point(26,26),24.5,24.5);return;}
            double a=mark*Math.PI/90;
            var arc=new StreamGeometry();
            using(var g=arc.Open()) {
                g.BeginFigure(new Point(26,1.5),false,false);
                g.ArcTo(new Point(26+24.5*Math.Sin(a),26-24.5*Math.Cos(a)),new Size(24.5,24.5),0,mark>90,SweepDirection.Clockwise,true,false);
            }
            arc.Freeze();recordArc.Data=arc;
        }
        void OpenMusic(bool hover) {
            if(!quick || !HasSession) return;
            QuickExit(false);
            OpenPanel(Page.Music);
            hoverOpened=hover;
        }
        void BeginMusicDwell() {
            ResetMusicDwell();
            if(!quick || prefs.PlayerDwell==3 || movingWindow || Mouse.LeftButton==MouseButtonState.Pressed) return;
            dwellStart=Now;MusicHighlight(.01);
            dwellTimer.Interval=TimeSpan.FromMilliseconds(Motion?25:80);
            dwellTimer.Start();
        }
        void MusicHighlight(double part) {
            quickLight.Opacity=part<=0?0:.05+part*.12;
            quickProgress.Width=part<=0?0:Math.Max(2,89*Math.Min(part,1));
        }
        void ResetMusicDwell() {
            dwellTimer.Stop();dwellStart=0;
            MusicHighlight(0);
        }
        void MusicDwell(object sender,EventArgs args) {
            MusicDwellAt(Now,quickInfoButton.IsMouseOver && IsVisible,Mouse.LeftButton==MouseButtonState.Pressed);
        }
        void MusicDwellAt(double time,bool over,bool pressed) {
            if(dwellStart<=0 || !quick || !over || !CanPeek || prefs.PlayerDwell==3 || pressed) {ResetMusicDwell();return;}
            double fraction=(time-dwellStart)/DwellSeconds[prefs.PlayerDwell];
            if(fraction>=1) {ResetMusicDwell();OpenMusic(true);}
            else if(Motion) MusicHighlight(fraction);
        }
    }
}
