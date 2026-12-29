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
        public void ReferenceFilm(string encoder) {
            Assert(checking && !Lite && !IsVisible,"Normal Windows demo with no real window");
            hotKey=voiceKey=true;ShowVoiceKey();
            prefs.Brain="mini";prefs.Appearance=0;Rebuild();
            OpenPanel(Page.Agent);EditCommand();NewChat();SetChatDimensions(394,604);ZoomChat(100);
            hintDeck=new HintDeck(false,new Random(137));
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
