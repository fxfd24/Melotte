using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Orbit {
    // Deterministic offline illustration. Geometry is built only on changes and
    // flattened once. No WebView, network, disk writes or image model required.
    sealed class ThemePainter {
        const int W=864,H=600;
        readonly ThemeRecipe recipe;
        uint state;
        DrawingContext g;
        double Rand() {state=unchecked(1664525u*state+1013904223u);return state/4294967296.0;}
        ThemePainter(ThemeRecipe value) {recipe=value;state=unchecked((uint)value.Seed+34497u);}
        static byte Byte(double value) {return (byte)Math.Min(255,Math.Max(0,Math.Round(value)));}
        static Color Mix(Color a,Color b,double p) {
            return Color.FromRgb(Byte(a.R+(b.R-a.R)*p),Byte(a.G+(b.G-a.G)*p),Byte(a.B+(b.B-a.B)*p));
        }
        static Color Tint(int hue,double brightness,double saturation) {
            double angle=Math.PI*hue/18;
            return Color.FromRgb(Byte(brightness+saturation*Math.Cos(angle)),Byte(brightness+saturation*Math.Cos(angle-2.094395)),Byte(brightness+saturation*Math.Cos(angle+2.094395)));
        }
        static Brush Paint(Color c) {var ink=new SolidColorBrush(c);ink.Freeze();return ink;}
        static Color Alpha(Color c,int a) {c.A=(byte)a;return c;}
        static Brush Gradient(Color a,Color b) {var ink=new LinearGradientBrush(a,b,90);ink.Freeze();return ink;}
        void Halo(double x,double y,double rad,Color c) {
            g.DrawEllipse(new RadialGradientBrush(c,Alpha(c,0)),null,new Point(x,y),rad,rad);
        }
        void Rect(double x,double y,double w,double h,Brush b) {g.DrawRectangle(b,null,new Rect(x,y,w,h));}
        void Leaf(double x,double y,double height,Brush color) {
            var path=new StreamGeometry();
            using(var d=path.Open()) {
                d.BeginFigure(new Point(x,y-height),true,true);
                for(int i=0;i<3;i++) {
                    d.LineTo(new Point(x+height*(.10+.046*i),y-height*(.48-.24*i)),false,false);
                    if(i<2) d.LineTo(new Point(x+height*.043,y-height*(.54-.24*i)),false,false);
                }
                for(int i=2;i>=0;i--) {
                    d.LineTo(new Point(x-height*(.10+.046*i),y-height*(.48-.24*i)),false,false);
                    if(i>0) d.LineTo(new Point(x-height*.043,y-height*(.54-.24*i)),false,false);
                }
            }
            path.Freeze();g.DrawGeometry(color,null,path);
        }
        // Independent detail stream keeps the skyline fixed while the light
        // changes. No full-frame shader or bitmap filter runs in the clock.
        void Wisps(double sun,double level,Color snow,Color shade) {
            uint saved=state;
            for(int i=0;i<46;i++) {
                double x=Rand()*W,y=level-118+Rand()*182,w=25+Rand()*204,h=1+Rand()*9;
                Color c=Alpha(i%5==0?shade:snow,i%5==0?25:31);
                g.DrawEllipse(new RadialGradientBrush(c,Alpha(c,0)),null,new Point(x,y),w,h);
            }
            g.DrawEllipse(new RadialGradientBrush(Alpha(snow,129),Alpha(snow,0)),null,new Point(sun,level),219,9);
            for(int i=0;i<14;i++) {
                double x=Rand()*W,y=Rand()*level;
                if(Math.Abs(x-sun)>146) ChatStarlight.Flare(g,new Point(x,y),6+12*Rand());
            }
            state=saved;
        }
        void Slopes(Point[] ridge,int layer,double sun,Color snow,Color shade) {
            uint saved=state;
            var ash=Paint(Alpha(shade,34+layer*5));
            var ice=Paint(Alpha(snow,75-layer*10));
            var glow=new Pen(Paint(Alpha(snow,76-layer*9)),1.1);
            for(int i=1;i<ridge.Length;i++) {
                var a=ridge[i-1];var b=ridge[i];
                double wind=a.X<sun?-1:1;
                bool light=(b.Y-a.Y)*wind<0;
                double span=6+Rand()*52,offset=wind*(13+Rand()*21);
                if(light) g.DrawLine(glow,a,b);
                if((i+layer)%2==1) continue;
                var face=new StreamGeometry();
                using(var p=face.Open()) {
                    p.BeginFigure(a,true,true);
                    p.LineTo(b,false,false);
                    p.LineTo(new Point(b.X+offset*.52,b.Y+span*.46),false,false);
                    p.LineTo(new Point(b.X+offset,b.Y+span),false,false);
                    p.LineTo(new Point(a.X+offset*.3,a.Y+span*.35),false,false);
                }
                face.Freeze();g.DrawGeometry(light?ice:ash,null,face);
            }
            state=saved;
        }
        void Draw(Brush original) {
            var r=recipe;
            bool light=r.Light;
            Color a=Tint(r.First,light?187:84,light?53:87);
            Color b=Tint(r.Second,light?201:144,light?54:105);
            Color baseInk=light?Color.FromRgb(62,85,122):Color.FromRgb(6,10,29);
            Color snow=Color.FromRgb(255,251,233);
            double sun=220+Rand()*426,level=139+Rand()*140,radius=47+Rand()*94;
            if(r.Kind==6) {
                Rect(0,0,W,H,original);
                Rect(0,0,W,H,Gradient(Alpha(a,92),Alpha(b,48)));
                Halo(sun,level,radius*2,Alpha(b,85));
                return;
            }
            Rect(0,0,W,H,Gradient(light?Mix(a,snow,.27):Mix(baseInk,a,.46),b));
            Halo(sun,level,radius*2.51,Alpha(Mix(b,snow,.48),172));
            var speck=Paint(Alpha(snow,141));
            for(int i=0;i<182;i++) {
                double x=Rand()*W,y=Rand()*H,sz=.3+Rand()*1.26;
                g.DrawEllipse(speck,null,new Point(x,y),sz,sz);
            }
            if(r.Kind!=3) {
                var center=new Point(sun,level);
                if(r.Kind==2) {
                    var pen=new Pen(Paint(Alpha(snow,136)),1.6);
                    g.PushTransform(new RotateTransform(-23,sun,level));
                    for(int i=0;i<12;i++) g.DrawEllipse(null,pen,center,radius*1.53+i*3,31+i*.7);
                    g.Pop();
                    g.DrawEllipse(new RadialGradientBrush(Mix(a,b,.29),baseInk){GradientOrigin=new Point(.24,.16),Center=new Point(.32,.34),RadiusX=.63,RadiusY=.63},new Pen(Paint(snow),2),center,radius,radius);
                    g.PushTransform(new RotateTransform(-23,sun,level));
                    var ring=new Pen(Paint(Alpha(snow,187)),1.8);
                    for(int i=0;i<11;i++) {
                        var path=new StreamGeometry();double side=radius*1.53+3*i;
                        using(var arc=path.Open()) {
                            arc.BeginFigure(new Point(sun-side,level),false,false);
                            arc.ArcTo(new Point(sun+side,level),new Size(side,31+.7*i),0,false,SweepDirection.Counterclockwise,true,false);
                        }
                        path.Freeze();g.DrawGeometry(null,ring,path);
                    }
                    g.Pop();
                } else g.DrawEllipse(Gradient(snow,Mix(b,snow,.37)),null,center,radius,radius);
                Wisps(sun,level,snow,baseInk);
            }
            int layers=r.Kind==3?9:6;
            for(int j=0;j<layers;j++) {
                double position=(double)j/layers,dx=Rand()*7,wide=80+113*Rand(),noise=0;
                Color rock=Mix(b,baseInk,.20+.87*position);
                Color edge=Mix(a,rock,light?.62:.76);
                if(r.Kind==1) {
                    var block=Paint(rock);var lamp=Paint(Alpha(snow,139));
                    for(double x=-30;x<W;) {
                        double bw=16+Rand()*83,y=243+j*58-Rand()*144+56*Math.Sin(x/159+dx);
                        Rect(x,y,bw,H-y,block);Rect(x+bw*.62,y-19,2,20,block);
                        for(double col=x+5;col<x+bw-4;col+=8)
                            for(double at=y+9;at<Math.Min(H,y+113);at+=11)if(Rand()>.47) Rect(col,at,4,4,lamp);
                        x+=bw;
                    }
                    continue;
                }
                double top=r.Kind==2?411:r.Kind==3?188:273;
                var field=new StreamGeometry();
                var contour=r.Kind==0?new Point[218]:null;
                var trees=Paint(rock);
                using(var p=field.Open()) {
                    p.BeginFigure(new Point(-2,H+2),true,true);
                    for(int x=-2;x<=W+4;x+=4) {
                        double jitter=Rand()-.5;
                        noise=noise*.952+jitter*(r.Kind==3||r.Kind==4?0:10);
                        double y=top+position*(H-top+26)+Math.Sin(x/wide+dx)*(r.Kind==3?96:43)+21*Math.Cos(x/(wide*.52)+dx)+noise;
                        if(contour!=null) {
                            y+=9*Math.Sin(.061*x+dx)+6*Math.Cos(.107*x+3*dx);
                            contour[(x+2)/4]=new Point(x,y);
                        }
                        p.LineTo(new Point(x,y),true,false);
                        if(r.Kind==5 && j>1 && Rand()>.53) Leaf(x,y+10,15+Rand()*(j*19),trees);
                    }
                    p.LineTo(new Point(W+3,H+2),false,false);
                }
                field.Freeze();
                var border=new Pen(Paint(Alpha(snow,r.Kind==3?152:72)),r.Kind==3?2:1);
                g.DrawGeometry(Gradient(r.Kind==4?Mix(rock,snow,.31):rock,edge),border,field);
                if(contour!=null) Slopes(contour,j,sun,snow,baseInk);
                if(r.Kind==0 || r.Kind==5) {
                    var fog=new RadialGradientBrush(Alpha(Mix(snow,b,.35),62-j*8),Alpha(snow,0));
                    g.DrawEllipse(fog,null,new Point(sun,top+position*(H-top)+31),581,45);
                }
            }
        }
        // Same public imprint as themes/mark.js. Number 15 is the local
        // renderer, identical on every device. It never contains prompt text.
        static BitmapSource Imprint(BitmapSource frame) {
            var data=new byte[W*H*4];frame.CopyPixels(data,W*4,0);
            uint key=unchecked((0x31c385b5u*16u)^0x4d454c31u),grain=22041915;
            for(int y=0;y<H;y+=12) for(int x=0;x<W;x+=12) {
                key^=key<<13;key^=key>>17;key^=key<<5;
                int s=(key&0x80000000u)==0?1:-1;
                for(int j=0;j<12;j++) for(int i=0;i<12;i++) {
                    int at=((y+j)*W+x+i)*4,delta=(i<6)==(j<6)?s:-s;
                    grain=unchecked(grain*1664525u+1013904223u);
                    delta+=(int)(grain>>29)-(int)((grain>>21)&7);
                    for(int k=at;k<at+3;k++) data[k]=(byte)Math.Max(0,Math.Min(255,data[k]+delta));
                }
            }
            return BitmapSource.Create(W,H,96,96,PixelFormats.Pbgra32,null,data,W*4);
        }
        internal static ImageBrush Create(ThemeRecipe recipe,ImageBrush original) {
            var artist=new ThemePainter(recipe);
            var image=new DrawingVisual();
            using(var dc=image.RenderOpen()) {artist.g=dc;artist.Draw(original);}
            var frame=new RenderTargetBitmap(W,H,96,96,PixelFormats.Pbgra32);
            frame.Render(image);
            var material=new ImageBrush(Imprint(frame)){Stretch=Stretch.UniformToFill};
            material.Freeze();return material;
        }
    }
}
