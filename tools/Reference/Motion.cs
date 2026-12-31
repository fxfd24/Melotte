// Optional off-screen, silent demonstration. The overlay pointer is drawn into
// the movie. Only synthetic controls on this hidden, checking Island are used.
using System;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Orbit {
    partial class Island {
        const int FilmRate=30, FilmW=474, FilmH=684;
        const double Inset=40;
        void HitDemoButton(Button button) {
            Assert(checking && !IsVisible && button.IsEnabled,"Only the test island can be clicked");
            CheckControlHit(button);
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Settle();ArrangeTestSurface();
        }
        Point DemoTarget(Button button,double fraction) {
            return button.TranslatePoint(
                new Point(button.ActualWidth*fraction,button.ActualHeight*.55),surface);
        }
        static Point Glide(Point a,Point b,double time,double start,double duration,double bend) {
            double t=Ease((time-start)/duration);
            return new Point(a.X+(b.X-a.X)*t+bend*4*t*(1-t),a.Y+(b.Y-a.Y)*t);
        }
        static double PulseAt(double seconds) {
            return seconds<0 || seconds>.34?0:Ease(seconds/.34);
        }
        // Replay WPF controls and the real carbon scene on a time line. 60
        // samples/s in this silent illustration are independent of SceneLab's
        // live WPF cadence. Actions never reach media devices or the desktop.
        public void IslandFilm(string encoder) {
            Assert(checking && !IsVisible,"Only synthetic data on an off-screen test island");
            const int fps=60;
            prefs.Appearance=1;prefs.MusicLook=3;prefs.Wall=0;prefs.Scale=1;
            prefs.Brain="";temperature="+18°";sky="Ясно";lastPage=Page.Music;
            Place();Rebuild();ClosePanel();Retarget();ArrangeTestSurface();
            var back=Paint(FilmW,FilmH,2,delegate(DrawingContext d) {
                d.DrawRectangle(Artwork.Ink("#0B1020"),null,new Rect(0,0,FilmW,FilmH));
                Backdrop(d,FilmW,FilmH,0);
            });
            var clipBrush=new VisualBrush(stage) {AutoLayoutContent=false,ViewboxUnits=BrushMappingMode.Absolute,Stretch=Stretch.Fill};
            var pixels=new byte[FilmW*2*FilmH*2*4];
            var layer=new DrawingVisual();
            var frame=new RenderTargetBitmap(FilmW*2,FilmH*2,192,192,PixelFormats.Pbgra32);
            var launch=new ProcessStartInfo {
                FileName=encoder,WorkingDirectory=AppDomain.CurrentDomain.BaseDirectory,
                Arguments="-v error -y -f rawvideo -pix_fmt bgra -s 948x1368 -r 60 -i pipe:0 "+
                    "-an -vcodec libx264 -crf 16 -preset veryfast -threads 3 -pix_fmt yuv420p -movflags +faststart Atleyra-island.mp4",
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true
            };
            var planet=new Point(288,341);
            var widgets=new Point(241,573);
            var speaker=new Point(309,69);
            var gear=new Point(345,69);
            double y=0;
            using(var movie=Process.Start(launch)) {
                try {
                    var stream=movie.StandardInput.BaseStream;
                    for(int i=0;i<fps*16;i++) {
                        double t=i/(double)fps;
                        if(i==fps*6) {
                            double oldW=width.Value,oldH=height.Value;
                            OpenPanel(Page.Agent);NewChat();ArrangeTestSurface();
                            widgets=DemoTarget(continueIsland,.58)+new Vector(Inset,Inset);
                            width.Value=oldW;height.Value=oldH;openness.Value=0;
                        }
                        if(i==fps*9) {
                            HitDemoButton(continueIsland);
                            Assert(page==Page.Music,"Widgets without a model");
                            GalleryState(Page.Music);ArrangeTestSurface();
                            speaker=DemoTarget(soundButton,.5)+new Vector(Inset,Inset);
                        }
                        if(i==fps*10 || i==fps*12) HitDemoButton(soundButton);
                        if(i==fps*13) {
                            HitDemoButton(VisibleButtons(panelHead).Single(b=>System.Windows.Automation.AutomationProperties.GetName(b)=="Настройки"));
                            Assert(InSettings && center.Current==Section.Home,"Settings stay in the island");
                        }
                        if(i>=fps*6 && i<fps*9) {
                            width.Step(1d/fps,true);height.Step(1d/fps,true);openness.Step(1d/fps,true);
                            LayoutSurface();
                            welcomeSky.Run(t-6,false);
                        }
                        if(page==Page.Music && expanded) {
                            playerMeter.Update(.52+.26*Math.Sin(4*t),t,true);
                            double level=.62-.35*Ease((t-10.65)/.67);
                            volume.Value=level;volumeNumber.Text=Math.Round(level*100)+"%";
                        }
                        double w=width.Value,h=height.Value;
                        double zoom=t<6?1+1.16*(1-Ease((t-4.25)/1.18)):1;
                        double x=(FilmW-w*zoom)/2;
                        y=Inset+(FilmH-2*Inset-h*zoom)*.5*(1-Ease((t-5.16)/.84));
                        double alpha=Ease((t-4.8)/.58)*(1-Ease((t-13.4)/.55));
                        planet=new Point(FilmW*.5+48,Inset+24);
                        Point startLevel=new Point(197,69),endLevel=new Point(156,69);
                        Point pointer=t<6?Glide(new Point(445,290),planet,t,5.08,.87,-22):
                            t<9?Glide(planet,widgets,t,7.82,.95,81):
                            t<10?Glide(widgets,speaker,t,9,.84,-58):
                            t<10.65?Glide(speaker,startLevel,t,10.02,.58,7):
                            t<11.32?Glide(startLevel,endLevel,t,10.65,.67,0):
                            t<12?Glide(endLevel,speaker,t,11.37,.56,-2):
                            t<13?Glide(speaker,gear,t,12.4,.43,0):Glide(gear,new Point(429,176),t,13.2,.74,-17);
                        smallPlanet.AdvancePose(1d/fps,Orbi.Target(Math.Sin(1.3*t)*85,Math.Cos(t)*55,65));
                        headerPlanet.AdvancePose(1d/fps,Orbi.Target(pointer.X-62,pointer.Y-72,80));
                        panelPlanet.AdvancePose(1d/fps,Orbi.Target(pointer.X-390,pointer.Y-69,80));
                        if(!InSettings) scenery.Frame(t);
                        root.UpdateLayout();
                        clipBrush.Viewbox=new Rect(Canvas.GetLeft(surface),Canvas.GetTop(surface),w,h);
                        using(var dc=layer.RenderOpen()) {
                            dc.DrawImage(back,new Rect(0,0,FilmW,FilmH));
                            double r=Math.Min(h/2,31)*zoom;
                            var rect=new Rect(x,y,w*zoom,h*zoom);
                            for(int j=1;j<=9;j++) dc.DrawRoundedRectangle(Artwork.Ink("#0B01020A"),null,
                                new Rect(rect.X-j,rect.Y+7-j,rect.Width+j*2,rect.Height+j*2),r+j,r+j);
                            dc.DrawRectangle(clipBrush,null,rect);
                            dc.DrawRoundedRectangle(null,new Pen(Artwork.Ink("#63848EA8"),1.08),rect,r,r);
                            if(alpha>0) {
                                dc.PushOpacity(alpha);
                                Pointer(dc,pointer.X,pointer.Y,PulseAt(t-6)+PulseAt(t-9)+PulseAt(t-10)+PulseAt(t-10.65)+PulseAt(t-12)+PulseAt(t-13));
                                dc.Pop();
                            }
                        }
                        frame.Render(layer);frame.CopyPixels(pixels,FilmW*8,0);stream.Write(pixels,0,pixels.Length);
                    }
                } finally {movie.StandardInput.Close();movie.WaitForExit();}
                Assert(movie.ExitCode==0 && !IsVisible && flight==null && modelDownload==null,"Safe offline island demo");
            }
            Console.WriteLine("Island: 960 WPF samples in 16 seconds");
        }
        public void ReferenceFilm(string encoder) {
            Assert(checking && !IsVisible,"Normal Windows demo with no real window");
            hotKey=voiceKey=true;ShowVoiceKey();
            testModelFiles=delegate(Model m) {return m.key=="Qwen3.5-4B";};
            prefs.Brain="Qwen3.5-4B";prefs.Appearance=0;Rebuild();
            OpenPanel(Page.Agent);EditCommand();NewChat();SetChatDimensions(394,604);ZoomChat(100);
            hintDeck=new HintDeck(new Random(137));
            for(int j=0;j<HintDeck.Rows;j++) PaintHint(j);
            LayoutWelcome(chatArea.Width,chatArea.Height);Settle();ArrangeTestSurface();
            var opening=hintDeck.Visible.ToArray();
            var stay=DemoTarget(tips[1],.81);
            var refresh=DemoTarget(otherHints,.51);
            var add=DemoTarget(createChat,.5);
            var pick=refresh;
            int selected=-1;
            var backdrop=Paint(FilmW,FilmH,2,delegate(DrawingContext dc) {
                dc.DrawRectangle(Artwork.Ink("#0B1020"),null,new Rect(0,0,FilmW,FilmH));
                Backdrop(dc,FilmW,FilmH,0);
            });
            // Keep one bitmap and one brush through all 510 frames. Creating
            // a new WPF render target per frame holds native buffers until the
            // next dispatcher cleanup, which is not guaranteed off screen.
            var buffer=new byte[FilmW*2*FilmH*2*4];
            var layer=new DrawingVisual();
            var view=new VisualBrush(surface) {
                AutoLayoutContent=false,ViewboxUnits=BrushMappingMode.Absolute,
                Viewbox=new Rect(0,0,394,604),Stretch=Stretch.Fill
            };
            var frame=new RenderTargetBitmap(FilmW*2,FilmH*2,192,192,PixelFormats.Pbgra32);
            var file=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Atleyra-hints.mp4");
            var launch=new ProcessStartInfo {
                FileName=encoder, WorkingDirectory=AppDomain.CurrentDomain.BaseDirectory,
                Arguments="-v error -y -f rawvideo -pix_fmt bgra -s 948x1368 -r 30 -i pipe:0 "+
                    "-an -vcodec libx264 -crf 15 -preset fast -threads 3 -pix_fmt yuv420p -movflags +faststart Atleyra-hints.mp4",
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true
            };
            using(var movie=Process.Start(launch)) {
                try {
                    var stream=movie.StandardInput.BaseStream;
                    // The clip starts during the first reading interval. Step
                    // the real hint handlers and sample their linear fades
                    // explicitly, since an off-screen WPF tree has no clock.
                    for(int i=0;i<17*FilmRate;i++) {
                        double t=(double)i/FilmRate;
                        if(i==45) {
                            TickHints(nextHint+.01,true);
                            Assert(fadingHint==tips[0],"Fade the first hint");
                            tips[0].BeginAnimation(OpacityProperty,null);
                        }
                        if(i>=45 && i<50) tips[0].Opacity=1-(t-1.5)/.16;
                        if(i==50) {
                            FinishHintFade(true);tips[0].BeginAnimation(OpacityProperty,null);
                            Assert(hintDeck.Visible.Except(opening).Count()==1,"A single new command");
                            opening=hintDeck.Visible.ToArray();
                        }
                        if(i>=50 && i<58) tips[0].Opacity=Math.Min(1,(t-1.66)/.21);
                        if(i==117) HoldHints();
                        if(i==186) {
                            HitDemoButton(otherHints);
                            Assert(!opening.Intersect(hintDeck.Visible).Any(),"Three different commands");
                            opening=hintDeck.Visible.ToArray();
                            selected=Array.FindIndex(opening,x=>x.Topic=="scale");
                            if(selected<0) selected=1;
                            pick=DemoTarget(tips[selected],.83);
                            Console.WriteLine("Shown guide: "+opening[selected].Label);
                        }
                        if(i==282) {
                            HitDemoButton(tips[selected]);
                            Assert(ChatBook.Current.Messages.Count==2 && !actionMode && choices.Count>0 &&
                                flight==null && ChatBook.Current.Messages.First().Text==opening[selected].Label,
                                "Chosen guide in the chat");
                        }
                        if(i==432) {
                            HitDemoButton(createChat);
                            Assert(ChatBook.Current.Messages.Count==0 && !opening.Intersect(hintDeck.Visible).Any(),
                                "New chat, new set");
                        }
                        Point pointer;
                        if(t<5) pointer=Glide(new Point(FilmW,429),stay,t,3, .92,-14);
                        else if(t<7.4) pointer=Glide(stay,refresh,t,5,.88,15);
                        else if(t<10.1) pointer=Glide(refresh,pick,t,7.4,.95,-20);
                        else if(t<13.2) pointer=Glide(pick,new Point(384,382),t,10.1,.64,9);
                        else if(t<15.15) pointer=Glide(new Point(384,382),add,t,13.2,1.02,36);
                        else pointer=Glide(add,new Point(445,166),t,15.15,.85,-9);
                        headerPlanet.Frame(t);
                        headerPlanet.AdvancePose(1d/FilmRate,Orbi.Target(pointer.X-22,pointer.Y-32,70));
                        root.UpdateLayout();
                        using(var dc=layer.RenderOpen()) {
                            dc.DrawImage(backdrop,new Rect(0,0,FilmW,FilmH));
                            for(int j=1;j<=9;j++)
                                dc.DrawRoundedRectangle(Artwork.Ink("#0901020A"),null,
                                    new Rect(Inset-j*1.25,Inset+7-j,394+2.5*j,604+j*2),28+j,28+j);
                            dc.DrawRectangle(view,null,new Rect(Inset,Inset,394,604));
                            double pulse=PulseAt(t-6.2)+PulseAt(t-9.4)+PulseAt(t-14.4);
                            Pointer(dc,pointer.X+Inset,pointer.Y+Inset,pulse);
                        }
                        frame.Render(layer);
                        frame.CopyPixels(buffer,FilmW*2*4,0);
                        stream.Write(buffer,0,buffer.Length);
                    }
                } finally {
                    movie.StandardInput.Close();
                    movie.WaitForExit();
                }
                Assert(movie.ExitCode==0 && File.Exists(file),"FFmpeg output");
            }
            Assert(!IsVisible && flight==null && ai==null && downloading==null && !speech.Busy &&
                ChatFaces(surface,true)==1,"No live side effects from the demo");
            Console.WriteLine("Hints: 510 frames, 17 seconds");
        }
    }
}
