using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace Orbit {
    sealed partial class SheetView {
        struct Vertex {
            public Point Point;
            public int Row,Col;
            public double Height;
        }
        readonly List<Vertex> surfaceNodes=new List<Vertex>();
        static readonly Pen Mesh=new Pen(Artwork.Ink("#8D101E37"),.72);
        static readonly Brush[] Heat=Palette();
        static Brush[] Palette() {
            var keys=new[]{"#373E8D","#496EDF","#27B8CF","#62E9D1","#E9E496","#FFA062"};
            var steps=new Brush[101];
            for(int i=0;i<steps.Length;i++) {
                double x=i*.01*(keys.Length-1);
                int a=Math.Min(keys.Length-2,(int)x);
                Color lo=Artwork.ColorOf(keys[a]),hi=Artwork.ColorOf(keys[a+1]);
                double f=x-a;
                var brush=new SolidColorBrush(Color.FromRgb((byte)(lo.R+(hi.R-lo.R)*f),
                    (byte)(lo.G+(hi.G-lo.G)*f),(byte)(lo.B+(hi.B-lo.B)*f)));
                brush.Freeze();steps[i]=brush;
            }
            return steps;
        }
        void SurfaceHint(Point mouse) {
            double near=18*18;
            string detail=null;
            foreach(var vertex in surfaceNodes) {
                double dist=(vertex.Point-mouse).LengthSquared;
                if(dist>=near) continue;
                near=dist;
                detail=WorkbookSource.Column(vertex.Col)+vertex.Row+"   ·   "+report.SurfaceSeries(vertex.Col-report.Left)+
                    "\n"+AgentPlan.Short(report.Label(vertex.Row-report.Top),55)+"    /    "+grid.Get(vertex.Row,vertex.Col).Value.ToString("G10",Ru);
            }
            if((string)ToolTip!=detail) ToolTip=detail;
        }
        static Point Project(double x,double y,double z) {
            return new Point(63+375*x+127*y,170+21*x-45*y-90*z);
        }
        static StreamGeometry Quad(Point a,Point b,Point c,Point d) {
            var shape=new StreamGeometry();
            using(var g=shape.Open()) {
                g.BeginFigure(a,true,true);g.LineTo(b,true,false);g.LineTo(c,true,false);g.LineTo(d,true,false);
            }
            shape.Freeze();return shape;
        }
        void DrawSurface(DrawingContext dc) {
            // Height is always measured against the complete rectangle. The preview
            // can decimate long runs, but Excel receives every input value by reference.
            surfaceNodes.Clear();
            int nx=Math.Min(64,report.Count),ny=report.Right-report.Left+1;
            double lo=Double.MaxValue,hi=Double.MinValue;
            for(int r=report.Top;r<=report.Bottom;r++) for(int c=report.Left;c<=report.Right;c++) {
                double value=grid.Get(r,c).Value;
                lo=Math.Min(lo,value);hi=Math.Max(hi,value);
            }
            Print(dc,report.PlotTitle,16,9,310,UI.White,14.4,true);
            Print(dc,lo.ToString("G5",Ru),325,12,75,soft,11.8,true,TextAlignment.Right);
            for(int i=0;i<101;i++) dc.DrawRectangle(Heat[i],null,new Rect(412+i*1.17,17,1.7,6));
            Print(dc,hi.ToString("G5",Ru),541,12,88,soft,11.8,true);
            dc.DrawGeometry(Artwork.Ink("#141F2F"),rule,Quad(Project(0,0,0),Project(0,1,0),Project(1,1,0),Project(1,0,0)));
            for(int i=0;i<=6;i++) dc.DrawLine(rule,Project(i/6d,0,0),Project(i/6d,1,0));
            for(int i=0;i<=4;i++) {
                double z=i/4d;
                dc.DrawLine(rule,Project(0,0,z),Project(0,1,z));
                dc.DrawLine(rule,Project(0,1,z),Project(1,1,z));
                if(hi>lo || i==2) Print(dc,(lo+(hi-lo)*z).ToString("G4",Ru),1,Project(0,0,z).Y-7,54,faint,11.4,false,TextAlignment.Right);
            }
            dc.DrawLine(rule,Project(0,0,0),Project(0,0,1));
            dc.DrawLine(rule,Project(0,1,0),Project(0,1,1));
            dc.DrawLine(rule,Project(1,1,0),Project(1,1,1));
            var nodes=new Vertex[nx,ny];
            for(int i=0;i<nx;i++) {
                int row=report.Top+(int)Math.Round((report.Count-1)*i/(nx-1d));
                double x=(row-report.Top)/(report.Count-1d);
                if(i==0 || i==nx-1 || i%(int)Math.Ceiling(nx/6d)==0 && i<nx-1-nx/12) {
                    var p=Project(x,0,0);
                    Print(dc,report.Label(row-report.Top),p.X-32,p.Y+6,64,faint,11,false,TextAlignment.Center);
                }
                for(int j=0;j<ny;j++) {
                    int col=report.Left+j;
                    double val=grid.Get(row,col).Value;
                    double y=j/(ny-1d),z=hi>lo?Clamp((val-lo)/(hi-lo)):.5;
                    double progress=Clamp(1.48*position-.38*x-.09*(1-y));
                    nodes[i,j]=new Vertex {Row=row,Col=col,Height=z,Point=Project(x,y,z*progress*progress*(3-2*progress))};
                }
            }
            for(int j=ny-2;j>=0;j--) for(int i=nx-2;i>=0;i--) {
                var a=nodes[i,j];var b=nodes[i,j+1];var c=nodes[i+1,j+1];var d=nodes[i+1,j];
                int index=(int)Math.Round(25*(a.Height+b.Height+c.Height+d.Height));
                var shape=Quad(a.Point,b.Point,c.Point,d.Point);
                dc.DrawGeometry(Heat[index],Mesh,shape);
            }
            for(int j=0;j<ny;j+=(int)Math.Ceiling(ny/3d)) {
                Point p=Project(1,j/(ny-1d),0);
                Print(dc,report.SurfaceSeries(j),p.X+9,p.Y-6,Math.Min(99,Width-p.X-11),soft,11,true);
            }
            foreach(var vertex in nodes) {
                surfaceNodes.Add(vertex);
                if(nx*ny<110 && position>=1) dc.DrawEllipse(Heat[(int)(vertex.Height*100)],Mesh,vertex.Point,2.4,2.4);
            }
        }
    }
}
