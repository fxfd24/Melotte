using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Orbit {
    // Vector artwork shared by the tour and the non-interactive task pointer.
    // A transform moves the arrow. Only the short shape change needs fresh geometry.
    sealed class RingPointer : FrameworkElement {
        // Aylbi's four-point cursor. The first point is the exact hit location
        // in screen or tour coordinates, even when the island is scaled.
        static readonly Point[] vertices={
            new Point(0,0),new Point(28,11),new Point(15.4,15.3),new Point(11.2,28)
        };
        static readonly double[] angles={-135,-12,45,102,225};
        static readonly Brush glass=Artwork.Ink("#14132C");
        static Pen Stroke(Brush color,double w) {
            var p=new Pen(color,w){LineJoin=PenLineJoin.Round,StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
            p.Freeze();return p;
        }
        // Small cached strokes keep the light local to the pointer. A blur
        // effect on a full-size tour layer would also rasterize empty space.
        static readonly Pen[] bloom={
            Stroke(Artwork.Ink("#08655BFC"),19),Stroke(Artwork.Ink("#0C655BFC"),17),
            Stroke(Artwork.Ink("#11655BFC"),15),Stroke(Artwork.Ink("#18695CFC"),13),
            Stroke(Artwork.Ink("#206D61FD"),11),Stroke(Artwork.Ink("#2B846DFF"),9.5),
            Stroke(Artwork.Ink("#368E7EFF"),8),Stroke(Artwork.Ink("#49AB98FF"),6.6),
            Stroke(Artwork.Ink("#56BAABFF"),5.4),Stroke(Artwork.Ink("#74D2C8FF"),4.3)
        };
        static readonly Pen rim=Stroke(Brushes.White,2.7);
        static readonly Pen halo=Stroke(Artwork.Ink("#4267EEFF"),5.6);
        static readonly Geometry arrow=Outline(1,1,0,1);
        static Geometry Outline(double morph,double lift,double angle,double radius) {
            if(morph==1 && arrow!=null) return arrow;
            var line=new StreamGeometry();
            double spin=angle*Math.PI/180;
            double co=Math.Cos(spin),si=Math.Sin(spin);
            using(var g=line.Open()) {
                int samples=morph==1?1:10;
                for(int i=0;i<vertices.Length;i++) {
                    var a=vertices[i];var b=vertices[(i+1)%vertices.Length];
                    for(int j=0;j<samples;j++) {
                        double u=j/(double)samples;
                        double radians=(angles[i]+u*(angles[i+1]-angles[i]))*Math.PI/180;
                        double x=(radius*(1-lift)+14*lift)*Math.Cos(radians);
                        double y=(radius*14/64*(1-lift)+13*lift)*Math.Sin(radians);
                        var pt=new Point((x*co-y*si)*(1-morph)+(a.X+u*(b.X-a.X))*morph,
                            (x*si+y*co)*(1-morph)+(a.Y+u*(b.Y-a.Y))*morph);
                        if(i==0 && j==0) g.BeginFigure(pt,true,true);else g.LineTo(pt,true,true);
                    }
                }
            }
            line.Freeze();return line;
        }
        readonly TranslateTransform shift=new TranslateTransform();
        readonly Pen edge;
        Point tip;
        double scale=1,shape;
        Geometry path;
        internal Point Tip {get{return tip;}}
        internal double Shape {get{return shape;}}
        public RingPointer(Brush color) {
            IsHitTestVisible=false;Focusable=false;RenderTransform=shift;
            var glow=new LinearGradientBrush(Artwork.ColorOf("#9BF9FF"),((SolidColorBrush)color).Color,42);
            glow.GradientStops.Add(new GradientStop(Artwork.ColorOf("#E7FFFF"),.34));
            glow.Freeze();edge=Stroke(glow,2.1);
        }
        internal static double Ease(double t) {t=Math.Max(0,Math.Min(1,t));return t*t*(3-2*t);}
        internal static Point At(Point a,Point b,double t) {
            double arc=Math.Min(Math.Min(38,(b-a).Length*.095),Math.Max(0,Math.Min(a.Y,b.Y)-14));
            return a+(b-a)*t-new Vector(0,arc*Math.Sin(Math.PI*t));
        }
        internal void Frame(Orbi actor,Point center,Point target,double phase,double size=1,double radius=26.35) {
            Point position=At(center,target,Ease((phase-.1)/.9));
            Pose(actor,center,position,phase,size,radius);
        }
        internal void Pose(Orbi actor,Point center,Point position,double phase,double size=1,double radius=26.35) {
            double release=Ease(phase/.20);
            shape=Ease((phase-.18)/.32);
            if(actor!=null) {
                actor.Departure=release;
                actor.FocusPoint=phase<=0?(Vector?)null:Orbi.Target(position.X-center.X,position.Y-center.Y,45);
            }
            tip=position;
            // Keep the centre of mass still as the ring folds, then move the
            // hot spot to the tip. Subpixel moves do not trigger layout.
            double balance=shape*(1-Ease((phase-.3)/.45));
            shift.X=tip.X-size*11*balance;shift.Y=tip.Y-size*11*balance;
            Opacity=release;
            if(phase<=0) {path=null;return;}
            if(path==arrow && shape==1 && size==scale) return;
            scale=size;
            path=Outline(shape,Ease((phase-.04)/.28),(actor==null?-15:actor.RingAngle)*(1-shape),radius);
            InvalidateVisual();
        }
        internal void Reset(Orbi actor) {
            actor.FocusPoint=null;actor.Departure=0;Opacity=0;path=null;shape=0;
        }
        protected override void OnRender(DrawingContext dc) {
            base.OnRender(dc);
            if(path==null) return;
            dc.PushTransform(new ScaleTransform(scale,scale));
            double light=Ease((shape-.28)/.72);
            if(light<1) {
                dc.PushOpacity(1-light);
                dc.DrawGeometry(null,halo,path);
                dc.DrawGeometry(null,edge,path);
                dc.Pop();
            }
            if(light>0) {
                dc.PushOpacity(light);
                foreach(var pen in bloom) dc.DrawGeometry(null,pen,path);
                dc.DrawGeometry(glass,rim,path);
                dc.Pop();
            }
            dc.Pop();
        }
    }
}
