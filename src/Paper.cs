using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;

namespace Orbit {
    static class Paper {
        static int Big(byte[] b,int i) {return b[i]*256+b[i+1];}
        // Bound dimensions before invoking an image decoder. Phone scans are
        // JPEGs stripped of camera metadata, other file types remain opaque.
        internal static bool JpegSize(byte[] b,out int width,out int height) {
            width=height=0;
            if(b==null || b.Length<16 || b[0]!=255 || b[1]!=216) return false;
            for(int i=2;i<b.Length-4;) {
                if(b[i++]!=255) return false;
                while(i<b.Length && b[i]==255) i++;
                if(i+3>b.Length) return false;
                int kind=b[i++],length=Big(b,i);
                if(length<2 || i+length>b.Length || kind==217) return false;
                if(kind==218) return width!=0 && height!=0;
                if(kind==192 || kind==193 || kind==194) {
                    if(width!=0 || length<11 || b[i+2]!=8) return false;
                    width=Big(b,i+5);height=Big(b,i+3);
                    if(width<8 || height<8 || width>8192 || height>8192 || (long)width*height>16000000) return false;
                }
                i+=length;
            }
            return false;
        }
        internal static bool CanRead(PhoneItem item) {
            int w,h;
            return item!=null && !item.Note && JpegSize(item.Bytes,out w,out h);
        }
        internal static Bitmap Decode(PhoneItem item,int limit) {
            int w,h;
            if(!JpegSize(item.Bytes,out w,out h)) throw new InvalidDataException();
            double ratio=Math.Min(1,limit/(double)Math.Max(w,h));
            using(var input=new MemoryStream(item.Bytes,false))
            using(var source=Image.FromStream(input,false,true)) {
                if(source.Width!=w || source.Height!=h || source.RawFormat.Guid!=ImageFormat.Jpeg.Guid)
                    throw new InvalidDataException();
                var bitmap=new Bitmap(Math.Max(1,(int)(w*ratio)),Math.Max(1,(int)(h*ratio)),PixelFormat.Format32bppArgb);
                try {
                    using(var g=Graphics.FromImage(bitmap)) {
                        g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                        g.DrawImage(source,0,0,bitmap.Width,bitmap.Height);
                    }
                    return bitmap;
                } catch {bitmap.Dispose();throw;}
            }
        }
        internal static string Recognize(PhoneItem[] pages,CancellationToken token) {
            if(pages.Length==0 || pages.Length>20) throw new InvalidDataException();
            var language=OcrEngine.AvailableRecognizerLanguages.FirstOrDefault(l=>l.LanguageTag.StartsWith("ru"));
            var engine=language==null?OcrEngine.TryCreateFromUserProfileLanguages():OcrEngine.TryCreateFromLanguage(language);
            if(engine==null) throw new NotSupportedException();
            var text=new StringBuilder();
            foreach(var item in pages) {
                token.ThrowIfCancellationRequested();
                using(var bitmap=Decode(item,(int)Math.Min(2200,OcrEngine.MaxImageDimension)))
                using(var pixels=new SoftwareBitmap(BitmapPixelFormat.Bgra8,bitmap.Width,bitmap.Height,BitmapAlphaMode.Ignore)) {
                    var area=new Rectangle(0,0,bitmap.Width,bitmap.Height);
                    var raw=bitmap.LockBits(area,ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
                    try {
                        var bytes=new byte[area.Width*area.Height*4];
                        Marshal.Copy(raw.Scan0,bytes,0,bytes.Length);
                        using(var writer=new DataWriter()) {writer.WriteBytes(bytes);pixels.CopyFromBuffer(writer.DetachBuffer());}
                        Array.Clear(bytes,0,bytes.Length);
                    } finally {bitmap.UnlockBits(raw);}
                    var result=WinRT.WinTask(engine.RecognizeAsync(pixels)).GetAwaiter().GetResult();
                    token.ThrowIfCancellationRequested();
                    if(text.Length>0) text.AppendLine();
                    foreach(var line in result.Lines) text.AppendLine(line.Text.Trim());
                    if(text.Length>200000) throw new InvalidDataException();
                }
            }
            return text.ToString().Trim();
        }
        // A fixed, image-only PDF. No filenames, scripts, links, external
        // references or original EXIF are carried into the document.
        internal static void Pdf(Stream stream,PhoneItem[] pages,CancellationToken token) {
            if(pages.Length<1 || pages.Length>20 || stream.Position!=0) throw new InvalidDataException();
            var offsets=new List<long>();
            Action<string> write=s=>{var data=Encoding.ASCII.GetBytes(s);stream.Write(data,0,data.Length);};
            Action<string> next=s=>{offsets.Add(stream.Position);write(offsets.Count+" 0 obj\n"+s);};
            write("%PDF-1.4\n");
            next("<< /Type /Catalog /Pages 2 0 R >>\nendobj\n");
            next("<< /Type /Pages /Count "+pages.Length+" /Kids ["+
                String.Join(" ",Enumerable.Range(0,pages.Length).Select(i=>(3+3*i)+" 0 R"))+"] >>\nendobj\n");
            foreach(var item in pages) {
                token.ThrowIfCancellationRequested();
                using(var image=Decode(item,2200)) using(var jpeg=new MemoryStream()) {
                    image.Save(jpeg,ImageFormat.Jpeg);
                    bool wide=image.Width>image.Height;
                    int w=wide?842:595,h=wide?595:842,index=offsets.Count+1;
                    double s=Math.Min((w-28.0)/image.Width,(h-28.0)/image.Height);
                    int a=(int)(image.Width*s),b=(int)(image.Height*s);
                    string content="q\n"+a+" 0 0 "+b+" "+((w-a)/2)+" "+((h-b)/2)+" cm\n/Photo Do\nQ\n";
                    next("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 "+w+" "+h+"] /Resources << /XObject << /Photo "+
                        (index+2)+" 0 R >> >> /Contents "+(index+1)+" 0 R >>\nendobj\n");
                    next("<< /Length "+content.Length+" >>\nstream\n"+content+"endstream\nendobj\n");
                    next("<< /Type /XObject /Subtype /Image /Width "+image.Width+" /Height "+image.Height+
                        " /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode /Length "+jpeg.Length+" >>\nstream\n");
                    jpeg.Position=0;jpeg.CopyTo(stream);write("\nendstream\nendobj\n");
                }
            }
            long start=stream.Position;
            write("xref\n0 "+(offsets.Count+1)+"\n0000000000 65535 f \n");
            foreach(long pos in offsets) write(pos.ToString("D10",CultureInfo.InvariantCulture)+" 00000 n \n");
            write("trailer\n<< /Size "+(offsets.Count+1)+" /Root 1 0 R >>\nstartxref\n"+start+"\n%%EOF\n");
        }
    }
}
