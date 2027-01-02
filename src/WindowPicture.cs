using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;

namespace Orbit {
    // One point for the overlay. This is deliberately not a click, an element
    // ID, a verified action or an instruction to type the model's response.
    sealed class PictureTarget {
        public readonly double X,Y;
        public readonly bool Missing;
        PictureTarget(double x,double y,bool missing=false) {X=x;Y=y;Missing=missing;}
        internal static PictureTarget Center(double x,double y) {
            if(!(x>=0 && x<=1 && y>=0 && y<=1)) throw new ArgumentOutOfRangeException();
            return new PictureTarget(x,y);
        }
        internal static PictureTarget Parse(string answer) {
            if(answer==null || answer.Length>32) return null;
            if(Regex.IsMatch(answer,@"\A\s*\[\s*\]\s*\z")) return new PictureTarget(0,0,true);
            var pair=Regex.Match(answer,@"\A\s*\[\s*(0|[1-9][0-9]{0,2}|1000)\s*,\s*(0|[1-9][0-9]{0,2}|1000)\s*\]\s*\z");
            if(!pair.Success) return null;
            return new PictureTarget(Int32.Parse(pair.Groups[1].Value)/1000d,Int32.Parse(pair.Groups[2].Value)/1000d);
        }
        internal System.Windows.Point At(Rect box) {
            if(Missing || box.IsEmpty || box.Width<1 || box.Height<1) throw new InvalidDataException("Нет видимой цели.");
            return new System.Windows.Point(box.Left+Math.Min(box.Width-1,X*box.Width),box.Top+Math.Min(box.Height-1,Y*box.Height));
        }
    }

