using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Forms=System.Windows.Forms;
using Drawing=System.Drawing;

namespace Orbit {
    // All screen coordinates here are DIPs. A point is stored as a fraction of
    // the space in which the *visible* panel can travel. Changing the panel
    // size keeps the chosen corner or centre, even on a smaller monitor.
    struct WindowMap {
        public const int MinWidth=342,MaxWidth=980,MinHeight=450,MaxHeight=1280;
        public Rect Area;
        public double X,Y,Scale;
        public int ChatW,ChatH,LimitW,LimitH;
        public static double Clamp(double x,double low,double high) {return Math.Max(low,Math.Min(high,x));}
        static double Fraction(double pos,double travel,double fallback) {
            return travel<.5?fallback:Clamp(pos/travel,0,1);
        }
        public WindowMap(Preferences p,Rect work) {
            double gap=p.Floating?0:Math.Min(10,work.Height*.05);
            Area=new Rect(work.Left,work.Top+gap,work.Width,work.Height-2*gap);
            Scale=p.Scale==0?.85:p.Scale==2?1.15:1;
            Scale=Math.Min(Scale,Math.Min(Math.Max(1,work.Width-12)/394,Math.Max(1,work.Height-24)/604));
            X=p.Floating?p.FloatX:Fraction(work.Width*p.Anchor-197*Scale,work.Width-394*Scale,.5);
            Y=p.Floating?p.FloatY:p.Bottom?1:0;
            LimitW=Math.Min(MaxWidth,(int)Math.Floor((Area.Width-1)/Scale));
            LimitH=Math.Min(MaxHeight,(int)Math.Floor((Area.Height-1)/Scale));
            ChatW=(int)Clamp(p.ChatWidth,MinWidth,LimitW);
            ChatH=(int)Clamp(p.ChatHeight,MinHeight,LimitH);
        }
        public Point Origin(double w,double h) {
            return new Point(Area.Left+(Area.Width-w*Scale)*X,Area.Top+(Area.Height-h*Scale)*Y);
        }
        public void Move(Preferences p,Rect work,double left,double top,double w,double h) {
            p.Floating=true;
            p.FloatX=Fraction(left-work.Left,work.Width-w*Scale,X);
            p.FloatY=Fraction(top-work.Top,work.Height-h*Scale,Y);
            p.Bottom=p.FloatY>.5;
            p.Anchor=Clamp((p.FloatX*(work.Width-w*Scale)+w*Scale*.5)/work.Width,0,1);
        }
        // Resize from the edge furthest from the anchor. At the centre both
        // halves grow equally, so the edge under the mouse moves at 1:1.
        public int ResizeX(int start,double dx) {
            double f=X>.5?-X:1-X;
            return (int)Math.Round(Clamp(start+dx/(Scale*f),MinWidth,LimitW));
        }
        public int ResizeY(int start,double dy) {
            double f=Y>.5?-Y:1-Y;
            return (int)Math.Round(Clamp(start+dy/(Scale*f),MinHeight,LimitH));
        }
    }

