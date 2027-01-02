using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;

namespace Orbit {
    // Simple high-contrast shapes. The classifier only runs on an already
    // approved and screened frame. It has no click API, app names, screen
    // locations, template files or information about previous frames.
    sealed class ColorRegions {
        enum Shape {Round,Square,Rectangle,Diamond}
        static readonly string[] patterns={
            @"красн\p{L}*|red", @"оранжев\p{L}*|orange", @"ж[её]лт\p{L}*|yellow", @"зел[её]н\p{L}*|green",
            @"голуб\p{L}*|бирюзов\p{L}*|cyan|turquoise", @"син(?:яя|юю|его|ей|ий|ее|ие|их|ем|ю|им)|blue",
            @"фиолетов\p{L}*|purple|violet", @"розов\p{L}*|pink"
        };
        static readonly string[] forms={
            @"круг(?:а|у|е|ом|и|ов|ам|ах)?|круж(?:ок|к[аеуи]|ков)|точк[аиуе]|circle[s]?|dot[s]?",
            @"квадрат(?:а|е|у|ы|ов|ам|ах)?|плит(?:к[аиеу]|ок)|square[s]?|tile[s]?",
            @"прямоугольник(?:а|е|у|и|ов|ам|ах)?|rectangle[s]?",@"ромб(?:а|е|у|ы|ов|ам|ах)?|diamond[s]?"
        };
        static readonly Regex sequence=new Regex(@"\b(?:любой|любую|все|всё|кажд\p{L}*|по одн\p{L}*|any|each|every|all)\b",RegexOptions.IgnoreCase);
        static readonly Regex relative=new Regex(@"\b(?:справа|слева|сверху|снизу|между|под|над|сам\p{L}*|лев\p{L}*|прав\p{L}*|верхн\p{L}*|нижн\p{L}*|маленьк\p{L}*|больш\p{L}*|рядом|возле|перв\p{L}*|втор\p{L}*|трет\p{L}*|последн\p{L}*|right|left|top|bottom|near|above|below|next to|small\w*|big\w*|large\w*|first|second|last)\b",RegexOptions.IgnoreCase);
        readonly Shape shape;
        readonly int color;
        readonly bool any;
        ColorRegions(int shade,Shape target,bool many) {color=shade;shape=target;any=many;}
        static int One(string text,string[] words) {
            int id=-1;
            for(int i=0;i<words.Length;i++) if(Regex.IsMatch(text,@"\b(?:"+words[i]+@")\b",RegexOptions.IgnoreCase)) {
                if(id>=0) return -1;
                id=i;
            }
            return id;
        }
        internal static ColorRegions Read(string text) {
            if(String.IsNullOrEmpty(text) || text.Length>180 || relative.IsMatch(text)) return null;
            int id=One(text,forms);
            if(id<0) return null;
            int shade=One(text,patterns);
            if(shade<0 || Regex.IsMatch(text,@"[«»""“”]|[0-9]|\b(?:ниже|выше|где-то|внутри|кроме|за(?!\s+раз\b)|около|around|inside|outside|with|without|except|of)\b",RegexOptions.IgnoreCase)) return null;
            // Only shortcut a directly described geometric subject. A circle
            // printed on a button, or one with a label, needs visual context.
            string subject=@"\b(?:"+patterns[shade]+@")\s+(?:"+forms[id]+@")\b";
            var matches=Regex.Matches(text,subject,RegexOptions.IgnoreCase);
            if(matches.Count!=1) return null;
            string before=text.Substring(0,matches[0].Index);
            string after=text.Substring(matches[0].Index+matches[0].Length);
            if(Regex.IsMatch(before,@"\b(?:[св]|на фоне|кнопк\p{L}*|знач\p{L}*|иконк\p{L}*|button|icon|containing)\s*$",RegexOptions.IgnoreCase) ||
                !Regex.IsMatch(after,@"^\s*(?:(?:здесь|тут|на экране|в этом окне|за раз|here|on screen|in this window)\s*)?(?:$|[?!.,])",RegexOptions.IgnoreCase)) return null;
            return new ColorRegions(shade,(Shape)id,sequence.IsMatch(text));
        }
        static int Hue(byte r,byte g,byte b) {
            int peak=Math.Max(r,Math.Max(g,b)),range=peak-Math.Min(r,Math.Min(g,b));
            if(peak<100 || range<52 || range*100<peak*32) return -1;
            int h=peak==r?(g-b)*60/range:peak==g?120+(b-r)*60/range:240+(r-g)*60/range;
            if(h<0) h+=360;
            return h<16||h>=344?0:h<43?1:h<72?2:h<162?3:h<201?4:h<251?5:h<295?6:7;
        }
        byte[] Mask(Bitmap bitmap,int w,int h,CancellationToken cancel) {
            var mask=new byte[w*h];
            var scan=bitmap.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
            var row=new byte[w*4];
            try {
                for(int y=0;y<h;y++) {
                    if(y%32==0) cancel.ThrowIfCancellationRequested();
                    Marshal.Copy(IntPtr.Add(scan.Scan0,y*scan.Stride),row,0,row.Length);
                    for(int i=0;i<w;i++) if(Hue(row[i*4+2],row[i*4+1],row[i*4])==color) mask[y*w+i]=1;
                }
                return mask;
            } catch {Array.Clear(mask,0,mask.Length);throw;}
            finally {Array.Clear(row,0,row.Length);bitmap.UnlockBits(scan);}
        }
        static void Take(byte[] mask,int[] queue,ref int count,int p) {
            if(mask[p]!=1) return;
            mask[p]=2;queue[count++]=p;
        }
        bool Matches(int[] pixels,int count,int width,int left,int top,int w,int h) {
            if(w<8 || h<8 || count<40) return false;
            if(shape!=Shape.Rectangle && Math.Min(w,h)<.88*Math.Max(w,h)) return false;
            int inside=0;
            for(int i=0;i<count;i++) {
                double x=(pixels[i]%width-left+.5)*2/w-1,y=(pixels[i]/width-top+.5)*2/h-1;
                if(shape==Shape.Round?x*x+y*y<=1:shape==Shape.Diamond?Math.Abs(x)+Math.Abs(y)<=1:true) inside++;
            }
            double expected=w*h*(shape==Shape.Round?Math.PI/4:shape==Shape.Diamond?.5:1);
            // Reject L-shapes and hollow outlines. Require both precision and coverage.
            return inside>=.92*count && inside>=.91*expected;
        }
        internal PictureTarget Find(Bitmap bitmap,CancellationToken cancel) {
            int w=bitmap.Width,h=bitmap.Height;
            if(w*h>2500000) return null;
            var map=Mask(bitmap,w,h,cancel);
            var queue=new int[w*h];
            PictureTarget result=null;
            try {
                for(int start=0;start<map.Length;start++) {
                    if(map[start]!=1) continue;
                    int count=0,x0=w,x1=0,y0=h,y1=0;
                    Take(map,queue,ref count,start);
                    for(int j=0;j<count;j++) {
                        if(j%16384==0) cancel.ThrowIfCancellationRequested();
                        int p=queue[j],x=p%w,y=p/w;
                        x0=Math.Min(x0,x);x1=Math.Max(x1,x);y0=Math.Min(y0,y);y1=Math.Max(y1,y);
                        if(x>0) Take(map,queue,ref count,p-1);
                        if(x+1<w) Take(map,queue,ref count,p+1);
                        if(y>0) Take(map,queue,ref count,p-w);
                        if(y+1<h) Take(map,queue,ref count,p+w);
                    }
                    if(x0==0 || y0==0 || x1==w-1 || y1==h-1 || count>map.Length*.55 ||
                        !Matches(queue,count,w,x0,y0,x1-x0+1,y1-y0+1)) continue;
                    if(result!=null) return PictureTarget.Parse("[]");
                    result=PictureTarget.Center((x0+x1+1)*.5/w,(y0+y1+1)*.5/h);
                    if(any) return result;
                }
                return result;
            } finally {Array.Clear(map,0,map.Length);Array.Clear(queue,0,queue.Length);}
        }
    }
}
