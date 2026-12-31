using System;
using System.Windows;
using System.Windows.Media;

namespace Orbit {
    sealed partial class IslandScene {
        // Coordinates in the original 648 x 450 design. Texture, bevel and
        // reflections always share the same transform, including on resize.
        static readonly Geometry ribbon=CarbonShape("M -2,326 C 180,303 247,145 444,150 C 518,150 590,166 650,163 L 650,175 C 583,171 538,152 466,154 C 311,157 239,337 -2,355 Z");
        static readonly Geometry seam=CarbonShape("M -2,326 C 180,303 247,145 444,150 C 518,150 590,166 650,163");
        static readonly Geometry lip=CarbonShape("M -2,355 C 239,337 311,157 466,154 C 538,152 583,171 650,175");
        static readonly Pen silk=Stroke("#8CCAE8FE",1.8),edge=Stroke("#604F8BC4",3.4);
        static readonly Brush glimmer=Flare("#F1E2F5FF"),indigo=Flare("#8B5268D8"),cobalt=Flare("#A970BFFF");
        static readonly Brush carbonPlate=CarbonScrim();
        static Geometry CarbonShape(string path) {
            var shape=Geometry.Parse(path);shape.Freeze();return shape;
        }
        static Brush CarbonScrim() {
            var wash=new LinearGradientBrush {
                StartPoint=new Point(0,.5),EndPoint=new Point(1,.5)
            };
            wash.GradientStops.Add(new GradientStop(Artwork.ColorOf("#24040710"),0));
            wash.GradientStops.Add(new GradientStop(Artwork.ColorOf("#B0030610"),.24));
            wash.GradientStops.Add(new GradientStop(Artwork.ColorOf("#B900060E"),.40));
            wash.GradientStops.Add(new GradientStop(Artwork.ColorOf("#15020714"),.62));
            wash.GradientStops.Add(new GradientStop(Artwork.ColorOf("#40020814"),1));
            wash.Freeze();return wash;
        }
        static double Ridge(double x) {
            return 326-175/(1+Math.Exp(-(x-253)/65));
        }
        void Carbon(DrawingContext dc,double w,double h,double t) {
            double close=WindowMap.Clamp((184-h)/120,0,1);
            double speed=t*.74,drift=Math.Sin(speed);
            double zoom=1.09+.11*close+.022*Math.Cos(speed*.72);
            double scale=Math.Max(w/648,h/450)*zoom;
            double dx=(16+28*close)*drift,dy=13*Math.Sin(speed*1.22+.3)+close*12*Math.Cos(speed*.9);
            dc.PushTransform(new MatrixTransform(scale,0,0,scale,w*.5+(dx-324)*scale,h*.5+(dy-225)*scale));
            dc.DrawRectangle(scene,null,new Rect(0,0,648,450));
            // A soft cool reflection travels over the weave. A sharper sliver
            // is confined to the brushed metal, with a separate rim below it.
            double x=310+188*Math.Sin(speed*.91+.34);
            double y=Ridge(x);
            Glint(dc,cobalt,x,y+28,143,95);
            Glint(dc,indigo,590-x*.66,283+41*drift,192,155);
            dc.DrawGeometry(null,silk,seam);
            dc.DrawGeometry(null,edge,lip);
            dc.PushClip(ribbon);
            Glint(dc,glimmer,x,y,92,92);
            Glint(dc,cobalt,499-x*.61,188+54*drift,149,144);
            dc.Pop();
            dc.Pop();
        }
    }
}
