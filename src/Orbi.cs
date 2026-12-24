using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace Orbit {
    // All coordinates are in DIPs. Nothing is rendered while the assistant is closed.
    sealed class Orbi : FrameworkElement {
        public enum Mood {Ready,Listening,Planning,Review,Done}
        readonly DispatcherTimer timer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(42)};
        static readonly Dictionary<string,Brush> inks=new Dictionary<string,Brush>();
        static readonly Dictionary<string,Geometry> shapes=new Dictionary<string,Geometry>();
        static Brush Ink(string code) {
            Brush result;
            if(!inks.TryGetValue(code,out result)) inks[code]=result=Artwork.Ink("#"+code);
            return result;
        }
        static Pen Line(string color,double width) {
            var p=new Pen(Ink(color),width){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
            p.Freeze();return p;
        }
        static Geometry Path(string d) {
            Geometry result;
            if(!shapes.TryGetValue(d,out result)) {result=Geometry.Parse(d);result.Freeze();shapes[d]=result;}
            return result;
        }
        static Brush Gradient(Point origin,params string[] colors) {
            var b=new RadialGradientBrush {Center=origin,GradientOrigin=origin,RadiusX=.81,RadiusY=.82};
            for(int i=0;i<colors.Length;i++) b.GradientStops.Add(new GradientStop(Artwork.ColorOf("#"+colors[i]),i/(double)(colors.Length-1)));
            b.Freeze();return b;
        }
        static readonly Point light=new Point(.29,.12);
        static readonly Brush planet=Gradient(light,"EDFFFF","94F7FF","44D6FB","597FFF","7936D5","1A2058");
        static readonly Brush universe=Gradient(light,"FFFFFF","DAD8FF","A18DFF","6266FE","4349B4","172448");
        static readonly Brush face=Gradient(new Point(.30,0),"34588B","173369","101F47","0D1131");
        static readonly Brush glow=Gradient(new Point(.5,.5),"645078FF","2A4D7BFD","005782FF","005782FF","005782FF");
        static readonly Brush shine=Gradient(new Point(.4,.4),"AA93FAFF","185EDCF8","005EDCF8");
        static readonly Brush ring=MakeRing();
        static Brush MakeRing() {
            var brush=new LinearGradientBrush(Artwork.ColorOf("#6ECEFF"),Artwork.ColorOf("#B697FF"),0);
            brush.GradientStops.Add(new GradientStop(Artwork.ColorOf("#EAFFFF"),.25));
            brush.GradientStops.Add(new GradientStop(Artwork.ColorOf("#74FFFF"),.63));
            brush.Freeze();return brush;
        }
        static readonly string[] glyphs={
            "M-5,-3 Q-5,-5 -3,-5 H3 Q5,-5 5,-3 V1 Q5,3 3,3 H0 L-3,5 V3 Q-5,3 -5,1Z",
            "M-5,-5 H5 V5 H-5Z M-5,-2 H5 M-1,-2 V5 M-5,1 H5",
            "M-5,-3 H-1 L1,-1 H5 V4 H-5Z M-5,0 H5",
            "M5,0 A5,5 0 1 1 -5,0 A5,5 0 1 1 5,0 M-5,0 H5 M0,-5 Q-5,0 0,5 Q5,0 0,-5"
        };
        static readonly string[] accent={"73E4FF","8AF3BA","FFCA77","D5A5FF"};
        bool space;
        Mood mood;
        double time,last,jump;
        readonly bool badge;
        public Orbi(bool badge=false) {
            this.badge=badge;
            Width=badge?60:360;Height=badge?44:121;IsHitTestVisible=false;
            timer.Tick+=delegate {
                double now=System.Diagnostics.Stopwatch.GetTimestamp()/(double)System.Diagnostics.Stopwatch.Frequency;
                time+=Math.Min(.13,now-last);last=now;
                InvalidateVisual();
            };
            Unloaded+=delegate {timer.Stop();};
        }
        public void Set(bool full,Mood state,bool animate) {
            if(space!=full || mood!=state) {jump=time;space=full;mood=state;InvalidateVisual();}
            if(animate && !timer.IsEnabled) {last=System.Diagnostics.Stopwatch.GetTimestamp()/(double)System.Diagnostics.Stopwatch.Frequency;timer.Start();}
            else if(!animate && timer.IsEnabled) {timer.Stop();time=jump=0;InvalidateVisual();}
        }
#if GALLERY
        public void Frame(double t) {time=t;jump=0;InvalidateVisual();}
#endif
        void Satellite(DrawingContext dc,int i,double t) {
            double phase=t*.54+i*1.67;
            double x=(i<2?-1:1)*((i%2==0?101:136)+6*Math.Cos(phase));
            double y=((i+(i>=2?1:0))%2==0?-23:19)+6*Math.Sin(phase);
            double size=i%2==0?1.09:.94;
            dc.PushTransform(new TranslateTransform(x,y));
            dc.PushTransform(new ScaleTransform(size,size));
            dc.DrawEllipse(Ink("121A31"),Line(accent[i],.8),new Point(),12.4,12.4);
            dc.DrawGeometry(null,Line(accent[i],1.3),Path(glyphs[i]));
            dc.Pop();dc.Pop();
        }
        protected override void OnRender(DrawingContext dc) {
            base.OnRender(dc);
            double t=time,phase=t*1.9;
            double lift=Math.Sin(phase)*2.8;
            double pulse=Math.Max(0,1-(t-jump)*2.1);
            if(badge) {
                dc.PushTransform(new TranslateTransform(30,22));
                dc.PushTransform(new ScaleTransform(.438,.438));
            } else dc.PushTransform(new TranslateTransform(180,59));
            if(!badge) dc.DrawEllipse(glow,null,new Point(0,0),172,76);
            for(int i=0;!badge && i<35;i++) {
                double x=(i*83+19)%334-167,y=(i*37+8)%102-51;
                if(Math.Abs(x)<53 || (space && Math.Abs(x)>79 && Math.Abs(x)<155 && Math.Abs(y)>6 && Math.Abs(y)<37)) continue;
                double amount=.55+.35*Math.Sin(t*1.7+i*1.25);
                dc.PushOpacity(amount);
                if(i%7==0) {
                    dc.PushTransform(new TranslateTransform(x,y));
                    dc.DrawGeometry(Ink("BEEBFF"),null,Path("M0,-4 Q.5,-.4 3.5,0 Q.5,.4 0,4 Q-.5,.4 -3.5,0 Q-.5,-.4 0,-4Z"));dc.Pop();
                } else dc.DrawEllipse(Ink(i%2==0?"CEEEFF":"AC96FF"),null,new Point(x,y),i%3==0?1.25:.85,i%3==0?1.25:.85);
                dc.Pop();
            }
            if(space && !badge) {
                for(int n=0;n<2;n++) {
                    dc.PushTransform(new RotateTransform((n==0?-1:1)*10));
                    dc.DrawEllipse(null,Line(n==0?"5157CFEA":"4B9D88FF",.85),new Point(),146,21+3*n);dc.Pop();
                }
                for(int i=0;i<4;i++) Satellite(dc,i,t);
            }
            dc.PushTransform(new TranslateTransform(0,lift));
            double scale=1+(timer.IsEnabled?pulse*.065:0);
            dc.PushTransform(new ScaleTransform(scale,scale));
            if(mood==Mood.Listening) {
                for(int i=0;i<12;i++) {
                    double x=(i<6?-1:1)*(83+i%6*6),v=2.3+Math.Abs(Math.Sin(7*t+i*1.3))*10;
                    dc.DrawLine(Line("89F5F8",2.5),new Point(x,-v),new Point(x,v));
                }
            }
            var angle=new RotateTransform(-14+3*Math.Sin(.8*t));
            dc.PushTransform(angle);
            dc.DrawEllipse(null,new Pen(Ink("799AFF"),3.2),new Point(),64,14);
            dc.Pop();
            dc.DrawEllipse(space?universe:planet,Line("A5F1FCFF",.95),new Point(),42.5,42.5);
            dc.DrawGeometry(Ink("35F6FFFF"),null,Path("M-39,-11 Q-18,-43 18,-34 Q-12,-48 -31,-28 Q-37,-20 -39,-11Z"));
            dc.DrawGeometry(Ink("4F3E2AD2"),null,Path("M-30,29 Q9,50 39,12 Q20,59 -30,29Z"));
            double gaze=mood==Mood.Planning?Math.Sin(t*3)*3:Math.Sin(t*.9)*1.7;
            dc.PushTransform(new TranslateTransform(gaze,-5+Math.Cos(t*1.2)));
            dc.DrawRoundedRectangle(face,Line("927AEDFF",1.3),new Rect(-29,-18.5,58,33),16.5,16.5);
            dc.DrawGeometry(null,Line("624BA6EF",1),Path("M-23,-11 Q-17,-17 -5,-16 H12"));
            double blink=Math.Max(.09,Math.Min(1,Math.Abs((t+1.6)%4.7-2.35)*11));
            for(int i=-1;i<=1;i+=2) {
                double x=i*11+gaze*.6;
                dc.DrawEllipse(shine,null,new Point(x,-3),9,12*blink);
                if(mood==Mood.Done || mood==Mood.Review) {
                    dc.PushTransform(new TranslateTransform(x,-3));dc.DrawGeometry(null,Line("9FFFFB",3),Path("M-4,1 Q0,-6 4,1"));dc.Pop();
                } else dc.DrawRoundedRectangle(Ink("A8FFFF"),null,new Rect(x-3,-3-6*blink,6,12*blink),3,3);
                dc.DrawEllipse(Ink("ACF795EC"),null,new Point(i*19,4),2.6,1.2);
            }
            if(mood==Mood.Listening) dc.DrawEllipse(Ink("9EFFFE"),null,new Point(0,5),2,2.1+Math.Sin(t*9));
            else dc.DrawGeometry(null,Line("B4FDFF",1.55),Path("M-3.5,4 Q0,8 3.5,4"));
            dc.Pop();
            dc.PushTransform(angle);
            dc.DrawGeometry(null,new Pen(Ink("50431AB8"),5),Path("M-40,13 Q0,20 40,13"));
            dc.DrawGeometry(null,new Pen(ring,3.8),Path("M-64,0 A64,14 0 0 0 64,0"));
            double roll=t*(mood==Mood.Planning?4.7:1.55)+1.08;
            if(Math.Sin(roll)>0 || Math.Abs(Math.Cos(roll))>.67) {
                var point=new Point(64*Math.Cos(roll),14*Math.Sin(roll));
                dc.DrawEllipse(Ink("59AAFCFF"),null,point,6,6);
                dc.DrawEllipse(Ink("FFFFFF"),null,point,2.6,2.6);
            }
            dc.Pop();dc.Pop();dc.Pop();dc.Pop();
            if(badge) dc.Pop();
        }
    }
}
