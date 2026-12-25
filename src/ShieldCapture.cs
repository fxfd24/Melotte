using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Media.Imaging;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;

namespace Orbit {
    // Enumerate only on request. The source is fixed for the lifetime of a preview.
    // Never switch to a monitor capture if a window refuses to render.
    sealed class CaptureSource {
        [StructLayout(LayoutKind.Sequential)] struct Bounds {public int Left,Top,Right,Bottom;}
        delegate bool Each(IntPtr handle,IntPtr data);
        [DllImport("user32.dll")] static extern bool EnumWindows(Each visit,IntPtr data);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr hwnd,StringBuilder text,int max);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window,out Bounds rect);
        [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr window,IntPtr dc,uint flags);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr hwnd,int attribute,out int result,int size);
        readonly IntPtr handle;
        readonly uint pid,thread;
        readonly string title;
        readonly long created;
        public readonly int Width,Height;
        public readonly string Name;
        public bool Demo {get{return handle==IntPtr.Zero;}}
        public CaptureSource() {Name="Учебный пример";Width=960;Height=540;}
        static string Caption(IntPtr handle) {
            var text=new StringBuilder(512);
            int length=GetWindowText(handle,text,text.Capacity);
            return length<=0 || length>=511?"":text.ToString();
        }
        static bool Visible(IntPtr handle) {
            int cloaked;
            return IsWindowVisible(handle) && !IsIconic(handle) &&
                DwmGetWindowAttribute(handle,14,out cloaked,4)==0 && cloaked==0;
        }
        CaptureSource(IntPtr hwnd,uint process,uint tid,string caption,Bounds rect) {
            handle=hwnd;pid=process;thread=tid;title=caption;
            Width=rect.Right-rect.Left;Height=rect.Bottom-rect.Top;
            using(var owner=Process.GetProcessById((int)pid)) {
                created=owner.StartTime.ToUniversalTime().Ticks;
                Name=owner.ProcessName+"   ·   "+caption;
            }
        }
        public static CaptureSource[] Windows(bool lite) {
            var choices=new List<CaptureSource>();
            uint self;
            using(var process=Process.GetCurrentProcess()) self=(uint)process.Id;
            EnumWindows(delegate(IntPtr hwnd,IntPtr ignore) {
                try {
                    uint pid;
                    uint tid=GetWindowThreadProcessId(hwnd,out pid);
                    if(pid==self || pid<=4 || tid==0 || !Visible(hwnd)) return true;
                    Bounds bounds;
                    if(!GetWindowRect(hwnd,out bounds)) return true;
                    long w=(long)bounds.Right-bounds.Left,h=(long)bounds.Bottom-bounds.Top;
                    if(w<150 || h<96 || w>4096 || h>4096 || w*h>(lite?2400000:9000000)) return true;
                    string label=Caption(hwnd);
                    if(String.IsNullOrWhiteSpace(label) || label=="Program Manager" || label.Any(Char.IsControl)) return true;
                    var source=new CaptureSource(hwnd,pid,tid,label,bounds);
                    choices.Add(source);
                } catch(Exception) {}
                return choices.Count<80;
            },IntPtr.Zero);
            return choices.ToArray();
        }
        public bool Valid() {
            if(Demo) return true;
            try {
                uint current;
                Bounds box;
                if(thread!=GetWindowThreadProcessId(handle,out current) || current!=pid || !Visible(handle) ||
                    !GetWindowRect(handle,out box) || Width!=box.Right-box.Left || Height!=box.Bottom-box.Top ||
                    Caption(handle)!=title) return false;
                using(var process=Process.GetProcessById((int)pid))
                    return !process.HasExited && process.StartTime.ToUniversalTime().Ticks==created;
            } catch(Exception) {return false;}
        }
        internal const string Stale="Окно изменилось, закрыто или свёрнуто. Проверь источник и выбери окно заново.";
        public void Capture(Bitmap target) {
            if(Demo) {Example(target);return;}
            if(!Valid()) throw new InvalidDataException(Stale);
            using(var g=Graphics.FromImage(target)) {
                g.Clear(Color.Black);
                var dc=g.GetHdc();
                try {
                    if(!PrintWindow(handle,dc,2)) throw new InvalidDataException("Приложение не даёт захватить окно. Выбери другое.");
                } finally {g.ReleaseHdc(dc);}
            }
            if(!Valid()) throw new InvalidDataException(Stale);
        }

        // All sample details are fictional. The same OCR path runs in the demo.
        internal static void Example(Bitmap image) {
            using(var g=Graphics.FromImage(image))
            using(var label=new Font("Segoe UI",24,FontStyle.Regular,GraphicsUnit.Pixel))
            using(var hero=new Font("Segoe UI",38,FontStyle.Bold,GraphicsUnit.Pixel))
            using(var small=new Font("Segoe UI",21,FontStyle.Bold,GraphicsUnit.Pixel))
            using(var note=new SolidBrush(Color.FromArgb(86,100,130)))
            using(var title=new SolidBrush(Color.FromArgb(17,30,58)))
            using(var accent=new SolidBrush(Color.FromArgb(83,218,206)))
            using(var dot=new SolidBrush(Color.FromArgb(153,139,250))) {
                g.Clear(Color.FromArgb(229,236,251));
                g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.FillRectangle(title,0,0,960,90);
                g.FillEllipse(accent,34,25,40,40);
                g.FillEllipse(dot,56,35,31,31);
                g.DrawString("Atleyra Studio",small,Brushes.White,104,30);
                g.DrawString("Account preview",hero,title,46,116);
                g.FillRectangle(Brushes.White,50,197,860,291);
                g.DrawString("Profile",small,note,82,218);
                g.DrawString("Email     roman@example.com",label,title,82,269);
                g.DrawString("Phone    +1 202 555 0146",label,title,82,330);
                g.DrawString("Address    17 Example Street",label,title,82,392);
                g.FillEllipse(dot,683,263,142,142);
                g.FillEllipse(accent,727,303,116,116);
            }
        }
    }

    // Only the sanitized bitmap can reach WPF. The unmanaged capture is disposed
    // and temporary pixel arrays are cleared on all exit paths.
    sealed class ShieldImage {
        internal readonly BitmapSource Masked;
        internal readonly int Count;
        internal readonly double TimeMs;
        internal ShieldImage(BitmapSource source,int count,double ms) {Masked=source;Count=count;TimeMs=ms;}
    }

    static class Masker {
        internal sealed class TextArea {
            internal string Text;
            internal Rectangle Bounds;
            internal TextArea(string text,Rectangle bounds) {Text=text;Bounds=bounds;}
        }
        static readonly Regex Sensitive=new Regex(
            @"(@|＠|https?[:/]|www\.|[\w.-]+\s*\.\s*(com|org|io|ru|net|edu)\b|(?:[0-9][ \-.,():/]*){4,}|[A-Za-z0-9+/=_-]{17,}|[*●•]{3,}|[A-Z]:[\\/]|"+
            @"\b(pass(word|phrase)?|pin|otp|api[ _-]?key|token|key|secret|auth|bearer|login|user(name)?|e.?mail|phone|mobile|address|street|zip|postcode|court|lane|road|avenue|home|account|card|iban|balance|expiry|cvv|cvc|billing|private|security|recovery|code|seed)\b|"+
            @"парол|пин.?код|данные карт|кошел[её]к|телефон|мобил|почт|код|номер|логин|токен|фамил|отчеств|паспорт|снилс|инн\b|дата рожд|ключ|секрет|банк|сч[её]т|баланс|адрес|улиц|проспект|город|квартир|\b(ул|кв|дом|д|фио|моб|тел|пр.?т)\.)",
            RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(90));
        internal static bool PrivateText(string text) {return Sensitive.IsMatch(text);}
        internal static Rectangle[] Regions(IEnumerable<TextArea> text,bool all,Rectangle[] fixedMasks,int w,int h) {
            var bounds=new Rectangle(0,0,w,h);
            var areas=new List<Rectangle>();
            int recognized=0;
            foreach(var item in text) {
                if(String.IsNullOrWhiteSpace(item.Text) || item.Bounds.Height<1 || item.Bounds.Width<1) continue;
                recognized++;
                if(!all && !PrivateText(item.Text)) continue;
                var r=item.Bounds;
                int gap=Math.Max(6,r.Height/3);
                r.Inflate(gap+2,gap);
                // A label and its value often appear as two OCR lines.
                if(!all) {r.X=0;r.Width=w;r.Height+=item.Bounds.Height*2;}
                r.Intersect(bounds);
                if(r.Width>0 && r.Height>0) areas.Add(r);
            }
            if(recognized==0 || all && areas.Count==0)
                throw new InvalidDataException("Текст не обнаружен. Кадр скрыт. Проверь источник и язык OCR в Windows.");
            foreach(var manual in fixedMasks) {
                if(!bounds.Contains(manual) || manual.Width<1 || manual.Height<1) throw new InvalidDataException(CaptureSource.Stale);
                areas.Add(manual);
            }
            return areas.ToArray();
        }
        internal static OcrEngine Engine() {
            try {
                var ru=OcrEngine.AvailableRecognizerLanguages.FirstOrDefault(l=>l.LanguageTag.StartsWith("ru"));
                var engine=ru==null?null:OcrEngine.TryCreateFromLanguage(ru);
                return engine??OcrEngine.TryCreateFromUserProfileLanguages();
            } catch(Exception) {return null;}
        }
        static List<TextArea> Lines(Bitmap input,CancellationToken cancel) {
            int w=input.Width,h=input.Height;
            var engine=Engine();
            if(engine==null) throw new InvalidDataException("Установи распознавание текста для языка Windows и повтори попытку.");
            if(w>OcrEngine.MaxImageDimension || h>OcrEngine.MaxImageDimension)
                throw new InvalidDataException("Это окно слишком велико для распознавания. Уменьши его и выбери заново.");
            using(var bitmap=new SoftwareBitmap(BitmapPixelFormat.Bgra8,w,h,BitmapAlphaMode.Ignore)) {
                byte[] pixels=Pixels(input);
                try {
                    using(var writer=new DataWriter()) {
                        writer.WriteBytes(pixels);bitmap.CopyFromBuffer(writer.DetachBuffer());
                    }
                } finally {Array.Clear(pixels,0,pixels.Length);}
                cancel.ThrowIfCancellationRequested();
                var result=WinRT.WinTask(engine.RecognizeAsync(bitmap)).GetAwaiter().GetResult();
                var areas=new List<TextArea>();
                foreach(var line in result.Lines) {
                    cancel.ThrowIfCancellationRequested();
                    if(line.Words.Count==0 || String.IsNullOrWhiteSpace(line.Text)) continue;
                    int l=(int)line.Words.Min(v=>v.BoundingRect.X),t=(int)line.Words.Min(v=>v.BoundingRect.Y);
                    int r=(int)Math.Ceiling(line.Words.Max(v=>v.BoundingRect.X+v.BoundingRect.Width));
                    int b=(int)Math.Ceiling(line.Words.Max(v=>v.BoundingRect.Y+v.BoundingRect.Height));
                    areas.Add(new TextArea(line.Text,Rectangle.FromLTRB(l,t,r,b)));
                }
                return areas;
            }
        }
        static byte[] Pixels(Bitmap image) {
            int w=image.Width,h=image.Height;
            var data=image.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
            try {
                if(data.Stride!=4*w) throw new InvalidDataException("Не удалось прочитать кадр.");
                var bytes=new byte[w*h*4];
                Marshal.Copy(data.Scan0,bytes,0,bytes.Length);
                return bytes;
            } finally {image.UnlockBits(data);}
        }
        static BitmapSource Render(Bitmap source,Rectangle[] masks) {
            using(var draw=Graphics.FromImage(source))
            using(var paint=new SolidBrush(Color.FromArgb(12,17,26))) {
                draw.CompositingMode=System.Drawing.Drawing2D.CompositingMode.SourceCopy;
                foreach(var area in masks) draw.FillRectangle(paint,area);
            }
            byte[] data=Pixels(source);
            try {
                var img=BitmapSource.Create(source.Width,source.Height,96,96,System.Windows.Media.PixelFormats.Bgr32,null,data,source.Width*4);
                img.Freeze();return img;
            } finally {Array.Clear(data,0,data.Length);}
        }
        internal static ShieldImage Snapshot(CaptureSource source,bool all,Rectangle[] manual,CancellationToken cancel) {
            var watch=Stopwatch.StartNew();
            cancel.ThrowIfCancellationRequested();
            using(var image=new Bitmap(source.Width,source.Height,PixelFormat.Format32bppArgb)) {
                source.Capture(image);
                cancel.ThrowIfCancellationRequested();
                var rects=Regions(Lines(image,cancel),all,manual,source.Width,source.Height);
                var output=Render(image,rects);
                cancel.ThrowIfCancellationRequested();
                if(!source.Valid()) throw new InvalidDataException(CaptureSource.Stale);
                return new ShieldImage(output,rects.Length,watch.Elapsed.TotalMilliseconds);
            }
        }
    }
}
