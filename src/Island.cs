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
        readonly bool checking,quiet,nativeLayout;
        readonly Preferences prefs;
        readonly MediaBridge media=new MediaBridge();
        readonly DeviceBridge devices=new DeviceBridge();
        readonly NoticeBridge notices=new NoticeBridge();
        readonly Counter countdown,stopwatch=new Counter(0);
        static Brush islandBackground {get{return UI.Tone("#090A0E","#F4F7FE");}}
        ThemeRecipe artwork;
        readonly Canvas root=new Canvas(),surface=new Canvas(),stage=new Canvas();
        readonly Border outline=new Border {IsHitTestVisible=false,BorderBrush=Artwork.Ink("#393C45"),BorderThickness=new Thickness(1)};
        readonly RectangleGeometry clip=new RectangleGeometry();
        readonly Spring width=new Spring(156),height=new Spring(42),openness=new Spring(0);
        readonly DispatcherTimer pulse=new DispatcherTimer(DispatcherPriority.Background);
        readonly DispatcherTimer meterTick=new DispatcherTimer(DispatcherPriority.Background);
        static double Now {get{return Stopwatch.GetTimestamp()/(double)Stopwatch.Frequency;}}
        bool pinned,dialog,expanded,hoverOpened,animating,hidden,fullScreen,started;
        double lastFrame,nextWindowCheck,hoverDeadline,leaveDeadline,peekDeadline;
        string VersionLabel {get{return "Atleyra    "+ReleaseInfo.Version;}}
        bool Motion {get{return prefs.Animate && SystemParameters.ClientAreaAnimation;}}
        public Island(bool check,bool trayStart) {
            checking=check;quiet=trayStart;nativeLayout=!check;
            prefs=check?new Preferences():Preferences.Load();
#if VISION_PREVIEW && ATLEYRA_PREVIEW
            // Dedicated local test build. Never open the stable chat or preferences.
            if(!check) {
                modelStore=ModelStore.PreviewWeights(Hardware.Detect());
                if(modelStore!=null && !System.IO.File.Exists(Preferences.PathName)) prefs.Brain=VisionModel.Key;
            }
#endif
            night=Artwork.Night(3);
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
            Title="Atleyra";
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
            stage.Width=Wide;stage.Height=AssistantTall;
            stage.Children.Add(surface);
            InitSky();
            surface.Background=Artwork.Ink("#090A0E");
            surface.Clip=clip;
            stage.Children.Add(outline);
            Place();
            MakeContent();
            surface.AllowDrop=true;
            surface.DragEnter+=FileDrag;surface.DragOver+=FileDrag;surface.Drop+=FileDrop;
            PreviewMouseWheel+=delegate(object sender,MouseWheelEventArgs e) {
                if(!IsChat || (Keyboard.Modifiers&ModifierKeys.Control)==0 || e.Delta==0) return;
                e.Handled=true;ZoomChat(prefs.ChatZoom+10*Math.Sign(e.Delta));
            };
            surface.DragLeave+=delegate {if (dragOpened) leaveDeadline=Now+.6;};
            surface.MouseEnter+=delegate {
                leaveDeadline=0;
                QuickEnter();
                if (gesture==null && !expanded && !quick && prefs.Hover && !hasBanner) hoverDeadline=Now+.15;
                if (expanded && peekDeadline!=0) {peekDeadline=0;hoverOpened=true;}
            };
            surface.MouseLeave+=delegate {
                hoverDeadline=0;
                if(quick && gesture==null) {ResetMusicDwell();quickLeave=Now+.22;}
                if(quick) pulse.Interval=TimeSpan.FromMilliseconds(60);
                if (hoverOpened) leaveDeadline=Now+.42;
            };
            DragHandle(surface,true);
            surface.PreviewMouseDown+=delegate(object sender,MouseButtonEventArgs e) {
                if (e.ChangedButton==MouseButton.Middle) {media.Toggle();e.Handled=true;}
                if(e.ChangedButton==MouseButton.Left && quick && (!quickStrip.IsHitTestVisible || !QuickIntent())) {
                    e.Handled=BeginGesture(surface,false,false);return;
                }
                if (e.ChangedButton==MouseButton.Left && expanded) {
                    if(soundOpen && !panelHead.IsMouseOver) ShowSound(false);
                    hoverOpened=dragOpened=false;leaveDeadline=peekDeadline=0;
                }
            };
            surface.MouseRightButtonUp+=delegate(object s,MouseButtonEventArgs e) {
                if(InSettings) return; // Keep native editing menus in city and model fields.
                if(flight!=null) EditCommand();
                if(gesture!=null) FinishGesture(true);
                if(menuShown) CloseChatMenu(false);
                else OpenPanel(Page.Options);
                e.Handled=true;
            };
            surface.MouseWheel+=delegate(object s,MouseWheelEventArgs e) {
                if (e.Handled || (expanded && (page==Page.Options || page==Page.Agent))) return;
                devices.SetVolume(devices.Volume+Math.Sign(e.Delta)*2);e.Handled=true;
            };
            PreviewKeyDown+=delegate(object sender,KeyEventArgs e) {
                if(InSettings && gesture==null && center.HandleKey(e.Key,e.KeyboardDevice.Modifiers)) {e.Handled=true;return;}
                if(ReviewKey(e) || ChatShortcuts(e)) return;
                if(e.Key==Key.Escape) {
                    if(gesture!=null) FinishGesture(true);
                    else if(soundOpen) ShowSound(false,true);
                    else if(menuShown) CloseChatMenu(true);
                    else if(touring) EndTour();
                    else if(historyOpen) ShowHistory(false);
                    else if(flight!=null || page==Page.Agent && reviewPage.IsVisible) EditCommand();
                    else if(chatGeneration!=null && page==Page.Agent) StopReply();
                    else ClosePanel();
                    e.Handled=true;
                }
            };
            Deactivated+=delegate {
                FinishGesture(false);
                if(menuShown) CloseChatMenu(false);
                if (expanded && !pinned && !dialog && !draggingOut && !menuOpen && flight==null && !(InSettings && center.HoldPhone)) ClosePanel();
            };
            IsVisibleChanged+=delegate{if(!IsVisible) {FinishGesture(false);EndTour();}if(!IsVisible && flight!=null) EditCommand();AnimateAgent();};
            pulse.Interval=TimeSpan.FromMilliseconds(200);
            pulse.Tick+=delegate {Tick();};
            meterTick.Interval=TimeSpan.FromMilliseconds(48);
            meterTick.Tick+=delegate {
                double level=devices.ReadPeak();
                if(recordVisible) coverWave.Update(level,Now,Motion);
                else smallMeter.Update(level,Now,Motion);
                if (expanded && page==Page.Music) playerMeter.Update(level,Now,Motion);
            };
            if (!check) {
                SourceInitialized+=delegate{InitNative();};
                Loaded+=delegate {Start();};
                Closed+=delegate {Stop();};
            }
        }
        void MakeContent() {
            artwork=ThemeRecipe.Parse(prefs.SceneCode);
            UI.Day=artwork==null?IslandLook.Daylight(prefs.Wall):artwork.Light;
            if(menuShown) CloseChatMenu(false);
            if(touring) EndTour();
            surface.Children.Clear();
            surface.Children.Add(scenery);
            MakeDashboard();
            MakeCompact();
            MakeBanner();
            MakeQuick();
            ConnectFaces();
            RefreshClock();
            LayoutSurface();
        }
        void Start() {
            if (started) return;
            started=true;
            MakeTray();
            if(prefs.ReadFailed) Balloon("Не удалось прочитать настройки","Старый файл сохранён. Проверь доступ к preferences.xml и перезапусти Атлейру.");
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
            if(quiet) {
                if(!checking && Preferences.StartupRegistration==true) {
                    prefs.LastTrayUtc=DateTime.UtcNow.Ticks;
                    Save();
                }
            } else {
                BeginChatGreeting();
                OpenAssistant(false);
                if(AgentReady && !prefs.MetOrbi && CursorMotion) StartTour(true);
            }
            RefreshWeather();
            pulse.Start();
            Tick();
            if(quiet) ShowGreeting(false);
        }
        void Stop() {
            StopSky();
            if(sleepMusic!=null) EndSleep(null,true);
            FinishGesture(false);
            StopReply();dwellTimer.Stop();
            StopFlight();EndTour();StopShield();CancelChatCity();
            if(weatherFetch!=null) weatherFetch.Cancel();
            speech.Dispose();
            if (downloading!=null) downloading.Cancel();
            if (ai!=null) ai.Cancel();
            if (modelDownload!=null) modelDownload.Cancel();
            if (updateCheck!=null) updateCheck.Cancel();
            if (updateFetch!=null) updateFetch.Cancel();
            if (artFetch!=null) artFetch.Cancel();
            LeaveSettings();
            if (brain!=null) brain.Dispose();
            pulse.Stop(); meterTick.Stop();
            CompositionTarget.Rendering-=RenderFrame;
            devices.Dispose();media.Dispose();notices.Dispose();
            DisposeNative();
        }
        void OpenPanel(Page which) {
            if(which==Page.Options && center==null) {OpenCenter(Section.Home);return;}
            QuickExit(false);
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
            ShowSound(false);
            FinishGesture(false);
            if(menuShown) CloseChatMenu(false);
            expanded=false;
            hoverDeadline=leaveDeadline=peekDeadline=0;
            hoverOpened=dragOpened=false;
            if (page==Page.Options || page==Page.Agent) Switch(lastPage);
            RefreshClock();
            Retarget();
        }
        void Retarget() {
            if(checking || InSettings || IsChat && (!reserved || stage.Width!=Math.Max(Wide,map.ChatW) || stage.Height!=Math.Max(AssistantTall,map.ChatH)))
                Relocate(IsChat || InSettings || reserved,true);
            width.Target=expanded?PageWidth:alarm||hasBanner?banner.Width:quick?QuickWidth:compact.Width;
            height.Target=expanded?PageHeight:alarm||hasBanner?banner.Height:quick?QuickHeight:compact.Height;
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
            if(trim || reserved && !IsChat && !InSettings) Relocate(IsChat || InSettings);
        }
        void RenderFrame(object sender,EventArgs e) {
            double t=Now,dt=Math.Min(.33,t-lastFrame);lastFrame=t;
            bool moving=width.Step(dt,true) | height.Step(dt,true) | openness.Step(dt,true);
            LayoutSurface();
            if (!moving) {
                animating=false;
                CompositionTarget.Rendering-=RenderFrame;
                if(trim || reserved && !IsChat && !InSettings) Relocate(IsChat || InSettings);
            }
        }
        void LayoutSurface() {
            double w=width.Value,h=height.Value,t=openness.Value;
            double radius=Math.Min(quick||recordVisible&&prefs.MusicLook==0?32:22+10*t,h/2);
            double x=(stage.Width-w)*map.X,y=(stage.Height-h)*map.Y;
            Canvas.SetLeft(surface,x);Canvas.SetTop(surface,y);
            Canvas.SetLeft(outline,x);Canvas.SetTop(outline,y);
            bool greeting=hasBanner && bannerIcon.Child is Orbi;
            if(foldingGreeting && (expanded || quick || recordVisible || w<=compact.Width+.05)) foldingGreeting=false;
            bool lone=prefs.Appearance==0 && !quick && !recordVisible && !hasBanner && !alarm && !foldingGreeting && t<.015;
            double paper=(greeting || foldingGreeting) && prefs.Appearance==0 && !recordVisible
                ?WindowMap.Clamp((w-68)/54,0,1):1;
            UI.Show(outline,!lone);outline.Opacity=paper;
            surface.Background=lone?UI.Clear:paper==1?islandBackground:GreetingPaper(paper);
            UI.Show(scenery,!lone);
            double backgroundLevel=expanded && page==Page.Options?0:expanded && page==Page.Agent?.48:paper;
            if(scenery.Opacity!=backgroundLevel) scenery.Opacity=backgroundLevel;
            if(!lone) scenery.Size(w,h,prefs.Wall,artwork);
            outline.Width=surface.Width=w;outline.Height=surface.Height=h;
            outline.CornerRadius=new CornerRadius(radius);
            clip.Rect=new Rect(0,0,w,h);clip.RadiusX=clip.RadiusY=radius;
            Canvas.SetLeft(dashboard,(w-PageWidth)*map.X);
            Canvas.SetTop(dashboard,0);
            // The compact avatar and the header share one hand-off point, even
            // when the user reverses the spring by clicking again mid-animation.
            const double handoff=.38;
            dashboard.Opacity=WindowMap.Clamp((t-handoff)/(1-handoff),0,1);
            UI.Show(dashboard,t>handoff);
            dashboard.IsHitTestVisible=expanded;
            UI.Show(compact,t<=handoff && !hasBanner && !alarm && !quick);
            UI.Show(quickStrip,t<=handoff && quick && !hasBanner && !alarm && !expanded);
            Canvas.SetLeft(quickStrip,(w-QuickWidth)/2);
            Canvas.SetTop(quickStrip,(h-QuickHeight)/2);
            quickStrip.IsHitTestVisible=quick && Math.Abs(w-QuickWidth)<25;
            UI.Show(banner,t<.62 && (hasBanner||alarm));
            compact.Opacity=WindowMap.Clamp(1-t/handoff,0,1);
            banner.Opacity=WindowMap.Clamp(1-t/.62,0,1);
            double compactX=(w-compact.Width)/2;
            if(foldingGreeting) compactX=Math.Max(compactX,w-compact.Width-18);
            Canvas.SetLeft(compact,compactX); Canvas.SetTop(compact,(h-compact.Height)/2);
            Canvas.SetLeft(banner,greeting?0:(w-banner.Width)/2); Canvas.SetTop(banner,(h-banner.Height)/2);
            if(greeting) LayoutGreeting(w,h);
        }
        void Tick() {
            CheckScreen();
            double now=Now;
            if(IsChat || fadingHint!=null) TickHints(now,IsVisible && Motion);
            if(quickIntroUntil>0) ExpireQuickIntro(now);
            if(quick && quickLeave!=0 && now>quickLeave && !surface.IsMouseOver && !movingWindow) QuickExit(true);
            if(hintUntil>0 && now>=hintUntil && !ChatBook.Broken) ChatStatus(null);
            if (now>nextWindowCheck) {
                nextWindowCheck=now+.65;
                CheckFullscreen();
                if(animatingFaces!=FaceMotion) RefreshFaces();
                ScheduleUpdate();
                RemindDesk(now);
                RefreshWeather();
            }
            if (countdown.FinishIfDue(now)) {
                watch=false;TimeMode();
                if (expanded) { if(page!=Page.Agent && !InSettings) Switch(Page.Time); }
                else {
                    alarm=true;
                    Banner("timer","Время вышло","Нажми, чтобы закрыть",0);
                }
                if (!fullScreen) Balloon("Время вышло","Таймер Atleyra завершён.");
            }
            if (hasBanner && now>bannerUntil && !alarm) ClearBanner();
            GreetingTick(now);
            if (gesture==null && hoverDeadline>0 && now>hoverDeadline && !expanded && !movingWindow && !alarm && !hasBanner && surface.IsMouseOver) {
                OpenPanel(Page.Agent);hoverOpened=true;
            }
            if (gesture==null && (leaveDeadline>0 && now>leaveDeadline || peekDeadline>0 && now>peekDeadline) && !pinned && !dialog && !draggingOut && !(InSettings && center.HoldPhone))
                ClosePanel();
            RefreshClock();
            if (InSettings) center.PhoneTick(now);
            ScenePulse();
            if (sleepMusic!=null) TickSleep(now);
            if (expanded && page==Page.Time) RefreshTime();
            if (expanded && page==Page.Music) UpdateSeek();
            if (expanded && page==Page.Stats && now-lastCpuTime>=1) RefreshStats();
            bool rapid=expanded && watch && stopwatch.Running && page==Page.Time;
            int interval=quick && quickLeave>0?60:rapid?40:200;
            if(pulse.Interval.TotalMilliseconds!=interval) pulse.Interval=TimeSpan.FromMilliseconds(interval);
            bool meters=Motion && media.Playing && IsVisible && (expanded?page==Page.Music:
                !quick && (recordVisible?prefs.MusicLook!=0:prefs.Appearance==2) && !hasBanner && !alarm);
            if (meterTick.IsEnabled!=meters) {
                meterTick.IsEnabled=meters;
                if (!meters) {coverWave.Update(0,0,false);smallMeter.Update(0,0,false);playerMeter.Update(0,0,false);}
            }
        }
    }
}