    partial class Island {
        WindowMap map;
        Rect workArea;
        bool reserved,refreshingLayout,trim;
        Button panelFold,chatFold,dockButton,screenButton;
        bool IsChat {
            get {return expanded && page==Page.Agent && !Observing && commandPage!=null && commandPage.Visibility==Visibility.Visible;}
        }
        double PageWidth {get {return InSettings?Math.Ceiling(center.shell.Width*center.Fit(map)):IsChat?map.ChatW:Wide;}}
        double PageHeight {get {return InSettings?Math.Ceiling(center.shell.Height*center.Fit(map)):page!=Page.Agent?Tall:Observing?136:IsChat?map.ChatH:reviewPage!=null?reviewPage.Height:AssistantTall;}}
        Rect WorkRect(Forms.Screen display) {
            var a=display.WorkingArea;
            return new Rect(a.Left/dpi,a.Top/dpi,a.Width/dpi,a.Height/dpi);
        }
        void Place() {
            if(!nativeLayout) workArea=new Rect(0,0,1920,1080);
            else {
                using(var ctx=Drawing.Graphics.FromHwnd(IntPtr.Zero)) dpi=ctx.DpiX/96.0;
                workArea=WorkRect(Display);
            }
            Relocate(IsChat || InSettings || reserved);
        }
        void Relocate(bool large,bool keepRoom=false) {
            if(refreshingLayout) return;
            refreshingLayout=true;
            try {
                var old=map;
                map=new WindowMap(prefs,workArea);
                reserved=large;
                if(InSettings) center.FitTo(map);
                double nextWidth=large?Math.Max(Wide,InSettings?PageWidth:map.ChatW):Wide;
                double nextHeight=large?Math.Max(AssistantTall,InSettings?PageHeight:map.ChatH):AssistantTall;
                stage.Width=keepRoom?Math.Max(stage.Width,nextWidth):nextWidth;
                stage.Height=keepRoom?Math.Max(stage.Height,nextHeight):nextHeight;
                trim=stage.Width!=nextWidth || stage.Height!=nextHeight;
                if(nativeLayout) {
                    var origin=map.Origin(stage.Width,stage.Height);
                    double w=Math.Ceiling(stage.Width*map.Scale),h=Math.Ceiling(stage.Height*map.Scale);
                    if(Width!=w) Width=w;
                    if(Height!=h) Height=h;
                    var scale=stage.RenderTransform as ScaleTransform;
                    if(scale==null || scale.ScaleX!=map.Scale || scale.ScaleY!=map.Scale)
                        stage.RenderTransform=new ScaleTransform(map.Scale,map.Scale);
                    double x=WindowMap.Clamp(Math.Round(origin.X),workArea.Left,workArea.Right-w);
                    double y=WindowMap.Clamp(Math.Round(origin.Y),workArea.Top,workArea.Bottom-h);
                    if(Left!=x) Left=x;
                    if(Top!=y) Top=y;
                }
                if(chatArea!=null && (map.ChatW!=old.ChatW || map.ChatH!=old.ChatH)) LayoutChat();
                if(IsChat || InSettings) {width.Target=PageWidth;height.Target=PageHeight;}
                if(old.Scale>0 && ((map.X>.5)!=(old.X>.5) || (map.Y>.5)!=(old.Y>.5))) RefreshOrientation();
                if(compact!=null) LayoutSurface();
            } finally {refreshingLayout=false;}
        }
        void RefreshOrientation() {
            if(InSettings) center.Header();
            if(panelFold!=null) panelFold.Content=UI.Icon(prefs.Bottom?"down":"up",18,UI.Grey);
            if(chatFold!=null) chatFold.Content=UI.Icon(prefs.Bottom?"down":"up",18,UI.Grey);
            if(dockButton!=null) {
                dockButton.Content=DockLabel;
                UI.Name(dockButton,prefs.Floating?"Вернуть островок к верхнему краю":"Сменить край экрана");
            }
            if(screenButton!=null) screenButton.Content="Экран "+(prefs.Monitor+1);
            LayoutGrips();
        }
        string DockLabel {get{return prefs.Floating?"Свободно":prefs.Bottom?"Снизу":"Сверху";}}
        void DockAt(double x,bool bottom) {
            prefs.Floating=false;prefs.Bottom=bottom;prefs.Anchor=x;
        }