    // One frame in memory. No file names, EXIF, clipboard, history or pixels
    // in the activity log. Window coordinates come from the PrintWindow frame.
    sealed class WindowPicture : IDisposable {
        internal readonly Rect Bounds;
        internal readonly Scene View;
        readonly WindowPermit permit;
        readonly string goal,title;
        readonly Rect viewBounds;
        internal Action LiveCheck;
        internal readonly PictureTarget Shape;
        // A decision may outlive the frame while the user reviews a button.
        // Carry only the point, geometry and a change detector into that step.
        internal sealed class Spot {
            readonly uint area;
            readonly Rect bounds;
            readonly PictureTarget target;
            readonly WindowPermit permit;
            readonly int radius;
            internal Spot(WindowPicture window,byte[] image,PictureTarget point) {
                bounds=window.Bounds;permit=window.permit;target=point;
                radius=PictureRequest.Indicate(permit.Text)?52:20;
                area=Patch(image,point,radius);
            }
            internal bool Matches(WindowPicture now) {
                return now!=null && now.png!=null && now.permit==permit && permit.Picture &&
                    now.Bounds==bounds && area==Patch(now.png,target,radius);
            }
            internal bool Hits(ControlView item) {
                return item!=null && item.Box.Contains(target.At(bounds));
            }
            internal bool For(PictureTarget point) {return target==point;}
        }
        internal Spot Reviewed {get;private set;}
        byte[] png;
        internal int Length {get{return png==null?0:png.Length;}}
        internal const int RasterLimit=2048;
        internal WindowPicture(Bitmap pixels,int x,int y,Scene view,WindowPermit permission,string request,CancellationToken cancel,
            bool quick=true,int rasterLimit=RasterLimit) {
            permit=permission;goal=request;View=view;title=view.Title;viewBounds=view.Bounds;
            cancel.ThrowIfCancellationRequested();
            Validate(VisionModel.Key);
            int w=pixels.Width,h=pixels.Height;
            if(w<60 || h<60 || w>4096 || h>4096 || w*h>9000000) throw new InvalidDataException("Уменьши размер окна.");
            Bounds=new Rect(x,y,w,h);
            var region=quick?ColorRegions.Read(request):null;
            if(region!=null) Shape=region.Find(pixels,cancel);
            if(rasterLimit<768 || rasterLimit>2048) throw new ArgumentOutOfRangeException("rasterLimit");
            double scale=Math.Min(1,Math.Sqrt(rasterLimit*1024d/(w*h)));
            // PrintWindow may deliver zero alpha for fully opaque RGB pixels.
            // Re-encode just the visible raster, discarding hidden metadata.
            var raw=pixels.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
            try {
                using(var raster=new Bitmap(w,h,raw.Stride,PixelFormat.Format32bppRgb,raw.Scan0))
                using(var scaled=new Bitmap((int)Math.Round(w*scale),(int)Math.Round(h*scale),PixelFormat.Format24bppRgb))
                using(var stream=new MemoryStream()) {
                    using(var g=Graphics.FromImage(scaled)) {
                        g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                        if(scale==1) g.DrawImageUnscaled(raster,0,0);
                        else g.DrawImage(raster,0,0,scaled.Width,scaled.Height);
                    }
                    try {
                        scaled.Save(stream,ImageFormat.Png);
                        cancel.ThrowIfCancellationRequested();
                        png=stream.ToArray();
                    } finally {Array.Clear(stream.GetBuffer(),0,(int)stream.Length);}
                }
            } finally {pixels.UnlockBits(raw);}
        }
        internal void Validate(string model) {
            if(permit==null || !View.Visual || !permit.CanLocate(View,goal,model) || View.Title!=title || View.Bounds!=viewBounds)
                throw new InvalidDataException("Доступ к изображению этого окна не выдан или уже закончился.");
            if(LiveCheck!=null) LiveCheck();
        }
        // A small local change detector, never sent to the model. Compare a
        // 41 px patch around the proposed control. For a hint also cover
        // the full 32 px radius in which the overlay may center itself.
        static uint Patch(byte[] data,PictureTarget point,int radius) {
            using(var stream=new MemoryStream(data,false))
            using(var image=new Bitmap(stream)) {
                var at=point.At(new Rect(0,0,image.Width,image.Height));
                uint sum=2166136261;
                for(int y=Math.Max(0,(int)at.Y-radius);y<=Math.Min(image.Height-1,(int)at.Y+radius);y++)
                    for(int x=Math.Max(0,(int)at.X-radius);x<=Math.Min(image.Width-1,(int)at.X+radius);x++)
                        sum=unchecked((sum^(uint)image.GetPixel(x,y).ToArgb())*16777619);
                return sum;
            }
        }
        internal void RememberArea(byte[] data,PictureTarget point) {
            if(LiveCheck!=null && point!=null && !point.Missing) Reviewed=new Spot(this,data,point);
        }
        internal bool Unchanged(WindowPicture current,PictureTarget point) {
            return Reviewed!=null && Reviewed.For(point) && current!=null && current.png!=null && point!=null && !point.Missing &&
                current.permit==permit && current.goal==goal && current.Bounds==Bounds && current.title==title &&
                current.viewBounds==viewBounds && current.View.Context==View.Context && Reviewed.Matches(current);
        }
        // Called only on the fresh, verified frame, after action resolution.
        internal PictureTarget Hint(PictureTarget raw,CancellationToken cancel) {
            if(!PictureRequest.Indicate(permit.Text)) return raw;
            Validate(VisionModel.Key);
            return IconFocus.Hint(png,raw,cancel);
        }
        internal string Goal {get{return goal;}}
        internal byte[] Take(string model) {
            Validate(model);
            var bytes=Interlocked.Exchange(ref png,null);
            if(bytes==null) throw new InvalidDataException("Этот снимок уже использован.");
            return bytes;
        }
        public void Dispose() {
            Reviewed=null;LiveCheck=null;
            var bytes=Interlocked.Exchange(ref png,null);
            if(bytes!=null) Array.Clear(bytes,0,bytes.Length);
        }
    }
}
