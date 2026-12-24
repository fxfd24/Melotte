using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Globalization;

namespace Orbit
{
    static class Artwork
    {
        public static Color ColorOf(string hex) { return (Color)ColorConverter.ConvertFromString(hex); }
        public static SolidColorBrush Ink(string hex)
        {
            var b = new SolidColorBrush(ColorOf(hex)); b.Freeze(); return b;
        }

        static LinearGradientBrush Fade(string from, string to, double angle)
        {
            return new LinearGradientBrush(ColorOf(from), ColorOf(to), angle);
        }

        static BitmapSource Draw(int width, int height, Action<DrawingContext> paint)
        {
            var v = new DrawingVisual();
            using (var c = v.RenderOpen()) paint(c);
            var b = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            b.Render(v);
            b.Freeze();
            return b;
        }

        public static BitmapSource Logo(int size, bool tile)
        {
            return Draw(size,size,delegate(DrawingContext c) {
                c.PushTransform(new ScaleTransform(size / 100.0, size / 100.0));
                if (tile) {
                    c.DrawRoundedRectangle(Fade("#202736","#070B13",70), new Pen(Ink("#323A4A"),1),
                        new Rect(1,1,98,98),24,24);
                    c.PushTransform(new ScaleTransform(.9,.9,50,50));
                }
                c.PushTransform(new RotateTransform(-32,50,50));
                c.DrawEllipse(null,new Pen(Ink("#66B7FF"),6),new Point(50,50),51,15);
                var planet = Fade("#C4FFF4","#6760F7",87);
                planet.GradientStops.Add(new GradientStop(ColorOf("#59DEEE"),.42));
                planet.GradientStops.Add(new GradientStop(ColorOf("#4983F8"),.72));
                c.DrawEllipse(planet,null,new Point(50,50),34,34);
                var arc = Geometry.Parse("M -1,50 A 51,15 0 0 0 101,50");
                c.DrawGeometry(null,new Pen(Ink("#63212C72"),10),arc);
                c.DrawGeometry(null,new Pen(Fade("#67CBFF","#E1FFFD",10),6),arc);
                c.Pop();
                if (tile) c.Pop();
                c.Pop();
            });
        }

        // A hand-drawn alpine night scene. Draw once at 3x, then share the bitmap.
        public static BitmapSource Night(int scale=3)
        {
            return Draw(360*scale,130*scale,delegate(DrawingContext c) {
                c.PushTransform(new ScaleTransform(scale,scale));
                var sky = Fade("#081429","#3876AB",90);
                sky.GradientStops.Add(new GradientStop(ColorOf("#16325F"),.29));
                sky.GradientStops.Add(new GradientStop(ColorOf("#58B8D7"),.65));
                c.DrawRectangle(sky,null,new Rect(0,0,360,130));
                var rng = new Random(91);
                for (int i=0;i<125;i++) {
                    double x=rng.NextDouble()*360, y=rng.NextDouble()*68;
                    double r=.14+rng.NextDouble()*.55;
                    c.DrawEllipse(Ink(i%3==0?"#D5EEF9FF":"#80E7FDFF"),null,new Point(x,y),r,r);
                }
                c.DrawLine(new Pen(Fade("#00ACDCFF","#D1CCEEFF",160),.8),new Point(250,4),new Point(210,24));
                var moon = new Point(237,51);
                c.DrawEllipse(new RadialGradientBrush(ColorOf("#A1C9FFFA"),ColorOf("#00A2FBFF")),null,moon,60,60);
                c.DrawEllipse(Fade("#ECFFFB","#86E6FF",70),null,moon,21,21);
                c.DrawGeometry(Fade("#3D7AA4","#285982",95),null,Geometry.Parse(
                    "M0 70L112 39 150 66 172 56 186 63 200 59 206 62 224 54 237 62 244 60 256 64 277 52 288 54 323 34 360 44V101H0Z"));
                c.DrawGeometry(Fade("#1C4268","#5483A8",70),null,Geometry.Parse(
                    "M0 75L102 52 141 69 168 48 183 56 190 56 212 70 219 68 247 83 293 70 333 53 360 64V100H0Z"));
                c.DrawGeometry(Ink("#73A1DEEB"),null,Geometry.Parse("M151 61L168 48 189 59 173 54 175 58 166 53Z"));
                c.DrawGeometry(Fade("#214269","#132D56",90),null,Geometry.Parse(
                    "M0 63L108 38 135 59 149 65 153 64 188 78 205 79 224 88 261 88 275 80 291 78 325 53 343 59 360 50V100H0Z"));
                c.DrawRectangle(Fade("#5593BA","#112950",90),null,new Rect(0,91,360,39));
                for (int i=0;i<84;i++) {
                    double t=rng.NextDouble(), x=237+(rng.NextDouble()-.5)*(12+t*54);
                    c.DrawLine(new Pen(Ink(i%2==0?"#829BF6FE":"#43CCF5FA"),.35+t*.5),
                        new Point(x,91+t*39),new Point(x+rng.NextDouble()*13,91+t*39));
                }
                var front=Ink("#0B203E");
                c.DrawGeometry(front,null,Geometry.Parse("M0 69L90 52 138 77 165 82 182 91 205 96 215 100 0 111Z M360 59L306 73 286 89 265 94 360 101Z"));
                var fir=Geometry.Parse("M0 0L-1.6 7 -1 7 -3 13 -2 13 -4 18 -1 18 0 21 1 18 4 18 2 13 3 13 1 7 1.6 7Z");
                for (int i=0;i<88;i++) {
                    double x=110+rng.NextDouble()*250, dx=Math.Abs(x-237);
                    if (dx<45) continue;
                    double s=dx/115*(.35+rng.NextDouble()*.9);
                    c.PushTransform(new TranslateTransform(x,103-(dx-40)*.31-18*s));
                    c.PushTransform(new ScaleTransform(s,s));
                    c.DrawGeometry(front,null,fir);
                    c.Pop();c.Pop();
                }
                c.DrawGeometry(Ink("#081327"),null,Geometry.Parse("M0 65L91 61 113 78 168 100 199 106 233 130H0Z M360 75L309 93 284 106 256 112 239 130H360Z"));
                var shade=Fade("#F1091427","#00091A31",0);
                shade.GradientStops.Add(new GradientStop(ColorOf("#BC091429"),.36));
                shade.GradientStops.Add(new GradientStop(ColorOf("#07091B32"),.64));
                c.DrawRectangle(shade,null,new Rect(0,0,360,130));
                c.Pop();
            });
        }
    }
}
