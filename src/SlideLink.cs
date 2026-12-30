using System;
using System.IO;
using System.Runtime.InteropServices;

namespace Orbit {
    sealed class SlideFrame {
        internal readonly int Number,Total;
        internal readonly string Notes,Id;
        internal readonly byte[] Image;
        internal SlideFrame(int number,int total,string notes,byte[] jpeg) {
            if(number<1 || number>total || jpeg==null || jpeg.Length==0 || jpeg.Length>PhoneExchange.Chunk)
                throw new InvalidDataException();
            Number=number;Total=total;
            Notes=notes!=null && notes.Length>1200?notes.Substring(0,1200)+"…":notes;
            Image=jpeg;Id=PhoneEnvelope.Token(PhoneEnvelope.RandomBytes(12));
        }
    }
    sealed partial class PhoneExchange {
        SlideFrame slides;
        DateTime slideEnd;
        string slideSession;
        object SlideInfo() {
            if(slides==null) return null;
            return new {id=slides.Id,session=slideSession,number=slides.Number,total=slides.Total,notes=slides.Notes,
                seconds=Math.Max(0,(int)Math.Ceiling((slideEnd-clock()).TotalSeconds))};
        }
        internal bool Present(SlideFrame frame,int minutes) {
            lock(gate) {
                if(!Alive() || !Personal || peer==null || stage!=PhoneStage.Connected) return false;
                if(frame!=null && minutes>0) {
                    if(minutes>60) return false;
                    slideEnd=clock().AddMinutes(minutes);
                    slideSession=PhoneEnvelope.Token(PhoneEnvelope.RandomBytes(12));
                    permissionVersion++;
                } else if(frame!=null && slides==null) return false;
                if(frame==null) permissionVersion++;
                slides=frame;
                if(frame!=null) Active();
                Notify();return true;
            }
        }
    }

    // Bind only to the show explicitly approved on this PC. Do not send
    // simulated keystrokes, switch applications, start a show or open a file.
    sealed class SlideLink : IDisposable {
        dynamic window;
        int shown;
        readonly bool notesAllowed;
        internal readonly int Total;
        internal SlideLink(bool notes) {
            notesAllowed=notes;
            dynamic app=null;
            try {
                app=Marshal.GetActiveObject("PowerPoint.Application");
                if(app.SlideShowWindows.Count!=1) throw new InvalidOperationException();
                window=app.SlideShowWindows[1];
                Total=(int)window.Presentation.Slides.Count;
                if(Total<1 || (int)window.View.State!=1) throw new InvalidOperationException();
            } catch {Dispose();throw;}
            finally {if(app!=null) Marshal.ReleaseComObject(app);}
        }
        internal SlideFrame Read() {
            if(window==null || (int)window.View.State!=1 || (int)window.Presentation.Slides.Count!=Total)
                throw new InvalidOperationException();
            dynamic slide=window.View.Slide;
            try {
                int number=(int)slide.SlideIndex;
                if(number==shown) return null;
                string notes="";
                if(notesAllowed) {
                    foreach(dynamic shape in slide.NotesPage.Shapes) {
                        if((int)shape.Type==14 && (int)shape.PlaceholderFormat.Type==2 && (int)shape.HasTextFrame==-1) {
                            notes=((string)shape.TextFrame.TextRange.Text??"").Trim().Replace('\r','\n');break;
                        }
                    }
                }
                double ratio=(double)window.Presentation.PageSetup.SlideHeight/window.Presentation.PageSetup.SlideWidth;
                if(ratio<.15 || ratio>5) throw new InvalidDataException();
                int width=(int)(620/Math.Max(1,ratio));
                string path=Path.Combine(Path.GetTempPath(),"Atleyra-"+Guid.NewGuid().ToString("N")+".jpg");
                try {
                    slide.Export(path,"JPG",width,(int)Math.Round(width*ratio));
                    var frame=new SlideFrame(number,Total,notes,File.ReadAllBytes(path));
                    shown=number;return frame;
                } finally {if(File.Exists(path)) File.Delete(path);}
            } finally {Marshal.ReleaseComObject(slide);}
        }
        internal void Step(bool next) {
            if(window==null || (int)window.View.State!=1 || (int)window.Presentation.Slides.Count!=Total ||
                (int)window.View.Slide.SlideIndex!=shown) return;
            // Do not step beyond the show or send a duplicate tap to the next slide.
            if(next && shown<Total) window.View.Next();
            if(!next && shown>1) window.View.Previous();
        }
        public void Dispose() {
            if(window!=null) {
                try {Marshal.ReleaseComObject(window);} catch(InvalidComObjectException) {}
                window=null;
            }
        }
    }
}
