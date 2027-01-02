// Compiled only for -WindowLab in an isolated Windows CI desktop.
// WPF events target this exact window. No system input is injected.
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace Orbit {
    partial class Island {
        Island() : this(true,true) {
            // Use the display and the actual transparent HWND, with synthetic
            // preferences. Leave hotkeys, storage, media and the tray disconnected.
            nativeLayout=true;
            testModelFiles=delegate(Model m) {return m.key=="Qwen3.5-4B";};
            prefs.Brain="Qwen3.5-4B";
            Topmost=false;ShowActivated=true;pinned=true;
            Place();
        }
        internal static void CheckNativeLayout() {
            if(Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT")!="github-hosted" ||
                Environment.GetEnvironmentVariable("GITHUB_ACTIONS")!="true")
                throw new InvalidOperationException("Run the island lab only in Windows CI.");
            var window=new Island();
            try {
                window.Show();window.Activate();
                window.LayoutLab();
            } finally {window.Close();}
            Console.WriteLine("OK: real WPF window, captured drag + Escape, resize, menu hit tests, mascot clock and hidden state");
        }
        void PumpLayout() {
            UpdateLayout();
            Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(delegate{}));
            UpdateLayout();
        }
        // Only the disposable browser started by BrowserLab may be used here.
        // Exercise the product task loop, including its permission, focus and
        // cancellation state. No keyboard, global media key or model download.
        internal static void CheckPlayerFlight(DeskApp browser) {
            if(Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT")!="github-hosted" ||
                Environment.GetEnvironmentVariable("GITHUB_ACTIONS")!="true" ||
                browser.Window==IntPtr.Zero || GetForegroundWindow()!=browser.Window)
                throw new InvalidOperationException("Expected the isolated browser in the foreground.");
            var window=new Island();
            try {
                window.Topmost=true;window.Show();window.Activate();
                window.hwnd=new WindowInteropHelper(window).Handle;
                window.OpenPanel(Page.Agent);window.NewChat();window.PumpLayout();
                window.PlayerTask(browser,false);
                window.PlayerTask(browser,true);
            } finally {window.StopFlight();window.Close();}
        }
        void PlayerTask(DeskApp browser,bool allow) {
            const string task="Поставь музыку на паузу";
            previousWindow=browser;
            PrepareTask(task);Plan(task,true);
            Assert(checking && flight==null && ai==null && description==null && localAction==null &&
                original==task && reviewBrain==BrainKey && GetForegroundWindow()==hwnd,"Expected a staged textual request");
            // Test profiles disable RunPlan and StartFlight. Use their internal
            // task and approval handlers only for this exact isolated window.
            System.Threading.Tasks.Task work=null;
            Dispatcher.BeginInvoke(new Action(delegate {work=RunWindowTask(task);}));
            var clock=System.Diagnostics.Stopwatch.StartNew();
            int reviews=0;bool overlay=false;
            while((work==null || !work.IsCompleted) && clock.ElapsedMilliseconds<24000) {
                PumpLayout();
                var run=flight;
                if(run!=null && run.Overlay!=null && run.Overlay.Active) overlay=true;
                if(run!=null && run.Approval!=null && !run.Approval.Task.IsCompleted) {
                    Assert(++reviews==1 && run.Opening && run.Step==1 && run.Window==null && PreviousHandle()==browser.Window &&
                        draftBox.Text.Contains(task) && draftBox.Text.ToLowerInvariant().Contains(browser.Name.ToLowerInvariant()) &&
                        !run.ReadImage && !run.ShowPicture && run.Permit==null && !run.WithoutImage &&
                        sightChoice.IsVisible && applyPlan.IsEnabled,"Only review the fixture window once");
                    if(allow) {
                        // The isolated browser exposes the player via UI Automation.
                        // Exercise the real opt-out. CI must never load a vision model.
                        sightChoice.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        Assert(run.WithoutImage && !run.ReadImage && !run.ShowPicture,"Opt out before starting playback");
                        ApproveStep();
                        Assert(!run.ReadImage && !run.ShowPicture,"The confirmed choice forbids capture");
                    }
                    else returnButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                }
                System.Threading.Thread.Sleep(10);
            }
            Assert(work!=null && work.IsCompleted,"Player task timed out");
            work.GetAwaiter().GetResult();
            Assert(flight==null && ai==null && reviews==1 && brain==null,"Task must finish without an inference engine");
            if(!allow) {
                Assert(!overlay && IsChat,"No window or overlay after cancelling the first review");
                Console.WriteLine("OK: cancelled in the actual WPF player approval");
                return;
            }
            if(!overlay || !draftBox.Text.Contains("«Pause»") || !draftBox.Text.Contains("«Play»") ||
                reviewStatus.Text!="Готово") throw new InvalidOperationException("Expected the observed player transition: "+draftBox.Text);
        }
        void Hit(FrameworkElement element,string name,double dx=-1,double dy=-1) {
            var spot=new Point(dx<0?element.ActualWidth/2:dx,dy<0?element.ActualHeight/2:dy);
            var p=element.TranslatePoint(spot,this);
            var hit=InputHitTest(p) as Visual;
            Assert(element.IsVisible && p.X>=0 && p.Y>=0 && p.X<ActualWidth && p.Y<ActualHeight &&
                hit!=null && (hit==element || element.IsAncestorOf(hit)),
                "Unreachable "+name+" at "+p+" inside "+ActualWidth+" x "+ActualHeight+
                ", got "+(hit==null?"null":hit.GetType().Name));
        }
        void LabDrag(FrameworkElement handle,int dx,int dy,bool cancel) {
            handle.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,Environment.TickCount,MouseButton.Left){
                RoutedEvent=UIElement.MouseLeftButtonDownEvent});
            Assert(gesture!=null && gesture.Owner==handle && handle.IsMouseCaptured,"Handle captures pointer");
            MoveGesture(new POINT{x=gesture.Start.x+dx,y=gesture.Start.y+dy});
            Assert(gesture.Changed && movingWindow,"Gesture moved");
            if(cancel) {
                RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(this),Environment.TickCount,Key.Escape){
                    RoutedEvent=UIElement.PreviewKeyDownEvent});
            } else {
                handle.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,Environment.TickCount,MouseButton.Left){
                    RoutedEvent=UIElement.MouseLeftButtonUpEvent});
            }
            PumpLayout();
            Assert(gesture==null && !movingWindow && !handle.IsMouseCaptured,"Capture released");
        }
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(POINT where);
        void OverlayLab(Flight run) {
            var owner=new WindowInteropHelper(this).Handle;
            Activate();PumpLayout();
            var point=workStop.PointToScreen(new Point(34,20));
            var spot=new POINT {x=(int)point.X,y=(int)point.Y};
            Assert(GetForegroundWindow()==owner && WindowFromPoint(spot)==owner,"Start from the isolated Stop button");
            var glass=run.Overlay=new AgentOverlay(owner,dpi,map.Scale,workPlanet,false,run.Stop.Token);
            try {
                glass.Aim(point).GetAwaiter().GetResult();PumpLayout();
                Assert(glass.Passive && glass.Active && !glass.Running && (glass.Position-point).Length<.1,
                    "No activation, focus movement or clock in reduced motion");
                Assert(WindowFromPoint(spot)==owner && GetForegroundWindow()==owner,
                    "Pointer directly over Stop must pass through to the underlying HWND");
                Hit(workStop,"Stop under the screen pointer");
            } finally {run.ReleaseScreen();}
            Assert(!glass.Active && !glass.Passive && !glass.Running,"All five surfaces detached");
            var animated=run.Overlay=new AgentOverlay(owner,dpi,map.Scale,workPlanet,true,run.Stop.Token);
            var move=animated.Aim(point);
            Assert(animated.Running && !move.IsCompleted,"Movement starts with the task");
            workStop.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));PumpLayout();
            Assert(!animated.Active && !animated.Passive && !animated.Running && !workPlanet.FocusPoint.HasValue &&
                workPlanet.Departure==0 && WindowFromPoint(spot)!=IntPtr.Zero,"Stop detaches an in-flight pointer");
            Console.WriteLine("OK: five click-through surfaces, Stop reachable under pointer, immediate cancellation");
        }
        void SettingsLab() {
            var owner=PresentationSource.FromVisual(this) as HwndSource;
            Assert(owner!=null,"Island HWND required");
            var text=phraseBox.Text;
            phraseBox.Select(0,3);
            ToggleChatMenu();PumpLayout();Hit(toolsSettings,"settings");
            toolsSettings.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            foreach(var section in new[]{Section.Home,Section.Appearance,Section.Chat,Section.Models}) {
                if(section!=Section.Home) OpenCenter(section);
                PumpLayout();
                Assert(InSettings && center.Current==section && PresentationSource.FromVisual(center.shell)==owner &&
                    ChatFaces(surface,true)==1,"Settings share the island HWND and one Aylbi: "+section);
                foreach(var b in VisibleButtons(center.shell)) if(b.IsEnabled)
                    Hit(b,System.Windows.Automation.AutomationProperties.GetName(b));
                RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,owner,Environment.TickCount,Key.Escape){
                    RoutedEvent=UIElement.PreviewKeyDownEvent});
                PumpLayout();
                if(section==Section.Home) {
                    Assert(IsChat && center==null,"Esc returns to chat from settings home");
                    OpenCenter(Section.Home);
                } else Assert(InSettings && center.Current==Section.Home,"Esc returns to settings home");
            }
            SettingsBack();PumpLayout();
            Assert(IsChat && phraseBox.Text==text && phraseBox.SelectedText==text.Substring(0,3) &&
                PresentationSource.FromVisual(phraseBox)==owner && !actionMode,"One HWND and same draft on return");
            Console.WriteLine("OK: embedded settings on one HWND, hit tests and Esc return to the original draft");
        }
        void LayoutLab() {
            ClosePanel();PumpLayout();Hit(compact,"compact pill");
            var badge=smallPlanet;
            badge.Look=delegate{return Orbi.Target(200,40,64);};
            badge.Set(false,Orbi.Mood.Ready,true);
            Assert(badge.Running,"Visible mascot animates");
            double y=compact.PointToScreen(new Point()).Y;
            LabDrag(compact,0,66,false);
            var delta=compact.PointToScreen(new Point()).Y-y;
            Console.WriteLine("Island drag dy="+delta+" at scale "+map.Scale+" and DPI "+dpi+" area "+workArea);
            Assert(!expanded && prefs.Floating && Math.Abs(delta-66)<3,
                "Vertical drag moves the visible island without opening it, measured "+delta);
            OpenPanel(Page.Music);PumpLayout();
            Assert(!badge.Running,"Hidden mascot stops");
            Hit(panelHead,"player title",68,18);
            var start=panelHead.PointToScreen(new Point());
            LabDrag(panelHead,35,34,true);
            Assert(expanded && (panelHead.PointToScreen(new Point())-start).Length<3,"Esc cancels without closing the player");
            LabDrag(panelHead,-51,44,false);
            Assert((panelHead.PointToScreen(new Point())-start-new Vector(-51,44)).Length<3,"Diagonal player drag");
            OpenPanel(Page.Agent);NewChat();
            foreach(double corner in new[]{0.0,1.0,.5}) {
                prefs.Floating=true;prefs.FloatX=corner;prefs.FloatY=corner;prefs.ValidateLayout();
                foreach(var dimensions in new[]{new Size(342,476),new Size(640,792),new Size(394,604)}) {
                    SetChatDimensions((int)dimensions.Width,(int)dimensions.Height);PumpLayout();
                    Hit(chatHead,"drag title",64,19);Hit(chatFace,"Aylbi");Hit(chatOptions,"more");Hit(chatFold,"fold");
                    Hit(historyButton,"history");Hit(createChat,"new");Hit(chatPin,"pin");
                    Hit(phraseBox,"composer");Hit(sendChat,"send");Hit(modeButton,"model");
                    Hit(microphone,"voice");Hit(actionToggle,"PC");
                    Hit(resizeSide,"side grip");Hit(resizeEnd,"end grip");Hit(resizeCorner,"corner grip");
                    ToggleChatMenu();PumpLayout();
                    Hit(chatWidgets,"widgets");Hit(toolsSettings,"settings");
                    Hit(toolsTour,"tour");Hit(textMore,"zoom");
                    CloseChatMenu(false);
                }
            }
            prefs.FloatX=prefs.FloatY=0;SetChatDimensions(342,450);PumpLayout();
            LabDrag(resizeCorner,58,39,false);
            Assert(map.ChatW>342 && map.ChatH>450,"Resize via real corner");
            Hit(chatOptions,"menu after resize");
            phraseBox.Text="Черновик";
            ToggleChatMenu();PumpLayout();
            textMore.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));PumpLayout();
            Hit(textReset,"reset zoom");
            Assert(prefs.ChatZoom==110 && phraseBox.Text=="Черновик","Zoom preserves input");
            CloseChatMenu(false);SettingsLab();
            StartTour(false);TourFrame(.44);PumpLayout();
            Hit(tourNext,"next during morph");Hit(phraseBox,"composer during morph");
            TourFrame(3*StepSeconds+1.6);PumpLayout();
            Hit(actionToggle,"target under passive arrow");EndTour();
            var active=flight=new Flight{Step=1};
            Busy(active,"Пример",Orbi.Mood.Looking);ProgressFrame(.55);PumpLayout();
            Hit(workStop,"always accessible stop");
            OverlayLab(active);
            Assert(flight==null && IsChat && !progressTimer.IsEnabled && !workPlanet.Running,"Stop detaches work indicator");
            active.Stop.Dispose();
            ClosePanel();PumpLayout();
            Assert(stage.Width==Wide && stage.Height==AssistantTall,"Release the expanded window");
        }
    }
}