        // All drags are local pointer captures. Never install a global hook.
        sealed class Gesture {
            public FrameworkElement Owner;
            public POINT Start;
            public WindowMap Map;
            public double Left,Top,Anchor,FloatX,FloatY;
            public int Monitor,Width,Height;
            public bool X,Y,Floating,Bottom,Changed;
            public bool Resize {get{return X||Y;}}
        }
        Gesture gesture;
        void DragHandle(FrameworkElement el,bool click) {BindGesture(el,click,false,false);}
        bool BeginGesture(FrameworkElement el,bool horizontal,bool vertical) {
            POINT start;
            if(gesture!=null || Observing || !GetCursorPos(out start) || !el.CaptureMouse()) return false;
            var origin=map.Origin(width.Value,height.Value);
            CaptureStart(el,start,horizontal,vertical,!nativeLayout?origin:
                new Point(Left+Canvas.GetLeft(surface)*map.Scale,Top+Canvas.GetTop(surface)*map.Scale));
            return true;
        }
        void CaptureStart(FrameworkElement el,POINT start,bool horizontal,bool vertical,Point origin) {
            gesture=new Gesture {Owner=el,Start=start,Map=map,X=horizontal,Y=vertical,
                Left=origin.X,Top=origin.Y,
                Width=prefs.ChatWidth,Height=prefs.ChatHeight,Monitor=prefs.Monitor,
                Bottom=prefs.Bottom,Floating=prefs.Floating,Anchor=prefs.Anchor,FloatX=prefs.FloatX,FloatY=prefs.FloatY};
        }
        void BindGesture(FrameworkElement el,bool click,bool horizontal,bool vertical) {
            if(el!=surface && !horizontal && !vertical) el.Cursor=click?Cursors.Hand:Cursors.SizeAll;
            el.MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e) {
                if(el==surface || e.Handled || gesture!=null || Observing) return;
                if((horizontal || vertical) && e.ClickCount==2) {
                    e.Handled=true;SetChatDimensions(394,604);return;
                }
                e.Handled=BeginGesture(el,horizontal,vertical);
            };
            el.MouseMove+=delegate(object sender,MouseEventArgs e) {
                if(gesture==null || gesture.Owner!=el || !el.IsMouseCaptured || e.LeftButton!=MouseButtonState.Pressed) return;
                POINT pos;
                if(GetCursorPos(out pos)) MoveGesture(pos);
            };
            el.MouseLeftButtonUp+=delegate(object sender,MouseButtonEventArgs e) {
                if(gesture==null || gesture.Owner!=el) return;
                bool tap=!gesture.Changed;
                FinishGesture(false);
                if(tap && click) {
                    if(IsChat && el==chatFace) {ShowHistory(false);phraseBox.Focus();}
                    else if(alarm) ClearAlarm();else if(bannerLink.HasValue) OpenCenter(bannerLink.Value);else OpenAssistant(false);
                }
                e.Handled=true;
            };
            el.LostMouseCapture+=delegate {if(gesture!=null && gesture.Owner==el) FinishGesture(false);};
        }
        void MoveGesture(POINT pos) {
            var g=gesture;
            if(g==null) return;
            double dx=(pos.x-g.Start.x)/dpi,dy=(pos.y-g.Start.y)/dpi;
            if(!g.Changed && Math.Abs(dx)<Math.Max(1,SystemParameters.MinimumHorizontalDragDistance) &&
                Math.Abs(dy)<Math.Max(1,SystemParameters.MinimumVerticalDragDistance)) return;
            if(!g.Changed) {
                g.Changed=movingWindow=true;
                hoverOpened=false;hoverDeadline=leaveDeadline=peekDeadline=0;
                ResetMusicDwell();EndTour();Settle();
            }
            if(g.Resize) {
                if(g.X) prefs.ChatWidth=g.Map.ResizeX(g.Map.ChatW,dx);
                if(g.Y) prefs.ChatHeight=g.Map.ResizeY(g.Map.ChatH,dy);
                Relocate(true);Settle();return;
            }
            if(nativeLayout && !workArea.Contains(new Point(pos.x/dpi,pos.y/dpi))) {
                var screen=Forms.Screen.FromPoint(new Drawing.Point(pos.x,pos.y));
                int index=Array.FindIndex(Forms.Screen.AllScreens,s=>s.DeviceName==screen.DeviceName);
                if(index>=0 && index!=prefs.Monitor) {
                    prefs.Monitor=index;workArea=WorkRect(screen);Relocate(reserved);Settle();
                }
            }
            map.Move(prefs,workArea,g.Left+dx,g.Top+dy,width.Value,height.Value);
            Relocate(reserved);
        }
        void FinishGesture(bool undo) {
            var g=gesture;
            if(g==null) return;
            gesture=null;movingWindow=false;
            if(g.Owner!=null && g.Owner.IsMouseCaptured) g.Owner.ReleaseMouseCapture();
            if(!g.Changed) return;
            if(undo) {
                prefs.Floating=g.Floating;prefs.Bottom=g.Bottom;prefs.Anchor=g.Anchor;
                prefs.FloatX=g.FloatX;prefs.FloatY=g.FloatY;prefs.Monitor=g.Monitor;
                prefs.ChatWidth=g.Width;prefs.ChatHeight=g.Height;
                Place();Settle();
            } else Save();
            RefreshOrientation();
            if(quick && !surface.IsMouseOver) quickLeave=Now+.22;
        }
    }
}
