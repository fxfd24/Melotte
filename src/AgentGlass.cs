using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace Orbit {
    // The four stationary edges and the small moving pointer are separate
    // layered windows. No desktop-sized bitmap, screen capture or input hook.
    sealed class AgentGlass : Window {
        const int Extended=-20,PassThrough=0x20,ToolWindow=0x80,NoActivate=0x08000000;
        const int NoResize=1,NoZOrder=4,Passive=0x10,KeepOwner=0x200;
        [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int ExtendedStyle(IntPtr hwnd,int field);
        [DllImport("user32.dll",EntryPoint="SetWindowLongW")] static extern int ExtendedStyle(IntPtr hwnd,int field,int value);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd,IntPtr order,int x,int y,int w,int h,int flags);
        static readonly IntPtr TopmostBand=new IntPtr(-1);
        IntPtr handle;
        internal bool PassiveStyle {
            get {
                int bits=PassThrough|ToolWindow|NoActivate;
                return handle!=IntPtr.Zero && (ExtendedStyle(handle,Extended)&bits)==bits;
            }
        }
        internal AgentGlass(UIElement content,Rect pixels,double dpi) {
            ShowInTaskbar=false;WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;
            WindowStartupLocation=WindowStartupLocation.Manual;AllowsTransparency=true;
            Background=Brushes.Transparent;Topmost=true;ShowActivated=false;
            Focusable=false;IsHitTestVisible=false;Content=content;
            Left=pixels.Left/dpi;Top=pixels.Top/dpi;Width=pixels.Width/dpi;Height=pixels.Height/dpi;
            SourceInitialized+=delegate {
                handle=new WindowInteropHelper(this).Handle;
                ExtendedStyle(handle,Extended,ExtendedStyle(handle,Extended)|PassThrough|ToolWindow|NoActivate);
                HwndSource.FromHwnd(handle).AddHook(RejectInput);
            };
            Closed+=delegate {handle=IntPtr.Zero;};
        }
        internal void Display(Rect pixels) {
            new WindowInteropHelper(this).EnsureHandle();
            if(!PassiveStyle) throw new InvalidOperationException();
            Show();
            if(!PassiveStyle || !SetWindowPos(handle,TopmostBand,(int)pixels.X,(int)pixels.Y,
                (int)pixels.Width,(int)pixels.Height,Passive|KeepOwner)) throw new InvalidOperationException();
        }
        internal bool Place(int x,int y) {
            return handle!=IntPtr.Zero && SetWindowPos(handle,IntPtr.Zero,x,y,0,0,NoResize|NoZOrder|Passive|KeepOwner);
        }
        static IntPtr RejectInput(IntPtr hwnd,int message,IntPtr wp,IntPtr lp,ref bool handled) {
            if(message==0x84) {handled=true;return new IntPtr(-1);} // HTTRANSPARENT
            if(message==0x21) {handled=true;return new IntPtr(3);}  // MA_NOACTIVATE
            return IntPtr.Zero;
        }
    }

    sealed class AgentEdge : FrameworkElement {
        readonly Rect frame;
        readonly bool glow;
        internal AgentEdge(Rect screen,Rect strip,double dpi,bool soft) {
            frame=new Rect((screen.Left-strip.Left)/dpi,(screen.Top-strip.Top)/dpi,screen.Width/dpi,screen.Height/dpi);
            glow=soft;IsHitTestVisible=false;ClipToBounds=true;
        }
        internal static Rect[] Strips(Rect screen,double dpi) {
            int size=(int)Math.Min(Math.Ceiling(26*dpi),Math.Floor(Math.Min(screen.Width,screen.Height)/3));
            return new[] {
                new Rect(screen.X,screen.Y,screen.Width,size),
                new Rect(screen.X,screen.Bottom-size,screen.Width,size),
                new Rect(screen.X,screen.Y+size,size,screen.Height-2*size),
                new Rect(screen.Right-size,screen.Y+size,size,screen.Height-2*size)
            };
        }
        internal static void Paint(DrawingContext dc,Rect rect,bool soft) {
            // Use one monitor-space path on every strip so corners line up.
            var path=rect;path.Inflate(-1.6,-1.6);
            if(soft) {
                for(int i=21;i>1;i--) {
                    double opacity=Math.Pow(1-i/22.0,2.4);
                    var ink=new SolidColorBrush(Color.FromArgb((byte)(135*opacity),26,125,255));ink.Freeze();
                    var line=path;line.Inflate(-i,-i);
                    double curve=Math.Max(0,14-i);
                    if(line.Width>0 && line.Height>0) dc.DrawRoundedRectangle(null,new Pen(ink,1.3),line,curve,curve);
                }
            }
            var tint=new LinearGradientBrush(Artwork.ColorOf("#4991FF"),Artwork.ColorOf("#4C79FF"),23);
            tint.GradientStops.Add(new GradientStop(Artwork.ColorOf("#77DDFF"),.43));
            tint.GradientStops.Add(new GradientStop(Artwork.ColorOf("#4098FF"),.72));
            tint.Freeze();
            dc.DrawRoundedRectangle(null,new Pen(tint,soft?3.2:2.5),path,14,14);
            if(soft) dc.DrawRoundedRectangle(null,new Pen(Artwork.Ink("#94CCF3FF"),1),path,14,14);
        }
        protected override void OnRender(DrawingContext dc) {
            base.OnRender(dc);
            Paint(dc,frame,glow);
        }
    }

    sealed class AgentMarker : Canvas {
        internal const int Half=56;
        readonly RingPointer cursor;
        readonly RadialGradientBrush aura;
        readonly Pen ripple=new Pen(Artwork.Ink("#9CEBFF"),1.8);
        double pulse=-1;
        internal AgentMarker() {
            Width=Height=2*Half;IsHitTestVisible=false;
            aura=new RadialGradientBrush();
            aura.GradientStops.Add(new GradientStop(Artwork.ColorOf("#785E9BFF"),0));
            aura.GradientStops.Add(new GradientStop(Artwork.ColorOf("#535B76FA"),.28));
            aura.GradientStops.Add(new GradientStop(Artwork.ColorOf("#256151F7"),.58));
            aura.GradientStops.Add(new GradientStop(Artwork.ColorOf("#004643FE"),1));
            aura.Freeze();ripple.Freeze();
            cursor=UI.Put(this,new RingPointer(Artwork.Ink("#5989FF")){Width=112,Height=112},0,0);
        }
        internal void Draw(double morph,double action,double ringScale) {
            var origin=new Point(Half,Half);
            cursor.Pose(null,origin,origin,morph,1.01,26.35*ringScale);
            Opacity=RingPointer.Ease(morph/.2);
            if(pulse!=action) {pulse=action;InvalidateVisual();}
        }
        protected override void OnRender(DrawingContext dc) {
            base.OnRender(dc);
            dc.DrawEllipse(aura,null,new Point(Half+8,Half+8),42,42);
            if(pulse>=0 && pulse<1) {
                double size=6+20*RingPointer.Ease(pulse);
                dc.PushOpacity(1-pulse);
                dc.DrawEllipse(null,ripple,new Point(Half,Half),size,size);dc.Pop();
            }
        }
    }
}
