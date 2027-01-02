using System;
using System.Drawing;
using System.IO;
using System.Threading;

namespace Orbit {
    // Refine a hint that landed in flat padding next to one compact symbol.
    // The raw answer still governs validation. Never use a moved point as input.
    static class IconFocus {
        internal static PictureTarget Hint(byte[] png,PictureTarget raw,CancellationToken cancel) {
            if(raw==null || raw.Missing) return raw;
            cancel.ThrowIfCancellationRequested();
            using(var stream=new MemoryStream(png,false))
            using(var image=new Bitmap(stream)) return Hint(image,raw,cancel);
        }
        static int Contrast(Color a,Color b) {
            return Math.Max(Math.Abs(a.R-b.R),Math.Max(Math.Abs(a.B-b.B),Math.Abs(a.G-b.G)));
        }
        internal static PictureTarget Hint(Bitmap image,PictureTarget raw,CancellationToken cancel) {
            int x=Math.Min(image.Width-1,(int)Math.Round(image.Width*raw.X));
            int y=Math.Min(image.Height-1,(int)Math.Round(image.Height*raw.Y));
            int left=Math.Max(0,x-54),top=Math.Max(0,y-54);
            int w=Math.Min(image.Width,x+55)-left,h=Math.Min(image.Height,y+55)-top;
            if(x<5 || y<5 || x+5>=image.Width || y+5>=image.Height) return raw;
            var bg=image.GetPixel(x,y);
            for(int j=y-5;j<=y+5;j++) for(int i=x-5;i<=x+5;i++)
                if(Contrast(image.GetPixel(i,j),bg)>16) return raw;
            bool[] ink=new bool[w*h];
            for(int j=0;j<h;j++) {
                cancel.ThrowIfCancellationRequested();
                for(int i=0;i<w;i++) ink[j*w+i]=Contrast(image.GetPixel(left+i,top+j),bg)>=64;
            }
            int[] queue=new int[w*h];
            double best=Double.PositiveInfinity,second=Double.PositiveInfinity;
            var candidate=raw;
            for(int k=0;k<ink.Length;k++) {
                if(!ink[k]) continue;
                ink[k]=false;queue[0]=k;
                int count=1,minX=w,minY=h,maxX=0,maxY=0;
                for(int n=0;n<count;n++) {
                    int u=queue[n]%w,v=queue[n]/w;
                    minX=Math.Min(minX,u);minY=Math.Min(minY,v);
                    maxX=Math.Max(maxX,u);maxY=Math.Max(maxY,v);
                    for(int j=Math.Max(0,v-1);j<=Math.Min(h-1,v+1);j++)
                        for(int i=Math.Max(0,u-1);i<=Math.Min(w-1,u+1);i++) {
                            int z=j*w+i;
                            if(!ink[z]) continue;
                            ink[z]=false;queue[count++]=z;
                        }
                }
                if(count<4) continue;
                // Compare occupied rectangles, not stroke thickness. A hollow
                // or diagonal symbol has the same padding as a solid one.
                int dx=Math.Max(0,Math.Max(minX+left-x,x-left-maxX));
                int dy=Math.Max(0,Math.Max(minY+top-y,y-top-maxY));
                double d=Math.Sqrt(dx*dx+dy*dy);
                if(d>=best) {second=Math.Min(second,d);continue;}
                second=best;best=d;candidate=raw;
                int width=maxX-minX+1,height=maxY-minY+1;
                if(d>18 || minX==0 || minY==0 || maxX==w-1 || maxY==h-1 ||
                    width<10 || height<10 || width>44 || height>44 || width>2*height || height>2*width ||
                    count<width*height*.08) continue;
                double cx=left+(minX+maxX+1)*.5,cy=top+(minY+maxY+1)*.5;
                // Only correct along a row or column of controls. A diagonal
                // jump can leave an already correct target for an adjacent one.
                if(Math.Abs(cx-x)>width*.25 && Math.Abs(cy-y)>height*.25) continue;
                if((cx-x)*(cx-x)+(cy-y)*(cy-y)<=32*32)
                    candidate=PictureTarget.Center(cx/image.Width,cy/image.Height);
            }
            return second-best>=4?candidate:raw;
        }
    }
}
