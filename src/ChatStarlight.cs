using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Orbit {
    // Coordinates are in shared/chat-sky.svg units. The same stars stay put
    // throughout the shot, including when the chat resizes or motion stops.
    sealed class ChatStarlight:Image {
        internal ChatStarlight() {Stretch=Stretch.Fill;}
        static readonly Point[] route={
            new Point(22,51),new Point(59,65),new Point(93,47),new Point(112,57),
            new Point(142,82),new Point(154,36),new Point(179,65),new Point(205,30),new Point(220,82),
            new Point(245,51),new Point(275,58),new Point(302,40),new Point(337,56)
        };
        static readonly Point[] satellites={
            new Point(81,86),new Point(129,29),new Point(259,28),new Point(291,82)
        };
        static readonly int[] joins={1,3,3,5,9,11,10,-1};
        internal static readonly BitmapSource Lens=Decode("StarLens");
        static readonly BitmapSource Veil=Decode("StarVeil");
        static BitmapSource Decode(string name) {
            using(var stream=Embedded.Open(name)) {
                var image=BitmapFrame.Create(stream,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
                image.Freeze();return image;
            }
        }
        // Render a point spread function through the same pupil at every
        // magnitude. Small distant sources merge into a single pixel.
        internal static void Flare(DrawingContext dc,Point p,double r) {
            if(r<.6) return;
            dc.DrawImage(Lens,new Rect(p.X-r,p.Y-r,2*r,2*r));
        }
        static Pen Ray(string hex,double w) {
            var p=new Pen(Artwork.Ink(hex),w){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
            p.Freeze();return p;
        }
        static Brush Pool(string color) {
            var c=Artwork.ColorOf(color);
            var b=new RadialGradientBrush();
            foreach(double x in new[]{0,.13,.36,.69,1}) {
                var tint=c;
                tint.A=(byte)(c.A*Math.Pow(1-x,2.8));
                b.GradientStops.Add(new GradientStop(tint,x));
            }
            b.Freeze();return b;
        }
        static readonly Pen[] rim={Ray("#81348DBA",.66),Ray("#7A4F73C8",.66),Ray("#786A54C1",.66),
            Ray("#535ED8F6",.7),Ray("#516CAAFF",.7),Ray("#57B69DFF",.7)};
        static readonly Pen[] ray={Ray("#0C91AA",1.02),Ray("#3276D2",1.02),Ray("#805BCA",1.02),
            Ray("#67E6F7",1.02),Ray("#7EBCFF",1.02),Ray("#BA99FF",1.02)};
        static readonly Pen[] mist={Ray("#247BD3F1",5),Ray("#237899FF",5),Ray("#249587FF",5)};
        static readonly Pen tracer=Ray("#FEFFFFFF",.85);
        static readonly Brush[] glass={Pool("#CD03B4DC"),Pool("#D84585FA"),Pool("#DE8652F4")};
        static readonly Brush[] bloom={Pool("#F6B7FFFF"),Pool("#F696E3FF"),Pool("#FFDDC9FF")};
        static readonly Brush white=Artwork.Ink("#FAFFFF");
        static readonly Brush cold=Artwork.Ink("#A3EEFF");
        static readonly Brush lavender=Artwork.Ink("#C7BCFF");
        static readonly double[] distance=Arc();
        static double[] Arc() {
            double[] d=new double[route.Length];
            for(int i=1;i<d.Length;i++) d[i]=d[i-1]+(route[i]-route[i-1]).Length;
            return d;
        }
        static double Clamp(double x) {return Math.Max(0,Math.Min(1,x));}
        static double Smooth(double x) {x=Clamp(x);return x*x*(3-2*x);}
        static readonly DrawingGroup[] fields={Dust(17),Dust(915)};
        static DrawingGroup Dust(int seed) {
            var cluster=new DrawingGroup();
            var rng=new Random(seed);
            using(var art=cluster.Open()) {
                for(int i=0;i<207;i++) {
                    double x=14+332*rng.NextDouble();
                    double y=58+9*Math.Cos(.036*x)+(rng.NextDouble()+rng.NextDouble()-1)*47;
                    double size=.19+.55*Math.Pow(rng.NextDouble(),5);
                    var center=new Point(x,y);
                    art.DrawEllipse(i%13==0?white:i%5==0?lavender:cold,null,center,size,size);
                    if(i%29==0) Flare(art,center,4+i%6);
                }
            }
            cluster.Freeze();return cluster;
        }
        double epoch,phase;
        bool focus;
        readonly bool day=UI.Day;
        internal bool Moving {get{return epoch>0;}}
        internal bool Arriving {get{return Moving && phase<2.45;}}
        internal void Run(double now,bool over) {
            if(now<=0 || !IsVisible) {epoch=0;Frame(0,false);return;}
            if(epoch==0) epoch=now;
            Frame(.001+now-epoch,over);
        }
        internal void Frame(double time,bool over=false) {
            if(time==phase && over==focus) return;
            phase=time;focus=over;InvalidateVisual();
        }
        // The cue traverses the actual polyline at constant spatial speed. At
        // rest only a faint glint crosses the completed mark every few seconds.
        protected override void OnRender(DrawingContext dc) {
            if(ActualWidth<=0 || ActualHeight<=0) return;
            dc.PushTransform(new ScaleTransform(ActualWidth/360,ActualHeight/112));
            double t=phase;
            bool still=t==0,arrival=t<2.45 && !still;
            double length=distance[distance.Length-1];
            double front=still?length+180:arrival?t*246-12:((t-2.45)%10.5-5)*154;
            double power=still?0:arrival?1:.42;
            int palette=day?0:3;
            double wave=still?0:Math.Sin(t*1.14);
            dc.PushOpacity(day?.33:.5);
            dc.DrawImage(Veil,new Rect(2.5*wave,.75*wave,360,112));
            dc.Pop();
            dc.PushOpacity(day?.17:.29);
            dc.DrawEllipse(glass[0],null,new Point(146+wave*3,48),96,47);
            dc.DrawEllipse(glass[2],null,new Point(209-wave*3,42),90,46);
            dc.Pop();
            for(int i=0;i<2;i++) {
                dc.PushOpacity((day?.52:.62)*(i==0?.59:1));
                dc.PushTransform(new TranslateTransform((i==0?1.4:-4.2)*wave,i*wave*2));
                dc.DrawDrawing(fields[i]);dc.Pop();dc.Pop();
            }
            for(int i=0;i<36;i++) {
                double x=35+(i*193.1+i*i*1.747)%290,y=17+(i*41.579+i*i*.783)%78;
                double twinkle=still?.48:.5+.5*Math.Cos(i*7.13+t*(1+i%6*.27));
                var point=new Point(x,y);
                double r=.28+.52*twinkle;
                dc.DrawEllipse(rim[palette+(i%3)].Brush,null,point,r,r);
                if(i%7==3) Flare(dc,point,2.1+5.6*twinkle);
            }
            for(int i=0;i<satellites.Length;i++) {
                var p=satellites[i];var pen=rim[(i<2?0:2)+palette];
                dc.DrawLine(pen,p,route[joins[2*i]]);
                dc.DrawLine(pen,p,joins[2*i+1]<0?new Point(322,73):route[joins[2*i+1]]);
                dc.DrawEllipse(pen.Brush,null,p,.83,.83);
                Flare(dc,p,8+i*1.6);
            }
            for(int i=1;i<route.Length;i++) {
                var a=route[i-1];var b=route[i];
                int ink=i<6?0:i>7?2:1;
                bool core=i>=5 && i<=8;
                double span=distance[i]-distance[i-1];
                double start=(front-distance[i-1])/span;
                double lit=arrival?Clamp(start):1;
                dc.DrawLine(rim[palette+ink],a,b);
                if(core && lit>0) {
                    var end=a+(b-a)*lit;
                    dc.DrawLine(mist[ink],a,end);
                    dc.DrawLine(ray[palette+ink],a,end);
                }
                if(power<=0 || start<=0 || start>1+57/span) continue;
                var head=a+(b-a)*Clamp(start);
                for(int j=2;j>=0;j--) {
                    var tail=a+(b-a)*Clamp(start-(13+22*j)/span);
                    dc.PushOpacity(power*(j==0?.85:.32));
                    dc.DrawLine(j==0?tracer:mist[ink],tail,head);dc.Pop();
                }
                if(start<=1) {
                    dc.DrawEllipse(bloom[ink],null,head,17*power,13*power);
                    Flare(dc,head,20*power);
                }
            }
            for(int i=1;i<route.Length-1;i++) {
                Point p=route[i];
                bool core=i>=4 && i<=8;
                int ink=i<6?0:i>6?2:1;
                double flash=power*Clamp(1-Math.Abs(front-distance[i])/62);
                double live=arrival?Smooth((front-distance[i]+35)/35):1;
                double wind=still?0:Math.Sin(t*1.76+i*2.53);
                double size=(i==7?37:i==5?29:core?19:10+i%4)*(1+.045*wind+.27*flash+(focus?.1:0));
                if(live<1) dc.PushOpacity(.21+.79*live);
                // Colour in the gas around a hot, white point. No outline on
                // the star itself. Only the two brightest sources resolve spikes.
                double glow=size*(day?.85:.88);
                dc.PushOpacity(core?day?.6:.52:.37);
                dc.DrawEllipse(glass[ink],null,p,glow,glow*.76);
                dc.Pop();
                if(core) {
                    if(day) {
                        dc.DrawEllipse(glass[ink],null,p,size*.51,size*.39);
                        dc.DrawEllipse(glass[ink],null,p,size*.19,size*.26);
                    }
                    dc.PushOpacity(day?.54:.36);
                    dc.DrawEllipse(bloom[ink],null,p,size*1.47,size*.17);dc.Pop();
                }
                Flare(dc,p,size);
                double hot=size*(core?.052:.042);
                dc.DrawEllipse(white,null,p,hot,hot);
                // Resolve only the close companion of a bright source. Keep
                // the spike geometry fixed and the two intensities independent.
                if(i==5 || i==7) {
                    Point companion=new Point(p.X+(i==5?6.4:-8.1),p.Y+(i==5?-2.1:3.5));
                    double satellite=6.2+.56*wind;
                    Flare(dc,companion,satellite);
                    dc.DrawEllipse(day?rim[ink].Brush:white,null,companion,.45,.45);
                }
                if(live<1) dc.Pop();
            }
            dc.Pop();
        }
    }
}
