using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Orbit {
    internal sealed partial class Island : Window {
        readonly bool checking, quiet;
        readonly Preferences prefs;
        readonly MediaBridge media=new MediaBridge();
        readonly DeviceBridge devices=new DeviceBridge();
        readonly NoticeBridge notices=new NoticeBridge();
        readonly Counter countdown,stopwatch=new Counter(0);
        readonly Canvas root=new Canvas(),surface=new Canvas(),stage=new Canvas();
        readonly Border outline=new Border {IsHitTestVisible=false,BorderBrush=Artwork.Ink("#393C45"),BorderThickness=new Thickness(1)};
        readonly RectangleGeometry clip=new RectangleGeometry();
        readonly Spring width=new Spring(156),height=new Spring(42),openness=new Spring(0);
        readonly DispatcherTimer pulse=new DispatcherTimer(DispatcherPriority.Background);
        readonly DispatcherTimer meterTick=new DispatcherTimer(DispatcherPriority.Background);
        static double Now {get{return Stopwatch.GetTimestamp()/(double)Stopwatch.Frequency;}}
        bool pinned,dialog,expanded,autoStart,hoverOpened,animating,hidden,fullScreen,started;
        double lastFrame,nextWindowCheck,hoverDeadline,leaveDeadline,peekDeadline;
        bool Motion {get{return !Lite && prefs.Animate && SystemParameters.ClientAreaAnimation;}}
        public Island(bool check,bool trayStart) {
            checking=check;quiet=trayStart;
            prefs=check?new Preferences():Preferences.Load();
            forcedLite=Release.LightEdition || !check && Array.IndexOf(Environment.GetCommandLineArgs(),"--lite")>=0;
            smallDevice=!check && Hardware.SmallMachine();
            night=Artwork.Night(Lite?1:3);
            if (!check && !System.IO.File.Exists(Preferences.PathName)) {
                prefs.Monitor=Array.FindIndex(System.Windows.Forms.Screen.AllScreens,s=>s.Primary);
                // Leave the central slot free when an existing island is already running.
                try {
                    var existing=Process.GetProcessesByName("Island for Windows");
                    if (existing.Length>0) prefs.Anchor=.82;
                    foreach (var proc in existing) proc.Dispose();
                } catch (System.ComponentModel.Win32Exception) { }
                  catch (InvalidOperationException) { }
            }
            countdown=new Counter(prefs.Minutes*60);
            autoStart=!check && Preferences.AutoStart;
            Title=Lite?"Orbit Lite":"Orbit";
            WindowStyle=WindowStyle.None;
            ResizeMode=ResizeMode.NoResize;
            WindowStartupLocation=WindowStartupLocation.Manual;
#if TEST_WINDOW
            // Expose an independently selectable window for accessibility tests.
            ShowInTaskbar=true;
            prefs.FullScreen=false;
#else
            ShowInTaskbar=false;
#endif
            ShowActivated=false;
            AllowsTransparency=true;
            Topmost=true;
            Background=Brushes.Transparent;
            FontFamily=new FontFamily("Segoe UI");
            TextOptions.SetTextFormattingMode(this,TextFormattingMode.Ideal);
            TextOptions.SetTextRenderingMode(this,TextRenderingMode.Grayscale);
            Content=root;
            root.Children.Add(stage);
            stage.Width=Wide;stage.Height=OptionsTall;
            stage.Children.Add(surface);
            surface.Background=Artwork.Ink("#090A0E");
            surface.Clip=clip;
            stage.Children.Add(outline);
            if (!check) Place();
            MakeContent();
            surface.AllowDrop=true;
            surface.DragEnter+=FileDrag;surface.DragOver+=FileDrag;surface.Drop+=FileDrop;
            surface.DragLeave+=delegate {if (dragOpened) leaveDeadline=Now+.6;};
            surface.MouseEnter+=delegate {
                leaveDeadline=0;
                if (!expanded && prefs.Hover) hoverDeadline=Now+.28;
                if (expanded && peekDeadline!=0) {peekDeadline=0;hoverOpened=true;}
            };
            surface.MouseLeave+=delegate {
                hoverDeadline=0;
                if (hoverOpened) leaveDeadline=Now+.42;
            };
            surface.PreviewMouseDown+=delegate(object sender,MouseButtonEventArgs e) {
                if (e.ChangedButton==MouseButton.Middle) {media.Toggle();e.Handled=true;}
                if (e.ChangedButton==MouseButton.Left && expanded) {
                    hoverOpened=dragOpened=false;leaveDeadline=peekDeadline=0;
                }
            };
            surface.MouseRightButtonUp+=delegate(object s,MouseButtonEventArgs e) {
                if (expanded && page==Page.Options) Switch(lastPage);
                else OpenPanel(Page.Options);
                e.Handled=true;
            };
            surface.MouseWheel+=delegate(object s,MouseWheelEventArgs e) {
                if (e.Handled || (expanded && (page==Page.Options || page==Page.Agent))) return;
                devices.SetVolume(devices.Volume+Math.Sign(e.Delta)*2);e.Handled=true;
            };
            PreviewKeyDown+=delegate(object sender,KeyEventArgs e) {
                if (e.Key==Key.Escape) {ClosePanel();e.Handled=true;}
            };
            Deactivated+=delegate {
                if (expanded && !pinned && !dialog && !draggingOut && !menuOpen && flight==null) ClosePanel();
            };
            IsVisibleChanged+=delegate{if(!IsVisible && flight!=null) EditCommand();AnimateAgent();};
            pulse.Interval=TimeSpan.FromMilliseconds(200);
            pulse.Tick+=delegate {Tick();};
            meterTick.Interval=TimeSpan.FromMilliseconds(48);
            meterTick.Tick+=delegate {
                double level=devices.ReadPeak();
                smallMeter.Update(level,Now,Motion);
                if (expanded && page==Page.Music) playerMeter.Update(level,Now,Motion);
            };
            if (!check) {
                SourceInitialized+=delegate{InitNative();};
                Loaded+=delegate {Start();};
                Closed+=delegate {Stop();};
            }
        }
        void MakeContent() {
            surface.Children.Clear();
            MakeDashboard();
            MakeCompact();
            MakeBanner();
            RefreshClock();
            LayoutSurface();
        }
        void Start() {
            if (started) return;
            started=true;
            MakeTray();
            devices.Changed+=DeviceChanged;
            media.Changed+=MediaChanged;
            notices.Received+=NoticeReceived;
            notices.Changed+=delegate {
                UpdateNoticeSwitch();
                if (notices.Status.EndsWith("…")) return;
                if (prefs.Notices!=notices.Enabled) {prefs.Notices=notices.Enabled;Save();}
                if (!notices.Enabled) ClearNotice();
            };
            devices.Start();RefreshDevice();
            media.Start();
            if (prefs.Notices) notices.Enable(false);
            if (!quiet) {
                OpenPanel(Page.Time);
                peekDeadline=Now+6;
            }
            pulse.Start();
            Tick();
        }
        void Stop() {
            StopFlight();
            speech.Dispose();
            if (downloading!=null) downloading.Cancel();
            if (ai!=null) ai.Cancel();
            if (writing!=null) writing.Cancel();
            if (modelDownload!=null) modelDownload.Cancel();
            if (updateCheck!=null) updateCheck.Cancel();
            if (updateFetch!=null) updateFetch.Cancel();
            if (artFetch!=null) artFetch.Cancel();
            if (center!=null) center.Close();
            if (brain!=null) brain.Dispose();
            pulse.Stop(); meterTick.Stop();
            CompositionTarget.Rendering-=RenderFrame;
            devices.Dispose();media.Dispose();notices.Dispose();
            DisposeNative();
        }
        void OpenPanel(Page which) {
            expanded=true;
            hoverDeadline=leaveDeadline=peekDeadline=0;
            hoverOpened=dragOpened=false;
            if (which==Page.Time && (countdown.Active || stopwatch.Active)) {
                watch=!alarm && (!countdown.Active || countdown.Finished) && stopwatch.Active;
                TimeMode();
            }
            ClearBanner();alarm=false;
            Switch(which);
            RefreshClock();RefreshTime();UpdateSeek();
        }
        void ClosePanel() {
            HideToast();
            expanded=false;
            hoverDeadline=leaveDeadline=peekDeadline=0;
            hoverOpened=dragOpened=false;
            if (page==Page.Options || page==Page.Agent) Switch(lastPage);
            RefreshClock();
            Retarget();
        }
        Page Suggested {
            get {
                if (alarm || countdown.Active && !countdown.Finished || stopwatch.Active) return Page.Time;
                if (media.Available) return Page.Music;
                return lastPage;
            }
        }
        void Retarget() {
            width.Target=expanded?Wide:alarm||hasBanner?banner.Width:compact.Width;
            height.Target=expanded?(page==Page.Options?OptionsTall:page==Page.Agent?(Observing?136:AssistantTall):Tall):alarm||hasBanner?banner.Height:42;
            openness.Target=expanded?1:0;
            if (checking || !Motion) {Settle();return;}
            if (!animating) {
                lastFrame=Now;animating=true;
                CompositionTarget.Rendering+=RenderFrame;
            }
        }
        void Settle() {
            width.Step(1,false);height.Step(1,false);openness.Step(1,false);
            LayoutSurface();
        }
        void RenderFrame(object sender,EventArgs e) {
            double t=Now,dt=Math.Min(.33,t-lastFrame);lastFrame=t;
            bool moving=width.Step(dt,true) | height.Step(dt,true) | openness.Step(dt,true);
            LayoutSurface();
            if (!moving) {
                animating=false;
                CompositionTarget.Rendering-=RenderFrame;
            }
        }
        void LayoutSurface() {
            double w=width.Value,h=height.Value,t=openness.Value;
            double radius=Math.Min(22+10*t,h/2);
            double x=(Wide-w)/2,y=prefs.Bottom?OptionsTall-h:0;
            Canvas.SetLeft(surface,x);Canvas.SetTop(surface,y);
            Canvas.SetLeft(outline,x);Canvas.SetTop(outline,y);
            outline.Width=surface.Width=w;outline.Height=surface.Height=h;
            outline.CornerRadius=new CornerRadius(radius);
            clip.Rect=new Rect(0,0,w,h);clip.RadiusX=clip.RadiusY=radius;
            Canvas.SetLeft(dashboard,-x);
            Canvas.SetTop(dashboard,0);
            dashboard.Opacity=Math.Max(0,(t-.32)/.68);
            UI.Show(dashboard,t>.32);
            dashboard.IsHitTestVisible=expanded;
            UI.Show(compact,t<.62 && !hasBanner && !alarm);
            UI.Show(banner,t<.62 && (hasBanner||alarm));
            compact.Opacity=banner.Opacity=Math.Max(0,1-t/.62);
            Canvas.SetLeft(compact,(w-compact.Width)/2); Canvas.SetTop(compact,(h-42)/2);
            Canvas.SetLeft(banner,(w-banner.Width)/2); Canvas.SetTop(banner,(h-banner.Height)/2);
        }

        void Tick() {
            double now=Now;
            if(toast!=null && now>=toastUntil) HideToast();
            if (now>nextWindowCheck) {
                nextWindowCheck=now+.65;
                CheckFullscreen();
                ScheduleUpdate();
            }
            if (countdown.FinishIfDue(now)) {
                watch=false;TimeMode();
                if (expanded) { if(page!=Page.Agent) Switch(Page.Time); }
                else {
                    alarm=true;
                    Banner("timer","Время вышло","Нажми, чтобы закрыть",0);
                }
                if (!fullScreen) Balloon("Время вышло","Таймер Orbit завершён.");
            }
            if (hasBanner && now>bannerUntil && !alarm) ClearBanner();
            if (hoverDeadline>0 && now>hoverDeadline && !expanded && !movingWindow && !alarm && surface.IsMouseOver) {
                OpenPanel(Suggested);hoverOpened=true;
            }
            if ((leaveDeadline>0 && now>leaveDeadline || peekDeadline>0 && now>peekDeadline) && !pinned && !dialog && !draggingOut)
                ClosePanel();
            RefreshClock();
            if (expanded && page==Page.Time) RefreshTime();
            if (expanded && page==Page.Music) UpdateSeek();
            if (expanded && page==Page.Stats && now-lastCpuTime>=(Lite?2:1)) RefreshStats();
            bool rapid=expanded && watch && stopwatch.Running && page==Page.Time;
            int interval=rapid?(Lite?100:40):Lite && !expanded && !countdown.Running && !hasBanner && !prefs.Hover?850:Lite?250:200;
            if(pulse.Interval.TotalMilliseconds!=interval) pulse.Interval=TimeSpan.FromMilliseconds(interval);
            bool meters=Motion && media.Playing && IsVisible && (expanded?page==Page.Music:!hasBanner&&!alarm);
            if (meterTick.IsEnabled!=meters) {
                meterTick.IsEnabled=meters;
                if (!meters) {smallMeter.Update(0,0,false);playerMeter.Update(0,0,false);}
            }
        }
    }
}
