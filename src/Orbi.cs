using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace Orbit {
    // Each face owns a small, visibility-bound motion clock. Only the smoothed
    // direction survives a frame. There is no global hook or pointer history.
    sealed class Orbi : FrameworkElement {
        public enum Mood {Ready,Listening,Planning,Review,Done,Looking,Acting,Waiting,Writing}
        readonly DispatcherTimer timer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(42)};
        static readonly Dictionary<string,Brush> inks=new Dictionary<string,Brush>();
        static readonly Dictionary<string,Geometry> shapes=new Dictionary<string,Geometry>();
        static Brush Ink(string code) {
            Brush result;
            if(!inks.TryGetValue(code,out result)) inks[code]=result=Artwork.Ink("#"+code);
            return result;
        }
        static readonly Dictionary<string,Dictionary<double,Pen>> lines=new Dictionary<string,Dictionary<double,Pen>>();
        static Pen Line(string color,double width) {
            Dictionary<double,Pen> sizes;
            if(!lines.TryGetValue(color,out sizes)) lines[color]=sizes=new Dictionary<double,Pen>();
            Pen p;
            if(!sizes.TryGetValue(width,out p)) {
                p=new Pen(Ink(color),width){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
                p.Freeze();sizes[width]=p;
            }
            return p;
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
        static readonly Point light=new Point(.29,.13);
        static readonly Brush planet=Gradient(light,"F4FFFF","94F7FD","42D3F2","427DF4","7040DF","141C51");
        static readonly Brush universe=Gradient(light,"FFFFFF","D6CAFF","A18DFF","5C5EEF","4339B2","15143C");
        static readonly Brush face=Gradient(new Point(.32,-.06),"275080","153059","0B1736","070D27");
        static readonly Brush glow=Gradient(new Point(.5,.5),"645078FF","2A4D7BFD","005782FF","005782FF","005782FF");
        static readonly Brush shine=Gradient(new Point(.47,.43),"BA62FFFF","295EDCF8","005EDCF8");
        static readonly Brush iris=Gradient(new Point(.28,.2),"FFFFFF","CDFFFF","6AFFF9","59DFFF");
        static readonly Brush blush=Gradient(new Point(.5,.5),"FFF997BC","7EE775B3","00EE84AA");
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
        bool motion;
        double lookX,lookY,departure;
        internal Mood Expression {get{return mood;}}
        internal Vector? FocusPoint {get;set;}
        internal double RingAngle {get{return -15+2.4*Math.Sin(.8*time)+lookX*1.6;}}
        internal double Lift {get{return Math.Sin(time*1.9)*(badge?1.55:2.35);}}
        internal double Departure {
            get{return departure;}
            set {
                double next=Math.Max(0,Math.Min(1,value));
                if(Math.Abs(departure-next)<.00001) return;
                departure=next;InvalidateVisual();
            }
        }
        internal Func<Orbi,Vector> Look {get;set;}
        internal bool Running {get{return timer.IsEnabled;}}
        internal Vector Direction {get{return new Vector(lookX,lookY);}}
        public Orbi(bool badge=false) {
            this.badge=badge;
            Width=badge?60:360;Height=badge?44:121;IsHitTestVisible=false;
            timer.Tick+=delegate {
                if(!IsVisible || !IsLoaded) {timer.Stop();return;}
                double now=System.Diagnostics.Stopwatch.GetTimestamp()/(double)System.Diagnostics.Stopwatch.Frequency;
                double dt=Math.Max(0,Math.Min(.22,now-last));last=now;
                var target=FocusPoint??(Look==null?new Vector():Look(this));
                AdvancePose(dt,target);
                var idle=badge && mood==Mood.Ready && Math.Abs(lookX-target.X)+Math.Abs(lookY-target.Y)<.025;
                // Slow down the little face between blinks and mouse movement.
                double interval=idle && !NearBlink(time)?125:40;
                if(timer.Interval.TotalMilliseconds!=interval) timer.Interval=TimeSpan.FromMilliseconds(interval);
            };
            Unloaded+=delegate {timer.Stop();};
            Loaded+=delegate {SyncClock();};
            IsVisibleChanged+=delegate {SyncClock();};
        }
        void SyncClock() {
            if(motion && IsLoaded && IsVisible) {
                if(!timer.IsEnabled) {last=System.Diagnostics.Stopwatch.GetTimestamp()/(double)System.Diagnostics.Stopwatch.Frequency;timer.Start();}
            } else {
                timer.Stop();
                if(time!=0 || lookX!=0 || lookY!=0) {time=jump=lookX=lookY=0;InvalidateVisual();}
            }
        }
        public void Set(bool full,Mood state,bool animate) {
            if(space!=full || mood!=state) {jump=time;space=full;mood=state;InvalidateVisual();}
            if(motion==animate) return;
            motion=animate;SyncClock();
        }
        internal static Vector Target(double x,double y,double range) {
            double length=Math.Sqrt(x*x+y*y+range*range);
            return length>0 && !Double.IsInfinity(length)?new Vector(x/length,y/length):new Vector();
        }
        internal void AdvancePose(double dt,Vector target) {
            time+=dt;
            double blend=1-Math.Exp(-dt*12.5);
            lookX+=(target.X-lookX)*blend;lookY+=(target.Y-lookY)*blend;
            InvalidateVisual();
        }
        static double BlinkDistance(double t) {
            double elapsed=t%13.8;
            return Math.Min(Math.Abs(elapsed-3.1),Math.Min(Math.Abs(elapsed-7.9),Math.Abs(elapsed-11.4)));
        }
        static bool NearBlink(double t) {return BlinkDistance(t)<.33;}
        internal static double Openness(double t) {
            double v=Math.Min(1,BlinkDistance(t)/.124);
            return .09+.91*v*v*(3-2*v);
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
            double t=time;
            double lift=Lift;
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
            double scale=1+(timer.IsEnabled?pulse*(badge?.022:.046):0);
            dc.PushTransform(new ScaleTransform(scale,scale));
            if(!badge && mood==Mood.Listening) {
                for(int i=0;i<12;i++) {
                    double x=(i<6?-1:1)*(83+i%6*6),v=2.3+Math.Abs(Math.Sin(7*t+i*1.3))*10;
                    dc.DrawLine(Line("89F5F8",2.5),new Point(x,-v),new Point(x,v));
                }
            }
            var angle=new RotateTransform(RingAngle);
            dc.PushOpacity(1-departure);
            dc.PushTransform(angle);
            dc.DrawEllipse(null,Line("4C5791FF",6),new Point(),64,14);
            dc.DrawEllipse(null,Line("91B6FF",3),new Point(),64,14);
            dc.Pop();dc.Pop();
            dc.DrawEllipse(space?universe:planet,Line("B3DAF8FF",1),new Point(),42.5,42.5);
            dc.DrawGeometry(Ink("4DDDFDFF"),null,Path("M-39,-11 Q-18,-43 18,-34 Q-12,-48 -31,-28 Q-37,-20 -39,-11Z"));
            dc.DrawGeometry(Ink("43301B9C"),null,Path("M-30,29 Q9,50 39,12 Q20,59 -30,29Z"));
            dc.DrawGeometry(null,Line("7748DAFC",1.3),Path("M-40,7 Q-37,34 -8,40"));
            if(!badge) {
                dc.DrawGeometry(null,Line("B8FFFFFF",2.5),Path("M-25,-29 Q-17,-36 -7,-37"));
                dc.DrawEllipse(Ink("E5FFFFFF"),null,new Point(-29,-25),1.6,1.3);
                dc.DrawGeometry(null,Line("52BF93FF",1.7),Path("M1,39 Q27,37 38,13"));
            }
            bool thinking=mood==Mood.Planning,scanning=mood==Mood.Looking,doing=mood==Mood.Acting;
            bool waiting=mood==Mood.Waiting || mood==Mood.Review;
            double dx=lookX,dy=lookY;
            if(thinking) {dx=-.62+.23*Math.Sin(t*2.35);dy=-.61;}
            else if(mood==Mood.Writing) {dx=.22*dx+.62*Math.Sin(3.2*t);dy=.57+.08*Math.Cos(t*4.1);}
            else if(scanning && !FocusPoint.HasValue) {dx=.33*dx+.64*Math.Sin(2.4*t);dy=.45*dy+.21;}
            else if(doing) {dx=.42*dx+.4;dy=.33*dy+.34;}
            else if(waiting) {dx*=.63;dy=.56*dy-.15;}
            double tilt=thinking?-7:waiting?6:doing?-4:0;
            dc.PushTransform(new TranslateTransform(dx*(badge?5.8:5.3),-5+dy*(badge?3.2:3.5)+Math.Sin(t*1.1)*.52));
            dc.PushTransform(new RotateTransform(tilt+dx*3.1+Math.Sin(t*.9)*1.45));
            dc.DrawRoundedRectangle(Ink("4C1C236F"),null,new Rect(-30,-18,60,35),17.5,17.5);
            dc.DrawRoundedRectangle(face,Line("B782EEFF",1.2),new Rect(-29.5,-18.5,59,33),16.5,16.5);
            dc.DrawGeometry(Ink("1648CFFF"),null,Path("M-26,-8 Q-24,-16 -9,-16 H12 Q25,-16 26,-9 Q-4,-6 -26,-8 Z"));
            dc.DrawGeometry(null,Line("775AD1FF",1),Path("M-23,-11 Q-17,-17 -5,-16 H9"));
            double blink=Openness(t);
            for(int i=-1;i<=1;i+=2) {
                double x=i*10.4+dx*3.35,y=-3.6+dy*2.7;
                if(thinking) y+=i*.82;
                double height=(thinking?(i<0?5.2:3.7):doing?3.65:waiting?5.6:scanning?7.2:mood==Mood.Listening?7:6.25)*blink;
                dc.DrawEllipse(shine,null,new Point(x,y),9.2,12*blink);
                if(doing || waiting || (thinking && i==1)) {
                    var brow=waiting?Line("FFDB96",2.5):Line("85F4FF",2.8);
                    dc.DrawLine(brow,new Point(x-i*3.3,y-(waiting?9:5.3)),new Point(x+i*3.5,y-(waiting?7.5:9)));
                }
                if(mood==Mood.Done) {
                    dc.PushTransform(new TranslateTransform(x,y));
                    dc.DrawGeometry(null,Line("AFFFFB",3.7),Path("M-5,2 Q0,-7 5,2"));dc.Pop();
                } else {
                    double radius=waiting?5.25:scanning?4.1:doing?4.20:badge?3.65:3.3;
                    dc.DrawRoundedRectangle(iris,null,new Rect(x-radius,y-height,radius*2,height*2),radius,Math.Min(radius,height));
                    if(blink>.5) dc.DrawEllipse(Ink("FFFFFF"),null,new Point(x-.85,y-height*.52),1.4,1.6);
                }
                dc.DrawEllipse(blush,null,new Point(i*19,4.4),4.4,2.1);
                dc.DrawEllipse(Ink("DBFFB5D9"),null,new Point(i*19,4.4),2.1,.8);
            }
            dc.PushTransform(new TranslateTransform(dx*1.6,dy*1.1));
            if(thinking) {
                for(int i=-1;i<=1;i++) {
                    double dot=1.57+.56*Math.Cos(t*6-i*1.5);
                    dc.DrawEllipse(Ink("CDFFFF"),null,new Point(i*5,5.2),dot,dot);
                }
            } else if(waiting) {
                dc.DrawEllipse(null,Line("FFE2AD",2.1),new Point(0,5.5),2.7,2.4+.42*Math.Sin(t*3));
            } else if(mood==Mood.Listening) dc.DrawEllipse(Ink("A8FFFC"),null,new Point(0,5),2.45,2.2+Math.Sin(t*9));
            else dc.DrawGeometry(null,Line("C2FFFE",2.15),Path(doing?"M-4,5 Q0,6 4,3":scanning?"M-2.7,5 H2.7":
                mood==Mood.Done?"M-5.8,3 Q0,12 5.8,3":"M-3.8,4 Q0,9 3.8,4"));
            dc.Pop();dc.Pop();dc.Pop();
            dc.PushOpacity(1-departure);
            dc.PushTransform(angle);
            dc.DrawGeometry(null,Line("55350F98",5.2),Path("M-40,13 Q0,20 40,13"));
            dc.DrawGeometry(null,new Pen(ring,3.8),Path("M-64,0 A64,14 0 0 0 64,0"));
            double roll=t*(doing?4.9:thinking?3.1:mood==Mood.Writing?2.16:scanning?1.84:waiting?.56:.88)+1.08;
            if(Math.Sin(roll)>0 || Math.Abs(Math.Cos(roll))>.67) {
                var point=new Point(64*Math.Cos(roll),14*Math.Sin(roll));
                dc.DrawEllipse(Ink("59AAFCFF"),null,point,6,6);
                dc.DrawEllipse(Ink("FFFFFF"),null,point,2.6,2.6);
            }
            dc.Pop();dc.Pop();dc.Pop();dc.Pop();dc.Pop();
            if(badge) dc.Pop();
        }
    }
}
