using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Runtime.InteropServices;
using Drawing=System.Drawing;

namespace Orbit {
    // A transparent selection surface, not a snapshot of the entire desktop.
    // No pixels are sampled until the user finishes a bounded selection.
    sealed class RegionSelector : Window {
        readonly Border frame;
        readonly Canvas layer;
        Point? origin;
        Drawing.Rectangle region;
        [DllImport("dwmapi.dll")] static extern int DwmFlush();
        internal RegionSelector(Window owner) {
            Owner=owner;WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;
            AllowsTransparency=true;ShowInTaskbar=false;Topmost=true;ShowActivated=true;
            Background=Artwork.Ink("#48060C19");
            Cursor=Cursors.Cross;Title="Выдели фрагмент · Esc для отмены";
            var bounds=System.Windows.Forms.Screen.FromHandle(new System.Windows.Interop.WindowInteropHelper(owner).Handle).Bounds;
            var source=PresentationSource.FromVisual(owner);
            var matrix=source.CompositionTarget.TransformFromDevice;
            var point=matrix.Transform(new Point(bounds.Left,bounds.Top));
            var extent=matrix.Transform(new Point(bounds.Width,bounds.Height));
            Left=point.X;Top=point.Y;Width=extent.X;Height=extent.Y;
            layer=UI.Box(null,0,0,Width,Height);Content=layer;
            frame=UI.Panel(layer,0,0,0,0,0,Artwork.Ink("#2472E6EB"));
            frame.BorderBrush=UI.Colors[0];frame.BorderThickness=new Thickness(2);
            var caption=UI.Panel(layer,(Width-342)/2,20,342,43,19,UI.Dark);
            caption.Child=new TextBlock {Text=Title,Foreground=UI.White,FontSize=15,HorizontalAlignment=HorizontalAlignment.Center,
                VerticalAlignment=VerticalAlignment.Center};
            KeyDown+=delegate(object sender,KeyEventArgs e){if(e.Key==Key.Escape) DialogResult=false;};
            Deactivated+=delegate {if(IsVisible) DialogResult=false;};
            MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e) {
                origin=e.GetPosition(layer);caption.Visibility=Visibility.Collapsed;CaptureMouse();MoveBox(origin.Value);
            };
            MouseMove+=delegate(object sender,MouseEventArgs e){if(origin!=null) MoveBox(e.GetPosition(layer));};
            MouseLeftButtonUp+=delegate(object sender,MouseButtonEventArgs e) {
                if(origin==null) return;
                MoveBox(e.GetPosition(layer));ReleaseMouseCapture();
                var start=layer.PointToScreen(new Point(Canvas.GetLeft(frame),Canvas.GetTop(frame)));
                var end=layer.PointToScreen(new Point(Canvas.GetLeft(frame)+frame.Width,Canvas.GetTop(frame)+frame.Height));
                region=Drawing.Rectangle.FromLTRB((int)Math.Ceiling(start.X),(int)Math.Ceiling(start.Y),
                    (int)Math.Floor(end.X),(int)Math.Floor(end.Y));
                if(region.Width<10 || region.Height<10 || !bounds.Contains(region)) {DialogResult=false;return;}
                DialogResult=true;
            };
        }
        void MoveBox(Point point) {
            var dest=new Point(Math.Max(0,Math.Min(Width,point.X)),Math.Max(0,Math.Min(Height,point.Y)));
            var r=new Rect(origin.Value,dest);
            Canvas.SetLeft(frame,r.X);Canvas.SetTop(frame,r.Y);frame.Width=r.Width;frame.Height=r.Height;
        }
        internal static byte[] Encode(Drawing.Bitmap image) {
            using(var stream=new MemoryStream()) {image.Save(stream,Drawing.Imaging.ImageFormat.Png);return stream.ToArray();}
        }
        internal PhoneItem Take() {
            if(ShowDialog()!=true) return null;
            if((long)region.Width*region.Height>6400000) throw new InvalidDataException();
            DwmFlush();
            using(var image=new Drawing.Bitmap(region.Width,region.Height,Drawing.Imaging.PixelFormat.Format24bppRgb)) {
                using(var g=Drawing.Graphics.FromImage(image)) g.CopyFromScreen(region.Location,Drawing.Point.Empty,region.Size);
                return new PhoneItem("Fragment.png",Encode(image),true);
            }
        }
    }

    partial class Island {
        sealed partial class Center {
            void SelectSnip() {
                if(host.checking || session==null || host.shield!=null) {
                    PhoneHint("Выделение недоступно, пока включена защита эфира.");return;
                }
                int id=phoneEpoch;
                double alpha=host.Opacity;
                host.dialog=true;
                try {
                    host.Opacity=0;
                    var capture=new RegionSelector(host).Take();
                    if(capture!=null && CurrentPhone(id)) {
                        snip=capture;sheetImage=null;PhoneShow(PhoneStep.Snip);
                    }
                } catch(Exception) {if(CurrentPhone(id)) PhoneHint("Не удалось снять фрагмент. Выдели меньшую область.");}
                finally {host.Opacity=alpha;host.dialog=false;}
            }
            void FinishCollection() {
                // Freeze the group while taking its last snapshot. A phone can
                // finish just before the UI receives its Changed callback.
                var batch=session==null?papers:session.CloseCollection();
                if(batch.Length==0) batch=papers;
                ClosePhone();
                if(batch.Length==0) PhoneShow(PhoneStep.Start,"Снимков пока нет.");
                else OpenPaper(batch);
            }
            void OpenPaper(PhoneItem[] input) {
                papers=input;sheetImage=null;paperIndex=0;
                droppedPage=null;
                PhoneShow(PhoneStep.Paper);
            }
            PhoneItem droppedPage;
            int droppedAt;
            void RestorePaper() {
                if(droppedPage==null) return;
                var sequence=papers.ToList();
                paperIndex=Math.Min(droppedAt,sequence.Count);
                sequence.Insert(paperIndex,droppedPage);
                papers=sequence.ToArray();droppedPage=null;sheetImage=null;
                PhoneShow(PhoneStep.Paper);
            }
            bool PicturePreview(PhoneItem item,int height) {
                UI.Panel(body,0,0,360,height,18,card);
                try {
                    if(sheetImage==null) {
                        byte[] bytes;
                        if(item==snip && item.Annotate) bytes=item.Bytes;
                        else using(var bitmap=Paper.Decode(item,700)) bytes=RegionSelector.Encode(bitmap);
                        using(var stream=new MemoryStream(bytes)) {
                            var picture=new BitmapImage();
                            picture.BeginInit();picture.CacheOption=BitmapCacheOption.OnLoad;
                            picture.StreamSource=stream;picture.DecodePixelWidth=660;picture.EndInit();picture.Freeze();
                            sheetImage=picture;
                        }
                    }
                    UI.Put(body,new Image{Width=332,Height=height-22,Stretch=Stretch.Uniform,Source=sheetImage},14,11);
                    return true;
                } catch(Exception) {
                    UI.Text(body,"Не удалось показать фото",0,height/2-10,360,15,amber,true,TextAlignment.Center);
                    return false;
                }
            }
            void MovePaper(int by) {
                int to=paperIndex+by;
                if(to<0 || to>=papers.Length) return;
                var item=papers[paperIndex];papers[paperIndex]=papers[to];papers[to]=item;
                paperIndex=to;sheetImage=null;PhoneShow(PhoneStep.Paper);
            }
            void PaperPage() {
                Heading(papers.Length>1?"Подборка":"Сканер",null);
                bool shown=PicturePreview(papers[paperIndex],214);
                var prev=Btn(body,0,226,68,"←",delegate {paperIndex--;sheetImage=null;PhoneShow(PhoneStep.Paper);});
                prev.IsEnabled=paperIndex>0;UI.Name(prev,"Предыдущее фото");
                UI.Text(body,(paperIndex+1)+" из "+papers.Length,69,233,105,15,UI.White,true,TextAlignment.Center);
                var next=Btn(body,176,226,68,"→",delegate {paperIndex++;sheetImage=null;PhoneShow(PhoneStep.Paper);});
                next.IsEnabled=paperIndex<papers.Length-1;UI.Name(next,"Следующее фото");
                Btn(body,253,226,107,"Убрать",delegate {
                    droppedPage=papers[paperIndex];droppedAt=paperIndex;
                    papers=papers.Where((p,i)=>i!=paperIndex).ToArray();paperIndex=Math.Min(paperIndex,papers.Length-1);sheetImage=null;
                    PhoneShow(PhoneStep.Paper);
                }).IsEnabled=papers.Length>1;
                if(papers.Length>1) {
                    Btn(body,0,274,175,"Сдвинуть влево",delegate {MovePaper(-1);},false,null,40).IsEnabled=paperIndex>0;
                    Btn(body,184,274,176,"Сдвинуть вправо",delegate {MovePaper(1);},false,null,40).IsEnabled=paperIndex<papers.Length-1;
                    if(droppedPage==null) UI.Text(body,"Порядок фото сохранится в PDF",3,325,350,14,UI.Grey,false,TextAlignment.Center);
                } else Paragraph(body,4,283,348,71,"Распознавание работает на этом ПК. Проверь текст перед сохранением.",14.4);
                if(droppedPage!=null) Btn(body,0,321,360,"Вернуть убранное фото",RestorePaper,false,cyan,35);
                Btn(body,0,364,175,"Прочитать текст",RecognizePages,false,cyan,44).IsEnabled=shown;
                Btn(body,184,364,176,"Сохранить PDF",delegate {SaveDocument(false);},true,null,44).IsEnabled=shown;
                Btn(body,0,417,360,"Готово",delegate{PhoneBack();},false,null,38);
            }
            async void RecognizePages() {
                if(phoneWork!=null || papers.Length==0) return;
                var pages=papers;
                var id=phoneEpoch;
                var work=phoneWork=new CancellationTokenSource();
                PhoneShow(PhoneStep.Busy);
                try {
                    string text=await Task.Run(()=>Paper.Recognize(pages,work.Token),work.Token);
                    work.Token.ThrowIfCancellationRequested();
                    if(!CurrentPhone(id)) return;
                    if(String.IsNullOrWhiteSpace(text)) PhoneShow(PhoneStep.Paper,"На фото не видно текста. Выбери более чёткий снимок.");
                    else {ocrText=text;PhoneShow(PhoneStep.Read);}
                } catch(Exception ex) {
                    if(CurrentPhone(id)) PhoneShow(PhoneStep.Paper,work.IsCancellationRequested?"Распознавание остановлено.":
                        ex is NotSupportedException?"Установи в Windows язык распознавания текста.":"Не удалось распознать фото. Проверь снимок и языки Windows.");
                } finally {if(phoneWork==work) phoneWork=null;work.Dispose();}
            }
            async void SaveDocument(bool text) {
                if(phoneWork!=null || papers.Length==0 || host.checking) return;
                var id=phoneEpoch;
                string name=NewPath(text?"Конспект.txt":"Конспект.pdf");
                if(!CurrentPhone(id) || name==null) return;
                if(!PhoneItem.SafeDestination(name,text?".txt":".pdf")) {PhoneHint("Выбери имя с правильным расширением и папку на этом ПК.");return;}
                var pages=papers;var notes=ocrText;
                var work=phoneWork=new CancellationTokenSource();
                var step=phoneStep;
                PhoneShow(PhoneStep.Busy);
                try {
                    await Task.Run(delegate {
                        string temp=Path.Combine(Path.GetDirectoryName(name),"Atleyra-"+Guid.NewGuid().ToString("N")+".tmp");
                        bool created=false;
                        try {
                            using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {
                                created=true;
                                if(text) {var bytes=System.Text.Encoding.UTF8.GetBytes(notes);file.Write(bytes,0,bytes.Length);}
                                else Paper.Pdf(file,pages,work.Token);
                                file.Flush(true);
                            }
                            work.Token.ThrowIfCancellationRequested();
                            File.Move(temp,name);created=false;
                        } finally {if(created) File.Delete(temp);}
                    },work.Token);
                    if(CurrentPhone(id)) PhoneShow(step,text?"Текст сохранён.":"PDF сохранён.");
                } catch(Exception) {
                    if(CurrentPhone(id)) PhoneShow(step,work.IsCancellationRequested?"Сохранение остановлено.":"Проверь фото и выбери новое имя файла.");
                } finally {if(phoneWork==work) phoneWork=null;work.Dispose();}
            }
        }
    }
}
