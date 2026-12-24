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

        static BitmapSource Raster(FrameworkElement element,double w,double h,int scale) {
            var size=new Size(w,h);
            element.Measure(size);element.Arrange(new Rect(size));element.UpdateLayout();
            var img=new RenderTargetBitmap((int)w*scale,(int)h*scale,96*scale,96*scale,PixelFormats.Pbgra32);
            img.Render(element);img.Freeze();return img;
        }
        BitmapSource View(int dpi=2) {
            var img=Raster(root,stage.Width,stage.Height,dpi);
            int x=Math.Max(0,(int)Math.Round(Canvas.GetLeft(surface)*dpi));
            int y=Math.Max(0,(int)Math.Round(Canvas.GetTop(surface)*dpi));
            int w=Math.Min(img.PixelWidth-x,(int)Math.Round(width.Value*dpi));
            int h=Math.Min(img.PixelHeight-y,(int)Math.Round(height.Value*dpi));
            var cropped=new CroppedBitmap(img,new Int32Rect(x,y,w,h));cropped.Freeze();return cropped;
        }
        static void DrawPanelShot(DrawingContext dc,BitmapSource src,double x,double y,double w,double h) {
            for(int i=1;i<=9;i++)
                dc.DrawRoundedRectangle(Artwork.Ink("#0901020A"),null,new Rect(x-i*1.25,y+7-i,w+2.5*i,h+i*2),28+i,28+i);
            dc.DrawImage(src,new Rect(x,y,w,h));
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
        static double Ease(double value) {
            double x=Math.Min(1,Math.Max(0,value));return x*x*(3-2*x);
        }
        static void Pointer(DrawingContext dc,double x,double y,double pulse) {
            dc.PushTransform(new TranslateTransform(x,y));
            if(pulse>0) dc.DrawEllipse(Artwork.Ink("#247DEDF7"),new Pen(Artwork.Ink("#A17DEDF7"),1.5),new Point(),pulse*24,pulse*24);
            dc.DrawGeometry(Artwork.Ink("#FEFFFF"),new Pen(Artwork.Ink("#0B1122"),1.7){LineJoin=PenLineJoin.Round},
                Geometry.Parse("M0,0 L20,13 L12,15 L17,25 13,27 8,17 2,23 Z"));
            dc.Pop();
        }
        void WriteTour(string rootPath,bool smooth=false) {
            NewChat();OpenPanel(Page.Agent);EditCommand();StartTour(false);
            var backdrop=Paint(784,540,1,dc=>Backdrop(dc,784,540,1));
            string[] headings={"Просто спроси","Скажи вслух","Выбери модель","Дай поручение","Загляни в меню","Подстрой окно"};
            string[] first={"Начни с одной фразы.","Диктуй без интернета","Узнай, что подходит","Проверь следующий шаг","Виджеты и настройки","Перемести островок"};
            string[] second={"Орби подскажет дальше.","после загрузки голоса.","твоему компьютеру.","и подтверди действие.","живут под кнопкой «…».","или растяни чат за угол."};
            int frames=smooth?60:30;
            double rate=smooth?25:12;
            for(int i=0;i<6*frames;i++) {
                double position=i/(double)frames;
                int n=(int)position;
                double local=position-n;
                // Keep the full motion, condense only the pauses in the web preview.
                var elapsed=smooth?n*StepSeconds+local*2.4+(StepSeconds-2.4)*Ease((local-.5)*8):position*StepSeconds;
                planet.Frame(i/rate);headerPlanet.Frame(i/rate);TourFrame(elapsed);
                var tip=tourPointer.Tip;
                planet.AdvancePose(1d/rate,Orbi.Target(tip.X-180,tip.Y-130,120));
                headerPlanet.AdvancePose(1d/rate,Orbi.Target(tip.X-19,tip.Y-32,70));
                var shot=View();
                var frame=Paint(784,540,1,delegate(DrawingContext dc) {
                    dc.DrawImage(backdrop,new Rect(0,0,784,540));
                    dc.DrawImage(logo,new Rect(45,53,40,40));Label(dc,"Orbit",93,50,29,"#FFFFFF",true);
                    Label(dc,"0"+(n+1)+"   /   06",48,177,16,"#9BEAF5",true);
                    Label(dc,headings[n],45,205,36,"#FFFFFF",true);
                    Label(dc,first[n],49,279,19,"#E2EAF9",false);
                    Label(dc,second[n],49,309,19,"#E2EAF9",false);
                    for(int j=0;j<6;j++) dc.DrawRoundedRectangle(Artwork.Ink(j<=n?"#7CF1E9":"#464568"),null,new Rect(49+45*j,464,38,5),2.5,2.5);
                    DrawPanelShot(dc,shot,418,21,Wide*.825,AssistantTall*.825);
                });
                SavePng(frame,Path.Combine(rootPath,smooth?"guide-frames":"tour-frames",i.ToString("000")+".png"));
            }
            EndTour();ClosePanel();
        }
        void WriteLooks(string docs) {
            var badges=new BitmapSource[CoverNames.Length];
            prefs.ShowTrack=false;prefs.MusicLook=0;prefs.KeepPaused=false;
            SyncQuick(true,true,CoverDemo,"Полюс","Автор");
            for(int i=0;i<badges.Length;i++) {
                prefs.CoverStyle=i;Rebuild();Settle();DrawProgress(.68);
                badges[i]=View(5);
            }
            SavePng(Paint(760,248,2,delegate(DrawingContext dc) {
                dc.PushClip(new RectangleGeometry(new Rect(0,0,760,248),21,21));
                Backdrop(dc,760,314,1);
                dc.Pop();
                for(int i=0;i<badges.Length;i++) {
                    int cx=150+230*i;
                    for(int j=1;j<=16;j++) dc.DrawEllipse(Artwork.Ink("#0901020A"),null,new Point(cx,105),56+j,56+j);
                    dc.DrawImage(badges[i],new Rect(cx-59,39,118,118));
                    var font=new Typeface(new FontFamily("Segoe UI"),FontStyles.Normal,FontWeights.SemiBold,FontStretches.Normal);
                    var name=new FormattedText(CoverNames[i],Russian,FlowDirection.LeftToRight,font,21,Artwork.Ink("#F8F9FF"),1);
                    dc.DrawText(name,new Point(cx-name.Width*.5,181));
                }
            }),Path.Combine(docs,"looks-21.png"));
            SyncQuick(false,false,null,"","");
        }
        void WriteMusic(string rootPath) {
            var backdrop=Paint(760,460,1,dc=>Backdrop(dc,760,460,0));
            prefs.MusicLook=0;prefs.HoverTitle=false;prefs.TrackIntro=0;prefs.ShowTrack=prefs.QuickMusic=true;
            var art=CoverDemo;
            SyncQuick(true,true,art,"Дорога к перевалу","Полевая запись");
            bannerIcon.Child=new Image {Source=art,Width=40,Height=40,Clip=new RectangleGeometry(new Rect(0,0,40,40),10,10)};
            for(int i=0;i<132;i++) {
                double t=i/15d;
                if(i==26) ClearBanner();
                if(i==53) QuickEnter();
                if(i==100) {QuickExit(false);GalleryState(Page.Music);}
                DrawProgress(.35+i*.0022);
                if(i==70) FillQuick(false,art,"Дорога к перевалу","Полевая запись");
                if(i==79) FillQuick(true,art,"Дорога к перевалу","Полевая запись");
                if(i>=84 && i<100) MusicHighlight(Ease((i-84)/15d));
                if(i>=26 && i<34) {double f=Ease((i-25)/8d);width.Value=306-254*f;height.Value=66-14*f;LayoutSurface();}
                if(i>=53 && i<60) {double f=Ease((i-52)/7d);width.Value=52+314*f;height.Value=52+8*f;LayoutSurface();}
                if(i>=100 && i<108) {double f=Ease((i-99)/8d);width.Value=366+28*f;height.Value=60+274*f;openness.Value=f;LayoutSurface();}
                double approach=Ease((i-32)/19.0),keys=Ease((i-54)/12.0),trackArea=Ease((i-78)/8.0),below=Ease((i-101)/12.0);
                double x=655-127*approach-102*keys+132*trackArea-27*below,y=363-131*approach+30*below-22*Math.Sin(Math.PI*keys);
                miniPlanet.Frame(t);miniPlanet.AdvancePose(1d/15,Orbi.Target(x-677,y-227,64));
                panelPlanet.Frame(t);panelPlanet.AdvancePose(1d/15,Orbi.Target(x-682,y-88,64));
                var shot=View(2);
                int step=i<26?0:i<53?1:i<82?2:i<100?3:4;
                string[] titles={"Новый трек","Только обложка","Пауза и стрелки","Подержи курсор","Полный плеер"};
                string[] notes={"Название появится в начале.","Кольцо покажет прогресс.","Наведи мышь на обложку.","Над обложкой идёт отсчёт.","Перематывай и меняй звук."};
                var frame=Paint(760,460,1,delegate(DrawingContext dc){
                    dc.DrawImage(backdrop,new Rect(0,0,760,460));
                    dc.DrawImage(logo,new Rect(38,33,38,38));Label(dc,"Orbit",84,30,27,"#FFFFFF",true);
                    Label(dc,"Музыка",42,157,17,"#86EEF3",true);
                    Label(dc,titles[step],39,193,29,"#FFFFFF",true);
                    Label(dc,notes[step],42,249,16,"#E0EFFF",false);
                    double w=shot.PixelWidth*.5,h=shot.PixelHeight*.5;
                    DrawPanelShot(dc,shot,527-w/2,227-h/2,w,h);
                    if(i>=30 && i<117) {
                        double pulse=i>=68 && i<73?(i-67)/5d:i>=77 && i<=81?(i-76)/5d:0;
                        Pointer(dc,x,y,pulse);
                    }
                });
                SavePng(frame,Path.Combine(rootPath,"music-frames",i.ToString("000")+".png"));
            }
            SyncQuick(false,false,null,"","");ClosePanel();
        }
        void ArchiveGallery() {
            string rootPath=AppDomain.CurrentDomain.BaseDirectory;
            string docs=Path.GetFullPath(Path.Combine(rootPath,"../docs"));
            prefs.Minutes=25;countdown.Reset(1500);watch=false;TimeMode();
            prefs.Bottom=false;prefs.Anchor=.5;prefs.Appearance=0;prefs.Scale=0;prefs.Accent=0;
            prefs.Brain="mini";prefs.LearnSkills=true;
            Rebuild();
            var badge=new Orbi(true);badge.Set(false,Orbi.Mood.Ready,false);
            SavePng(Raster(badge,60,44,6),Path.Combine(docs,"orbi-badge-21.png"));
            NewChat();GalleryState(Page.Agent);
            planet.Frame(1.25);
            planet.AdvancePose(.5,Orbi.Target(-100,20,124));
            headerPlanet.AdvancePose(.32,Orbi.Target(-190,180,64));
            var chat=View(2);
            SavePng(Paint(462,672,2,delegate(DrawingContext dc) {
                Backdrop(dc,462,672,1);DrawPanelShot(dc,chat,34,34,Wide,AssistantTall);
            }),Path.Combine(docs,"chat-21.png"));
            SavePng(Paint(1040,576,2,delegate(DrawingContext dc) {
                Backdrop(dc,1040,576,0);
                dc.DrawImage(logo,new Rect(58,61,73,73));
                Label(dc,"Orbit",149,43,65,"#FFFFFF",true);
                dc.DrawRoundedRectangle(Artwork.Ink("#3547CFF8"),null,new Rect(327,76,80,40),20,20);
                Label(dc,ReleaseInfo.Version,344,81,18,"#90F4F4",true);
                Label(dc,"Привет,",56,183,59,"#F7FBFF",true);
                Label(dc,"я Орби",56,255,63,"#8DF3F5",true);
                Label(dc,"Пиши или говори на русском.",60,368,22,"#E3EDFF",false);
                Label(dc,"Помогу настроить Orbit на твоём ПК.",60,402,22,"#E3EDFF",false);
                Label(dc,"Windows 10 и 11    ·    x64    ·    Бесплатно",60,492,17,"#9AE9F5",true);
                DrawPanelShot(dc,chat,629,31,Wide*.85,AssistantTall*.85);
            }),Path.Combine(docs,"hero-21.png"));
            NewChat();Request("Хочу сделать 3D-модель");var creative=View();
            NewChat();Request("Почему компьютер тормозит?");var lag=View();
            SavePng(Paint(906,682,2,delegate(DrawingContext dc) {
                Backdrop(dc,906,682,2);
                DrawPanelShot(dc,creative,42,38,Wide,AssistantTall);
                DrawPanelShot(dc,lag,470,38,Wide,AssistantTall);
            }),Path.Combine(docs,"tips-21.png"));
            NewChat();Request("Настрой всё под меня");var setup=View();
            NewChat();Request("Подбери модель");var suggested=View();
            SavePng(Paint(906,682,2,delegate(DrawingContext dc) {
                Backdrop(dc,906,682,1);
                DrawPanelShot(dc,setup,42,38,Wide,AssistantTall);
                DrawPanelShot(dc,suggested,470,38,Wide,AssistantTall);
            }),Path.Combine(docs,"guide-21.png"));
            NewChat();ClosePanel();
            var names=new[]{"player-21","focus-21","files-21","system-21"};
            for(int i=0;i<4;i++) {
                GalleryState((Page)i);
                var shot=View();
                SavePng(Paint(458,398,2,delegate(DrawingContext dc){
                    Backdrop(dc,458,398,i+1);DrawPanelShot(dc,shot,32,32,Wide,Tall);
                }),Path.Combine(docs,names[i]+".png"));
            }
            ClosePanel();
            var current=new Center(this);
            var example=new Skill {Name="Время писать",Code="volume:20|timer:25",Enabled=true};
            Book.Items.Add(example);
            foreach(Section section in new[]{Section.Models,Section.Skills,Section.Appearance,Section.Performance,Section.Player,Section.Shield}) {
                if(section==Section.Shield) {
                    var src=new CaptureSource();
                    var sample=Masker.Snapshot(src,true,new System.Drawing.Rectangle[0],System.Threading.CancellationToken.None);
                    shield=new Shield {Source=src,Frame=sample,Status="Учебный пример   ·   маски наложены"};
                }
                var shot=RenderCenter(current,section,2);
                string name=section==Section.Models?"catalog":section==Section.Player?"controls":section.ToString().ToLowerInvariant();
                SavePng(Paint(970,736,2,delegate(DrawingContext dc) {
                    Backdrop(dc,970,736,(int)section%4+1);
                    DrawPanelShot(dc,shot,40,40,890,656);
                }),Path.Combine(docs,name+"-21.png"));
            }
            shield=null;current.Close();
            WriteGaze(docs);
            WriteLive(rootPath);
            WriteLayout(rootPath,docs);
            WriteTour(rootPath);
            WriteSignals(rootPath);
            WriteMusic(rootPath);
            WriteLooks(docs);
        }
    }
}
