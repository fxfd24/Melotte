using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;

namespace Orbit {
    internal static partial class DesktopActions {
        [StructLayout(LayoutKind.Sequential)] struct Frame {public int Left,Top,Right,Bottom;}
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window,out Frame frame);
        [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr window,IntPtr dc,uint flags);
        // Text recognition stays in this process. Only an approved window
        // task can also hand its frame to the private local model process.
        static void AddScreenLabels(Scene scene,CancellationToken cancel,WindowCapture picture=null) {
            Frame frame;
            if(!GetWindowRect(scene.App.Window,out frame)) throw new InvalidDataException(Stale);
            int w=frame.Right-frame.Left,h=frame.Bottom-frame.Top;
            if(w<60 || h<60 || w>4096 || h>4096 || w*h>9000000) throw new InvalidDataException("Сделай окно поменьше.");
            using(var image=new Bitmap(w,h,PixelFormat.Format32bppArgb)) {
                using(var g=Graphics.FromImage(image)) {
                    var dc=g.GetHdc();
                    try {
                        CheckFront(scene.App,cancel);
                        if(!PrintWindow(scene.App.Window,dc,2)) throw new InvalidDataException("Приложение не даёт прочитать изображение.");
                    } finally {g.ReleaseHdc(dc);}
                }
                CheckFront(scene.App,cancel);
                ReadLabels(image,frame.Left,frame.Top,scene,cancel);
                CheckFront(scene.App,cancel);
                if(picture!=null) {
                    scene.Visual=true;
                    picture.Attach(image,frame.Left,frame.Top,scene,cancel);
                }
            }
        }
        // A successful PrintWindow can still yield a solid black or white
        // surface. Ignore alpha, which is not reliable for a GDI window.
        internal static bool HasPictureContent(byte[] bgra) {
            if(bgra==null || bgra.Length<8 || bgra.Length%4!=0) return false;
            for(int i=4;i<bgra.Length;i+=4)
                if(bgra[i]!=bgra[0] || bgra[i+1]!=bgra[1] || bgra[i+2]!=bgra[2]) return true;
            return false;
        }
        internal static void ReadLabels(Bitmap image,int x,int y,Scene scene,CancellationToken cancel) {
            string unavailable="Нужен установленный в Windows язык распознавания текста.";
            OcrEngine engine;
            try {
                var russian=OcrEngine.AvailableRecognizerLanguages.FirstOrDefault(l=>l.LanguageTag.StartsWith("ru"));
                engine=russian!=null?OcrEngine.TryCreateFromLanguage(russian):OcrEngine.TryCreateFromUserProfileLanguages();
            } catch(Exception) {throw new InvalidDataException(unavailable);}
            if(engine==null) throw new InvalidDataException(unavailable);
            int w=image.Width,h=image.Height;
            if(w>OcrEngine.MaxImageDimension || h>OcrEngine.MaxImageDimension) throw new InvalidDataException("Уменьши размер окна.");
            using(var bitmap=new SoftwareBitmap(BitmapPixelFormat.Bgra8,w,h,BitmapAlphaMode.Ignore)) {
                var data=image.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
                try {
                    byte[] pixels=new byte[w*h*4];
                    try {
                        Marshal.Copy(data.Scan0,pixels,0,pixels.Length);
                        if(!HasPictureContent(pixels))
                            throw new InvalidDataException("Окно вернуло пустой снимок. Разверни его и попробуй снова.");
                        using(var writer=new DataWriter()) {
                            writer.WriteBytes(pixels);
                            bitmap.CopyFromBuffer(writer.DetachBuffer());
                        }
                    } finally {Array.Clear(pixels,0,pixels.Length);}
                } finally {image.UnlockBits(data);}
                cancel.ThrowIfCancellationRequested();
                var result=WinRT.WinTask(engine.RecognizeAsync(bitmap)).GetAwaiter().GetResult();
                int count=0;
                foreach(var line in result.Lines) {
                    cancel.ThrowIfCancellationRequested();
                    if(line.Words.Count==0 || String.IsNullOrWhiteSpace(line.Text)) continue;
                    if(PrivateField.IsMatch(line.Text)) throw new InvalidDataException("В окне есть защищённые данные. Продолжи вручную.");
                    // Bound the choices, not the privacy scan.
                    if(count>=120) continue;
                    double left=line.Words.Min(v=>v.BoundingRect.X),top=line.Words.Min(v=>v.BoundingRect.Y);
                    double right=line.Words.Max(v=>v.BoundingRect.X+v.BoundingRect.Width),bottom=line.Words.Max(v=>v.BoundingRect.Y+v.BoundingRect.Height);
                    var box=new Rect(x+left,y+top,right-left,bottom-top);
                    string name=AgentPlan.Short(line.Text,110);
                    if(scene.Controls.Any(a=>a.Name==name && a.Box.IntersectsWith(box))) continue;
                    scene.Controls.Add(new ControlView {Key="ocr"+(++count),Name=name,Box=box,Kind="Надпись",Enabled=true,
                        Visual=true,Clickable=right-left<Math.Min(w*.75,430) && bottom-top<95});
                }
            }
        }
    }
}
