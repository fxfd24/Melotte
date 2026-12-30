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
        static readonly string[] CoverNames={"Обложка","Винил","Айлби"};
        static readonly string[] DwellNames={"0,5 с","0,9 с","1,5 с","По клику"};
        static readonly double[] DwellSeconds={.5,.9,1.5,0};
        static readonly double[] IntroSeconds={2,4,6};
        const double QuickHeight=60;
        double QuickWidth {get{return 226+(quickKeys==null?140:quickKeys.Width);}}
        Canvas recordBadge,discFace,quickStrip,quickFace,quickInfo,quickKeys;
        Meter coverWave;
        System.Windows.Shapes.Path recordArc;
        int arcMark=-1;
        Image roundCover,wideCover,quickCover;
        Border recordDot,quickLight,quickProgress;
        TextBlock briefTitle,briefArtist,quickTitle,quickArtist;
        Button quickPlay,quickInfoButton;
        readonly DispatcherTimer dwellTimer=new DispatcherTimer(DispatcherPriority.Input);
        bool quick,recordVisible,recordPaused;
        bool? showingPlay;
        Point enteredAt;
        bool quickMoved;
        int previousMusicLook=-1;
        double quickLeave,dwellStart,quickIntroUntil;
        // Keep a consistent media snapshot while Windows updates metadata and artwork independently.
        bool HasSession,recordPlaying;
        string recordName="",recordBy="";
        ImageSource recordArt;
        void SyncQuick(bool ready,bool playing,ImageSource art,string title,string who,bool paused=true) {
            recordName=title??"";recordBy=who??"";recordArt=art;
            recordPlaying=ready && playing;
            recordPaused=ready && !playing && paused && recordName.Length!=0;
            HasSession=recordPlaying || recordPaused;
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
        bool CanPeek {get {return prefs.QuickMusic && (gesture==null || quick) && HasSession && !expanded && !movingWindow && !draggingOut && !alarm && (!hasBanner || trackBanner);}}
        ImageSource CoverDemo {
            get {
                var image=night;
                return new System.Windows.Media.Imaging.CroppedBitmap(image,new Int32Rect(
                    (int)(image.PixelWidth*.475),0,image.PixelHeight,image.PixelHeight));
            }
        }
        // The circular face is shared between the real player and the settings preview.
        // Paused is a state, so its icon is never painted over a playing track.
        static Image MusicFace(Canvas host,int style,ImageSource art,Brush colour,bool universe) {
            if(style==0) return UI.Picture(host,art,0,0,44,22);
            if(style==2) {
                var planet=UI.Put(host,new Orbi(true),-.5,5.5);
                planet.RenderTransform=new ScaleTransform(.75,.75);
                planet.Set(universe,Orbi.Mood.Ready,false);
                return null;
            }
            var disk=new LinearGradientBrush {StartPoint=new Point(.1,.14),EndPoint=new Point(.9,.86)};
            string[] tones={"#151927","#525C78","#1E2439","#101522","#394057","#111520"};
            for(int i=0;i<tones.Length;i++) disk.GradientStops.Add(new GradientStop(
                (Color)ColorConverter.ConvertFromString(tones[i]),i*.2));
            disk.Freeze();
            UI.Panel(host,0,0,44,44,22,disk);
            for(int ring=1;ring<13;ring+=3) {
                double d=44-ring*2;
                var groove=UI.Panel(host,ring,ring,d,d,d*.5,UI.Clear);
                groove.BorderBrush=Artwork.Ink("#76B8C6DA");groove.BorderThickness=new Thickness(.52);
            }
            UI.Panel(host,13,13,18,18,9,colour);
            UI.Panel(host,19,19,6,6,3,UI.Dark);
            return null;
        }
        void MakeQuick() {
            quick=false;quickLeave=dwellStart=quickIntroUntil=0;recordVisible=false;previousMusicLook=-1;showingPlay=null;
            dwellTimer.Stop();dwellTimer.Tick-=MusicDwell;dwellTimer.Tick+=MusicDwell;
            recordBadge=UI.Box(compact,0,0,245,52);
            recordBadge.IsHitTestVisible=false;
            var fallback=CoverDemo;
            discFace=UI.Box(recordBadge,4,4,44,44);
            roundCover=MusicFace(discFace,prefs.CoverStyle,fallback,Accent,Model.Neural(BrainKey));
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
            double n=IslandLayout.TransportWidth(placement.Visible(IslandLayout.Player).Length);
            quickStrip=UI.Box(surface,0,0,226+n,QuickHeight);
            quickStrip.Background=UI.Clear;UI.Show(quickStrip,false);

            quickFace=UI.Box(quickStrip,0,5,57,50);
            quickFace.Background=UI.Clear;
            miniPlanet=UI.Put(quickFace,new Orbi(true),-1,3);
            miniPlanet.Set(Model.Neural(BrainKey),Orbi.Mood.Ready,false);
            PlanetHandle(quickFace,"Чат с Айлби");
            quickStrip.PreviewMouseMove+=delegate {QuickIntent();};

            quickInfo=UI.Box(quickStrip,64,5,150,50);
            quickLight=UI.Panel(quickInfo,0,0,150,50,17,Accent);
            quickLight.Opacity=0;
            quickCover=UI.Picture(quickInfo,fallback,5,5,40,13);
            quickTitle=UI.Text(quickInfo,"",53,4,91,14.4,UI.White,true);
            quickArtist=UI.Text(quickInfo,"",53,25,91,12.3,sideInk);
            quickProgress=UI.Panel(quickInfo,53,45,0,2.4,1.2,Accent);
            quickInfoButton=UI.Button(quickInfo,0,0,150,50,"","Открыть плеер",delegate{OpenMusic(false);},null,17);
            quickInfoButton.MouseEnter+=delegate {MaybeDwell();};
            quickInfoButton.MouseMove+=delegate {MaybeDwell();};
            quickInfoButton.MouseLeave+=delegate {ResetMusicDwell();};
            quickInfoButton.PreviewMouseDown+=delegate {ResetMusicDwell();};

            quickKeys=UI.Box(quickStrip,218,6,n,48);
            var prev=UI.Symbol(quickKeys,0,2,43,"prev","Предыдущий трек",delegate {SkipMusic(-1);},UI.White,null,21);
            quickPlay=UI.Symbol(quickKeys,45,0,48,"play","Воспроизвести",delegate{SkipMusic(0);},UI.Dark,Finish,22);
            if(IslandLook.ColorIndex(prefs)==8) quickPlay.Tag=new CornerRadius(14);
            var next=UI.Symbol(quickKeys,95,2,43,"next","Следующий трек",delegate{SkipMusic(1);},UI.White,null,21);
            PlaceTransport(new[]{prev,quickPlay,next},true);
            ArrangeKeys();
        }
        void ArrangeKeys() {
            Canvas.SetLeft(quickKeys,placement.SongFirst?162:8);
            Canvas.SetLeft(quickInfo,placement.SongFirst?8:quickKeys.Width+12);
            Canvas.SetLeft(quickFace,QuickWidth-61);
        }
        bool QuickIntent() {
            if(!quickMoved && !checking) TrackQuickMotion(Mouse.GetPosition(stage));
            return quickMoved || quickFace.IsMouseOver;
        }
        void TrackQuickMotion(Point at) {
            // A disc expanding under a stationary mouse must never turn the
            // original click into a skip, play/pause, or an accidental dwell.
            if(quick && (at-enteredAt).LengthSquared>=9) quickMoved=true;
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
            if(showingPlay!=playing) {
                showingPlay=playing;
                quickPlay.Content=UI.Icon(playing?"pause":"play",22,UI.Dark);
                UI.Name(quickPlay,playing?"Пауза":"Продолжить");
            }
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
            if(gesture!=null || quick || !CanPeek) return;
            if(trackBanner) ClearBanner();
            hoverDeadline=0;quick=true;quickMoved=false;
            if(!checking) enteredAt=Mouse.GetPosition(stage);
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
            if(gesture!=null) return;
            if(quick && !CanPeek) {QuickExit(true);return;}
            if(quick) FillQuick(recordPlaying,recordArt,recordName,recordBy);
            else if(surface.IsMouseOver && CanPeek) QuickEnter();
        }
        bool ShowRecord() {
            bool show=(recordPlaying || recordPaused && prefs.KeepPaused) && prefs.MusicLook<3 && !(prefs.Appearance==2 && (countdown.Running || stopwatch.Running));
            if(show) {
                FillRecord(prefs.MusicLook,recordArt,recordName,recordBy);
                if(prefs.MusicLook==0 && !expanded && !quick && !hasBanner) DrawProgress(media.Duration>0?media.Position/media.Duration:0);
                return true;
            }
            if(recordVisible) {
                recordVisible=false;previousMusicLook=-1;
                compact.Height=0;UI.Show(recordBadge,false);
                UI.Name(compact,"Открыть чат с Айлби");
            }
            return false;
        }
        void FillRecord(int style,ImageSource cover,string title,string artist) {
            var art=cover??night;
            if(roundCover!=null && roundCover.Source!=art) roundCover.Source=art;
            if(wideCover.Source!=art) wideCover.Source=art;
            UI.Show(recordDot,recordPaused && style<2);
            if(recordPaused) {
                Canvas.SetLeft(recordDot,style==1?60:26);
                Canvas.SetTop(recordDot,style==1?16:26);
            }
            UI.Show(coverWave,style!=0 && !recordPaused);
            if(briefTitle.Text!=title) briefTitle.Text=title;
            if(recordPaused) artist="На паузе";
            if(briefArtist.Text!=artist) briefArtist.Text=artist;
            if(recordVisible && previousMusicLook==style) return;
            previousMusicLook=style;recordVisible=true;
            UI.Show(smallMeter,false);UI.Show(smallPlanet,style!=0);UI.Show(weatherLabel,false);
            UI.Show(compactText,false);UI.Show(recordBadge,true);
            UI.Show(wideCover,style!=0);UI.Show(discFace,style==0);
            UI.Show(recordArc,style==0);
            UI.Show(briefTitle,style==2);UI.Show(briefArtist,style==2);
            Canvas.SetLeft(coverWave,style==1?57:214);
            compact.Width=style==0?52:style==1?148:304;compact.Height=52;
            if(style!=0) {
                smallPlanet.RenderTransform=Transform.Identity;
                Canvas.SetLeft(smallPlanet,compact.Width-63);Canvas.SetTop(smallPlanet,4);
            }
            UI.Name(compact,prefs.QuickMusic?"Наведи для управления музыкой. Нажми на Айлби для чата.":"Открыть чат с Айлби");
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
        // Revealing the strip can move the cover under a stationary mouse.
        // Only deliberate movement onto it should open the full window.
        void MaybeDwell() {
            if(!quick || checking || dwellTimer.IsEnabled || prefs.PlayerDwell==3) return;
            if(QuickIntent()) BeginMusicDwell();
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
