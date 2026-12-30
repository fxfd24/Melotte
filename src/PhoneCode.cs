using System;
using System.Text;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Orbit {
    // QR Model 2, version 6, error correction M. One ASCII byte segment
    // fits a direct or relayed URL with a session key. No network renderer.
    static class PhoneCode {
        const int Side=41, Data=108, Blocks=4, Length=Data/Blocks, Parity=16;
        static int Product(int a,int b) {
            int value=0;
            for(;b!=0;b>>=1) {
                if((b&1)!=0) value^=a;
                a=(a<<1)^((a&128)!=0?0x11d:0);
            }
            return value;
        }
        static byte[] Block(byte[] data,int start) {
            var polynomial=new int[Parity+1];
            polynomial[0]=1;
            for(int i=0,root=1;i<Parity;i++,root=Product(root,2))
                for(int j=i+1;j>0;j--) polynomial[j]^=Product(polynomial[j-1],root);
            var work=new byte[Length+Parity];
            Array.Copy(data,start,work,0,Length);
            for(int i=0;i<Length;i++) {
                int scale=work[i];
                for(int j=0;j<=Parity;j++) work[i+j]^=(byte)Product(scale,polynomial[j]);
            }
            Array.Copy(data,start,work,0,Length);
            return work;
        }
        static byte[] Payload(string url) {
            if(String.IsNullOrEmpty(url) || url.Length>106) throw new ArgumentException("QR length");
            foreach(char c in url) if(c<33 || c>126) throw new ArgumentException("QR byte");
            var bytes=Encoding.ASCII.GetBytes(url);
            var data=new byte[Data];
            data[0]=(byte)(0x40|(bytes.Length>>4));data[1]=(byte)(bytes.Length<<4);
            for(int i=0;i<bytes.Length;i++) {
                data[i+1]|=(byte)(bytes[i]>>4);
                data[i+2]=(byte)(bytes[i]<<4);
            }
            for(int i=bytes.Length+2;i<Data;i++) data[i]=(byte)(((i-bytes.Length)%2==0)?236:17);
            var result=new byte[Data+Parity*Blocks];
            for(int n=0;n<Blocks;n++) {
                var block=Block(data,n*Length);
                for(int i=0;i<block.Length;i++) result[i*Blocks+n]=block[i];
            }
            return result;
        }
        static bool Mask(int n,int x,int y) {
            int p=x*y;
            switch(n) {
                case 0: return (x+y)%2==0;
                case 1: return y%2==0;
                case 2: return x%3==0;
                case 3: return (x+y)%3==0;
                case 4: return (y/2+x/3)%2==0;
                case 5: return p%2+p%3==0;
                case 6: return (p%2+p%3)%2==0;
                default:return ((x+y)%2+p%3)%2==0;
            }
        }
        static bool[,] Encode(byte[] stream,int mask) {
            var mark=new bool[Side,Side];
            var fixedCell=new bool[Side,Side];
            Action<int,int,bool> set=delegate(int x,int y,bool v) {
                if(x>=0 && y>=0 && x<Side && y<Side) {mark[x,y]=v;fixedCell[x,y]=true;}
            };
            for(int i=0;i<Side;i++) {set(6,i,i%2==0);set(i,6,i%2==0);}
            for(int y=-4;y<=4;y++) for(int x=-4;x<=4;x++) {
                int distance=Math.Max(Math.Abs(x),Math.Abs(y));
                bool dark=distance<=1 || distance==3;
                set(3+x,3+y,dark);set(Side-4+x,3+y,dark);set(3+x,Side-4+y,dark);
                if(distance<=2) set(Side-7+x,Side-7+y,distance!=1);
            }
            int code=mask<<10;
            for(int n=14;n>=10;n--) if(((code>>n)&1)!=0) code^=0x537<<(n-10);
            int format=((mask<<10)|code)^0x5412;
            for(int b=0;b<15;b++) {
                bool dark=((format>>b)&1)!=0;
                if(b<8) {set(8,b+(b>=6?1:0),dark);set(Side-1-b,8,dark);}
                else {set(b==8?7:14-b,8,dark);set(8,Side-15+b,dark);}
            }
            set(8,Side-8,true);
            int pos=0;
            bool up=true;
            for(int right=Side-1;right>0;right-=2) {
                if(right==6) right--;
                for(int i=0;i<Side;i++) for(int x=right;x>=right-1;x--) {
                    int y=up?Side-1-i:i;
                    if(fixedCell[x,y]) continue;
                    bool bit=pos<stream.Length*8 && (stream[pos/8]&(128>>(pos%8)))!=0;
                    mark[x,y]=bit^Mask(mask,x,y);pos++;
                }
                up=!up;
            }
            if(pos!=stream.Length*8+7) throw new InvalidOperationException("QR data layout");
            return mark;
        }
        static int Penalty(bool[,] grid) {
            int score=0,dark=0;
            for(int i=0;i<Side;i++) for(int pass=0;pass<2;pass++) {
                int last=-1,run=0,stripe=0;
                for(int j=0;j<Side;j++) {
                    bool cell=pass==0?grid[i,j]:grid[j,i];
                    if(pass==0) {
                        if(cell) dark++;
                        if(i*j!=0 && grid[i-1,j]==cell && grid[i,j-1]==cell && grid[i-1,j-1]==cell) score+=3;
                    }
                    int value=cell?1:0;
                    run=value==last?run+1:1;last=value;
                    if(run>=5) score+=run==5?3:1;
                    stripe=((stripe<<1)|value)&2047;
                    if(j>=10 && (stripe==0x05d || stripe==0x5d0)) score+=40;
                }
            }
            return score+Math.Abs(20*dark-10*Side*Side)/(Side*Side)*10;
        }
        internal static BitmapSource Render(string url) {
            var payload=Payload(url);
            bool[,] bits=null;
            int best=Int32.MaxValue;
            for(int m=0;m<8;m++) {
                var grid=Encode(payload,m);
                int score=Penalty(grid);
                if(score<best) {bits=grid;best=score;}
            }
            const int scale=10,width=(Side+8)*scale;
            var pixels=new byte[width*width];
            for(int y=0;y<width;y++) for(int x=0;x<width;x++) {
                int a=x/scale-4,b=y/scale-4;
                pixels[y*width+x]=(byte)(a>=0 && b>=0 && a<Side && b<Side && bits[a,b]?8:255);
            }
            BitmapSource image=BitmapSource.Create(width,width,96,96,PixelFormats.Gray8,null,pixels,width);
            image.Freeze();
            return image;
        }
    }
}
