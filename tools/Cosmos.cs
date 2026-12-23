// Pre-rendered site backdrop. No GPU shaders or external image requests on a visitor's computer.
using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;

namespace Orbit {
    static class Cosmos {
        const int W=2240,H=1350;
        static readonly double[] tile=new double[1024*1024];
        static double Mix(double x,double y,double t){return x+(y-x)*t;}
        static double At(int x,int y){return tile[(x&1023)+(y&1023)*1024];}
        static double Noise(double x,double y) {
            int u=(int)Math.Floor(x),v=(int)Math.Floor(y);
            x-=u;y-=v;x=x*x*(3-2*x);y=y*y*(3-2*y);
            return Mix(Mix(At(u,v),At(u+1,v),x),Mix(At(u,v+1),At(u+1,v+1),x),y);
        }
        static double Fog(double x,double y,int octaves) {
            double t=0,k=.53;
            for(int i=0;i<octaves;i++){
                t+=k*Noise(x,y);k*=.53;
                double n=1.77*x+1.04*y+51;
                y=1.77*y-1.04*x+16;x=n;
            }
            return t;
        }
        static byte Byte(double n){return (byte)Math.Max(0,Math.Min(255,n));}
        static double Glow(double x){return Math.Exp(-Math.Max(0,x));}
        static double Sq(double x){return x*x;}
        [STAThread] public static void Main() {
            var random=new Random(771);
            foreach(var pair in new[]{Tuple.Create("logo",Artwork.Logo(256,false)),Tuple.Create("alpine",Artwork.Night())}) {
                var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(pair.Item2));
                using(var output=File.Create("site/static/"+pair.Item1+".png")) png.Save(output);
            }
            for(int i=0;i<tile.Length;i++) tile[i]=random.NextDouble();
            byte[] data=new byte[W*H*3];
            Parallel.For(0,H,j=>{
                for(int i=0;i<W;i++) {
                    int k=3*(i+j*W);
                    double x=(double)i/W,y=(double)j/H;
                    double a=x*1.659-1.69,b=y-1.95;
                    double dist=Math.Sqrt(a*a+b*b)-1.29;
                    double n=Fog(x*5,y*6,7),n2=Fog(x*9+n,y*12+n,6);
                    double nebula=Sq(n2)*Glow(2*Sq((y-.7+x*.45+.45*(n-.5))/.4)+Sq((x-.62)/.48));
                    double side=Glow(4*Sq(x-.88)+Sq(dist/.52));
                    double lavender=Glow(Sq((x-.46)/.34));
                    double daylight=Glow(Sq((x-.74)/.26));
                    double haze=Glow(Math.Abs(dist)*7)*(1+n2*.55)*(.28+.72*daylight);
                    double rim=Glow(Math.Abs(dist)*72)*(.3+.7*daylight);
                    double core=Glow(Math.Abs(dist)*660)*(.22+.78*daylight);
                    double red=6+nebula*50+side*7;
                    double green=10+nebula*93+side*28;
                    double blue=22+nebula*204+side*53;
                    if(dist<0) {
                        double arc=Math.Atan2(a,-b);
                        double depth=Math.Sqrt(-dist);
                        double f=Fog(arc*12+12,n*1.8+depth*14,8);
                        double clouds=Fog(arc*55+3*f,depth*39+5*f,7);
                        double texture=Glow(-14*dist)*Math.Pow(Math.Max(0,(f+clouds-.5)),2);
                        red=6+texture*40;green=11+texture*91;blue=22+texture*158;
                        haze*=.48;rim*=.74;
                    }
                    double grain=(At(i,j)-.5)*5;
                    data[k+2]=Byte(red+haze*(15+42*lavender)+rim*42+core*218+grain);
                    data[k+1]=Byte(green+haze*(70-32*lavender)+rim*119+core*202+grain);
                    data[k]=Byte(blue+haze*142+rim*192+core*237+grain);
                }
            });
            using(var bmp=new Bitmap(W,H,PixelFormat.Format24bppRgb)){
                var bits=bmp.LockBits(new Rectangle(0,0,W,H),ImageLockMode.WriteOnly,bmp.PixelFormat);
                Marshal.Copy(data,0,bits.Scan0,data.Length);bmp.UnlockBits(bits);
                using(var g=Graphics.FromImage(bmp)) {
                    g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    for(int i=0;i<4100;i++){
                        float x=(float)random.NextDouble()*W,y=(float)random.NextDouble()*H;
                        if(Sq(x/H-1.69)+Sq(y/H-1.95)<1.70) continue;
                        float size=(float)(.45+Math.Pow(random.NextDouble(),4)*2.1);
                        using(var ink=new SolidBrush(Color.FromArgb((int)(size*81),195,228,255)))
                            g.FillEllipse(ink,x,y,size,size);
                        if(size>2.42) using(var ink=new SolidBrush(Color.FromArgb(22,114,186,255)))
                            g.FillEllipse(ink,x-3,y-3,size+6,size+6);
                    }
                }
                bmp.Save("build/cosmos.png",ImageFormat.Png);
            }
        }
    }
}
