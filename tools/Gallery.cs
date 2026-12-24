// Optional documentation build. Render the real WPF controls with fixed demo data.
using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Orbit {
    partial class Island {
        static void SavePng(BitmapSource image,string path) {
            var encoder=new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image));
            using (var stream=File.Create(path)) encoder.Save(stream);
        }
        static BitmapSource Paint(int w,int h,int scale,Action<DrawingContext> draw) {
            var visual=new DrawingVisual();
            using (var dc=visual.RenderOpen()) draw(dc);
            var shot=new RenderTargetBitmap(w*scale,h*scale,96*scale,96*scale,PixelFormats.Pbgra32);
            shot.Render(visual);shot.Freeze();return shot;
        }
        static void Label(DrawingContext dc,string text,int x,int y,int size,string color,bool bold) {
            var font=new Typeface(new FontFamily("Segoe UI"),FontStyles.Normal,bold?FontWeights.SemiBold:FontWeights.Normal,FontStretches.Normal);
            dc.DrawText(new FormattedText(text,Russian,FlowDirection.LeftToRight,font,size,Artwork.Ink(color),1),new Point(x,y));
        }
        static LinearGradientBrush Wash(string a,string b,double angle) {
            return new LinearGradientBrush(Artwork.ColorOf(a),Artwork.ColorOf(b),angle);
        }
        static void Backdrop(DrawingContext dc,int w,int h,int theme) {
            string primary=new[]{"#29649B","#614591","#006B79","#275486","#8C5476"}[theme];
            string edge=new[]{"#8DDBFF","#C4AAFF","#86F5EE","#8DB2FF","#FFABAD"}[theme];
            dc.PushClip(new RectangleGeometry(new Rect(0,0,w,h),21,21));
            var space=Wash("#091326","#11162A",20);
            dc.DrawRectangle(space,null,new Rect(0,0,w,h));
            var glow=new RadialGradientBrush(Artwork.ColorOf(primary),Artwork.ColorOf("#00173D6C"));
            var center=new Point(w*.78,h*.90);
            dc.DrawEllipse(glow,null,center,w*.74,h*1.35);
            var random=new Random(213);
            for (int i=0;i<220;i++) {
                double x=random.NextDouble()*w,y=random.NextDouble()*h,r=random.NextDouble()*1.04;
                dc.DrawEllipse(Artwork.Ink(i%6==0?"#AFD9F1FF":"#57D9F1FF"),null,new Point(x,y),r,r);
            }
            dc.PushTransform(new RotateTransform(-17,w*.73,h*.78));
            var planet=new Point(w*.62,h*1.64);
            for (int i=0;i<4;i++) {
                dc.DrawEllipse(null,new Pen(Artwork.Ink("#304CAAD7"),.8),planet,w*(.91+i*.085),h*(1.17+i*.12));
            }
            var haze=new RadialGradientBrush(Artwork.ColorOf(edge),Artwork.ColorOf("#001D4C79"));
            haze.GradientStops.Add(new GradientStop(Artwork.ColorOf(primary),.74));
            haze.GradientStops.Add(new GradientStop(Artwork.ColorOf(edge),.86));
            dc.DrawEllipse(haze,null,planet,w*1.04,h*.90);
            var core=new RadialGradientBrush(Artwork.ColorOf("#040C1C"),Artwork.ColorOf(primary));
            core.GradientStops.Add(new GradientStop(Artwork.ColorOf("#0B172D"),.85));
            core.GradientStops.Add(new GradientStop(Artwork.ColorOf(edge),1.01));
            dc.DrawEllipse(core,new Pen(Artwork.Ink(edge),1.5),planet,w*.90,h*.78);
            dc.Pop();
            if (w>500) dc.DrawRectangle(Wash("#CF071022","#0007132C",8),null,new Rect(0,0,w,h));
            dc.Pop();
        }

        BitmapSource View(int dpi) {
            var size=new Size(Wide,OptionsTall);
            root.Measure(size);root.Arrange(new Rect(size));root.UpdateLayout();
            var img=new RenderTargetBitmap((int)Wide*dpi,(int)OptionsTall*dpi,96*dpi,96*dpi,PixelFormats.Pbgra32);
            img.Render(root);
            return img;
        }
        void GalleryState(Page p) {
            OpenPanel(p);
            clock.Text="18:42";date.Text="пт, 14 авг";power.Text="⚡ 84%";
            volumeNumber.Text="62%";volume.Value=.62;volume.Opacity=1;volume.IsEnabled=mute.IsEnabled=true;
            if (p==Page.Music) {
                track.Text="Дорога к перевалу";artist.Text="Полевая запись";
                album.Source=new CroppedBitmap(night,new Int32Rect(515,0,390,390));
                play.Content=UI.Icon("pause",26,UI.Dark);
                timeline.Value=.42;elapsed.Text="01:37";remaining.Text="03:52";
                playerMeter.Update(.69,1.3,true);
            }
            if (p==Page.Stats) {
                SetGauge(cpuArc,cpuValue,.27);SetGauge(ramArc,ramValue,.46);
                ramDetail.Text="7,4 / 16 ГБ";statsOutput.Text="Наушники";uptimeValue.Text="3 ч 18 мин";
                foreach (var el in statsPage.Children)
                    if (el is TextBlock && ((TextBlock)el).Text.StartsWith("Потоки")) ((TextBlock)el).Text="Потоки  8";
            }
            if (p==Page.Files) {
                shelf.Items.Clear();
                shelf.Add(new[]{@"C:\Demo\План прогулки.pdf",@"C:\Demo\Восход.jpg",@"C:\Demo\Маршрут.gpx"});RefreshFiles();
            }
        }
        public void Gallery() {
            string docs=Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"../docs"));
            string frames=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"frames");
            prefs.Minutes=25;countdown.Reset(1500);watch=false;TimeMode();
            var button=Paint(332,62,2,delegate(DrawingContext dc) {
                dc.DrawRoundedRectangle(Wash("#9DF2FF","#65E3DA",8),null,new Rect(0,0,332,62),31,31);
                var ink=Artwork.Ink("#071F30");
                for (int i=0;i<4;i++)dc.DrawRectangle(ink,null,new Rect(29+(i%2)*12,20+(i/2)*12,10,10));
                Label(dc,"Скачать для Windows",67,15,21,"#071F30",true);
                dc.DrawGeometry(null,new Pen(ink,2.2){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round},
                    Geometry.Parse("M294 21 V36 M287 30 L294 37 301 30 M286 42 H302"));
            });
            SavePng(button,Path.Combine(docs,"download.png"));
            var scene=Paint(960,414,1,delegate(DrawingContext dc) {
                Backdrop(dc,960,414,0);
                dc.DrawImage(logo,new Rect(51,64,78,78));
                Label(dc,"Orbit",143,44,74,"#FFFFFF",true);
                Label(dc,"Островок для Windows",52,173,35,"#F5F8FF",true);
                Label(dc,"Управляй музыкой, запускай таймер",54,239,21,"#D1E6FA",false);
                Label(dc,"и переноси файлы между окнами.",54,271,21,"#D1E6FA",false);
                Label(dc,"Windows 10 / 11    ·    x64    ·    Бесплатно",54,347,16,"#79E5EF",true);
            });
            var names=new[]{"player","focus","files","system"};
            for (int i=0;i<4;i++) {
                GalleryState((Page)i);
                var shot=View(2);
                SavePng(Paint(458,398,2,delegate(DrawingContext dc) {
                    Backdrop(dc,458,398,i+1);
                    dc.DrawImage(shot,new Rect(32,32,Wide,OptionsTall));
                }),Path.Combine(docs,names[i]+".png"));
            }
            prefs.Brain="Qwen3.5-4B";AssistantStatus(null);
            GalleryState(Page.Agent);
            phraseBox.Text="Открой Telegram и отправь Роману «Привет, как дела?»";
            var mascotFrames=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"orbi");
            Directory.CreateDirectory(mascotFrames);
            var halo=Paint(680,384,1,delegate(DrawingContext dc){Backdrop(dc,680,384,2);});
            for(int f=0;f<120;f++) {
                bool full=f>=48;
                var art=new Orbi();
                art.Set(full,f<32?Orbi.Mood.Ready:f<48?Orbi.Mood.Listening:f<98?Orbi.Mood.Planning:Orbi.Mood.Done,false);
                art.Frame(f/20.0);
                art.Measure(new Size(360,121));art.Arrange(new Rect(0,0,360,121));art.UpdateLayout();
                var frame=new RenderTargetBitmap(720,242,192,192,PixelFormats.Pbgra32);
                frame.Render(art);
                SavePng(Paint(680,384,1,delegate(DrawingContext dc) {
                    dc.DrawImage(halo,new Rect(0,0,680,384));
                    Label(dc,"Орби",33,20,23,"#F5F8FF",true);
                    Label(dc,full?"ВСЕЛЕННАЯ":"ОСТРОВОК",520,29,15,full?"#DACBFF":"#93F6FF",true);
                    dc.DrawImage(frame,new Rect(13,65,654,220));
                    Label(dc,full?"Задачи в приложениях":"Команды островка",35,275,32,"#FFFFFF",true);
                    Label(dc,full?"Выбери модель под свой компьютер":"Orbit Mini уже внутри",36,327,19,"#C5E7FF",false);
                }),Path.Combine(mascotFrames,f.ToString("D3")+".png"));
            }
            for(int i=0;i<2;i++) {
                if (i==1) {
                    CheckWindowPlan();
                }
                var shot=View(2);
                SavePng(Paint(458,544,2,delegate(DrawingContext dc) {
                    Backdrop(dc,458,544,i+1);
                    dc.DrawImage(shot,new Rect(32,32,Wide,OptionsTall));
                }),Path.Combine(docs,i==0?"agent.png":"draft.png"));
            }
            GalleryState(Page.Time);
            prefs.Brain="mini";
            GalleryState(Page.Agent);EditCommand();
            phraseBox.Text="Засеки 12 минут";
            var mini=View(2);
            SavePng(Paint(458,544,2,delegate(DrawingContext dc) {
                Backdrop(dc,458,544,2);dc.DrawImage(mini,new Rect(32,32,Wide,OptionsTall));
            }),Path.Combine(docs,"mini.png"));
            ClosePanel();
            var current=new Center(this);
            var example=new Skill {Name="Время писать",Code="volume:20|timer:25",Enabled=true};
            Book.Items.Add(example);
            prefs.LearnSkills=true;
            foreach(Section section in new[]{Section.Models,Section.Skills,Section.Updates}) {
                var shot=RenderCenter(current,section,2);
                SavePng(Paint(970,736,2,delegate(DrawingContext dc) {
                    Backdrop(dc,970,736,(int)section+1);
                    dc.DrawImage(shot,new Rect(40,40,890,656));
                }),Path.Combine(docs,section.ToString().ToLowerInvariant()+".png"));
            }
            current.Close();
            var skillFrames=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"skills");
            Directory.CreateDirectory(skillFrames);
            var panel=Paint(680,384,1,delegate(DrawingContext dc){
                Backdrop(dc,680,384,1);
                Label(dc,"Orbit",37,33,23,"#F5F8FF",true);
                Label(dc,"Новый навык",36,78,36,"#FFFFFF",true);
                Label(dc,"Три повтора. Теперь можно сказать «Время писать».",38,136,18,"#D5E4F9",false);
            });
            compactText.Text="18:42";
            var sw=new Spring(156);var sh=new Spring(42);
            for(int i=0;i<100;i++) {
                if(i==13) {SkillCreated(example);sw.Target=306;sh.Target=66;}
                if(i==86) {ClearBanner();sw.Target=156;sh.Target=42;}
                sw.Step(1.0/20,true);sh.Step(1.0/20,true);
                width.Value=sw.Value;height.Value=sh.Value;LayoutSurface();
                var view=View(1);
                var frame=Paint(680,384,1,delegate(DrawingContext dc){
                    dc.DrawImage(panel,new Rect(0,0,680,384));
                    dc.DrawImage(view,new Rect(143,Math.Round(223-sh.Value*.5),Wide,OptionsTall));
                    double t=Math.Max(0,Math.Min(1,Math.Min((i-24)/10.0,(81-i)/8.0)));
                    dc.PushOpacity(t);
                    dc.DrawRoundedRectangle(Artwork.Ink("#CB101729"),null,new Rect(116,286,448,53),17,17);
                    Label(dc,"Громкость 20%",144,300,17,"#9AF0D1",true);
                    Label(dc,"+",318,300,17,"#E6E7FF",true);
                    Label(dc,"Таймер на 25 мин",385,300,17,"#BCA6FF",true);
                    dc.Pop();
                });
                SavePng(frame,Path.Combine(skillFrames,i.ToString("000")+".png"));
            }
            Book.Clear();prefs.LearnSkills=false;
            GalleryState(Page.Time);
            ClosePanel();
            compactText.Text="18:42";
            const double mid=207;
            var openSpring=new Spring(0);var wSpring=new Spring(156);var hSpring=new Spring(42);
            for(int i=0;i<204;i++) {
                if (i==19 || i==114) {
                    GalleryState(i==19?Page.Time:Page.Music);
                    openSpring.Target=1;wSpring.Target=Wide;hSpring.Target=Tall;
                }
                if (i==78 || i==181) {
                    ClosePanel(); compactText.Text="18:42";
                    openSpring.Target=0;wSpring.Target=156;hSpring.Target=42;
                }
                if (i>=42 && i<78) {
                    readout.Text=i>=66?"24:59":"25:00";
                    if (i==42) start.Content=UI.Icon("pause",25,UI.Dark);
                }
                if (i>=114 && i<181) {
                    playerMeter.Update(.76,i*.05,true);
                    timeline.Value=.42+(i-114)/(24.0*232);elapsed.Text="01:"+((int)(37+(i-114)/24)).ToString();
                }
                openSpring.Step(1.0/24,true);wSpring.Step(1.0/24,true);hSpring.Step(1.0/24,true);
                openness.Value=openSpring.Value;width.Value=wSpring.Value;height.Value=hSpring.Value;
                LayoutSurface();
                var view=View(1);
                var frame=Paint(960,414,1,delegate(DrawingContext dc) {
                    dc.DrawImage(scene,new Rect(0,0,960,414));
                    dc.DrawImage(view,new Rect(514,Math.Round(mid-height.Value*.5),Wide,OptionsTall));
                });
                SavePng(frame,Path.Combine(frames,i.ToString("000")+".png"));
            }
        }
    }
}
