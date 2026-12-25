// Release illustrations use the actual offline WPF renderer and invented conversations.
using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Orbit {
    partial class Island {
        // Use the same small face for the web demo. The five columns are
        // horizontal directions, the last row is a blink.
        static void WriteGaze(string docs) {
            var badge=new Orbi(true);badge.Set(false,Orbi.Mood.Ready,false);
            var sheet=Paint(300,264,3,delegate(DrawingContext dc) {
                for(int y=0;y<6;y++) for(int x=0;x<5;x++) {
                    var eye=new Vector((x-2)*.5,y==5?0:(y-2)*.5);
                    if(eye.Length>1) eye.Normalize();
                    badge.AdvancePose(1,eye);badge.Frame(y==5?3.1:0);
                    dc.DrawImage(Raster(badge,60,44,3),new Rect(x*60,y*44,60,44));
                }
            });
            SavePng(sheet,Path.Combine(docs,"aylbi-gaze-23.png"));
        }
        static Brush Feather(double start,double end,double offset=0) {
            var b=new LinearGradientBrush(Colors.Transparent,Colors.Transparent,0);
            if(offset>0) b.GradientStops.Add(new GradientStop(Colors.Transparent,offset));
            b.GradientStops.Add(new GradientStop(Colors.White,start));
            b.GradientStops.Add(new GradientStop(Colors.White,end));
            b.Freeze();return b;
        }
        // Same renderer and activity panel as an active task. These fixtures
        // never start a model, enumerate applications, or send an input.
        void WriteSignals(string path) {
            var backdrop=Paint(784,408,1,delegate(DrawingContext dc) {
                Backdrop(dc,784,408,0);
                dc.DrawImage(logo,new Rect(328,33,38,38));Label(dc,"Айлби    /    Действия",375,36,21,"#D0E6FF",true);
            });
            var panel=UI.Box(null,0,0,313,408);panel.ClipToBounds=true;
            var softEdge=Feather(.085,.915);
            var face=UI.Put(panel,new Orbi(),-205,19);
            face.RenderTransform=new ScaleTransform(2,2);
            var cursor=UI.Put(panel,new RingPointer(UI.Colors[0]){Width=313,Height=408},0,0);
            var moods=new[]{Orbi.Mood.Looking,Orbi.Mood.Planning,Orbi.Mood.Acting,Orbi.Mood.Waiting};
            var titles=new[]{"Смотрю","Думаю","Делаю","Жду"};
            var notes=new[]{"Изучаю доступные элементы окна.","Выбираю следующий шаг.","Выполняю выбранное действие.","Проверяю, что изменилось в окне."};
            var details=new[]{"Читаю окно…","Выбираю следующий шаг…","Прокручиваю список…","Жду ответа приложения…"};
            NewChat();OpenPanel(Page.Agent);EditCommand();
            var run=flight=new Flight{Step=3,Escape=false};
            for(int i=0;i<184;i++) {
                int n=i/46;double time=i*.05;
                double amount=Math.Max(0,Math.Min(1,Math.Min((time-.28)/1.44,(9-time)/1.1)));
                Busy(run,details[n],moods[n]);Settle();
                workPlanet.Frame(time);ProgressFrame(amount);
                workPlanet.AdvancePose(.05,workPlanet.FocusPoint??new Vector(.5,.4));
                var shot=View();
                face.Set(false,moods[n],false);face.Frame(time);
                cursor.Frame(face,new Point(155,137+2*face.Lift),new Point(137,278),amount,2,64);
                face.AdvancePose(.05,face.FocusPoint??new Vector(.45,.28));
                var art=Raster(panel,313,408,2);
                var frame=Paint(784,408,1,delegate(DrawingContext dc) {
                    dc.DrawImage(backdrop,new Rect(0,0,784,408));
                    dc.PushOpacityMask(softEdge);
                    dc.DrawImage(art,new Rect(0,0,313,408));dc.Pop();
                    Label(dc,titles[n],326,91,44,"#9AF6F0",true);
                    Label(dc,notes[n],329,158,19,"#E1EDFF",false);
                    for(int j=0;j<4;j++) {
                        dc.DrawRoundedRectangle(Artwork.Ink("#3B5374"),null,new Rect(331+31*j,206,25,4),2,2);
                        if(j<=n) dc.DrawRoundedRectangle(Artwork.Ink("#88F6F1"),null,new Rect(331+31*j,206,j<n?25:25*(i%46+1)/46d,4),2,2);
                    }
                    DrawPanelShot(dc,shot,329,237,394,136);
                });
                SavePng(frame,Path.Combine(path,"states-frames",i.ToString("000")+".png"));
            }
            StopFlight();run.Stop.Dispose();NewChat();ClosePanel();
        }
        void WriteLive(string path) {
            var backdrop=Paint(760,374,1,delegate(DrawingContext dc) {
                Backdrop(dc,760,374,1);
                dc.DrawImage(logo,new Rect(39,30,39,39));
                Label(dc,"Atleyra",86,27,28,"#FFFFFF",true);
                Label(dc,"Привет,",39,106,42,"#FFFFFF",true);
                Label(dc,"я Айлби",39,157,48,"#92F5EE",true);
                Label(dc,"Слежу за указателем",41,248,18,"#E1EDFF",false);
                Label(dc,"и иногда моргаю.",41,275,18,"#E1EDFF",false);
            });
            var face=new Orbi();
            const int count=144;
            var softEdge=Feather(.31,.69,.20);
            for(int i=-18;i<count;i++) {
                double phase=i*2*Math.PI/count;
                double u=phase+.2*Math.Sin(phase*3);
                double dx=168*Math.Cos(u),dy=112*Math.Sin(2*u+.6);
                face.Frame((i+count)%count*2*Math.PI/(.88*count));
                face.AdvancePose(.05,Orbi.Target(dx,dy,58));
                if(i<0) continue;
                var art=Raster(face,360,121,3);
                var frame=Paint(760,374,1,delegate(DrawingContext dc) {
                    dc.DrawImage(backdrop,new Rect(0,0,760,374));
                    dc.PushOpacityMask(softEdge);
                    dc.DrawImage(art,new Rect(526-180*2.35,183-59*2.35,360*2.35,121*2.35));
                    dc.Pop();
                    Pointer(dc,526+dx,183+dy,0);
                });
                SavePng(frame,Path.Combine(path,"live-frames",i.ToString("000")+".png"));
            }
        }
        BitmapSource ExampleReply(string question,string answer) {
            NewChat();Ask(question);
            ChatBook.Current.Add(new Message(false,answer,"Локальная модель","model"));
            ChatPaint();
            return View();
        }
        void WriteLayout(string path,string docs) {
            OpenPanel(Page.Agent);EditCommand();
            NewChat();SetChatDimensions(394,604);ZoomChat(100);
            var recipe=ExampleReply("Как быстро приготовить салат?",RecipeSample);
            var code=ExampleReply("Как посчитать площадь круга в Python?",
                "### Площадь круга\nИспользуй `math.pi` для числа π.\n\n```python\nfrom math import pi\nr = 3\narea = pi * r ** 2\nprint(area)\n```\n\n> Для радиуса 3 получится примерно 28,27.");
            SavePng(Paint(906,682,2,delegate(DrawingContext dc) {
                Backdrop(dc,906,682,0);
                DrawPanelShot(dc,recipe,42,38,394,604);
                DrawPanelShot(dc,code,470,38,394,604);
            }),Path.Combine(docs,"format-23.png"));
            NewChat();SetChatDimensions(342,476);ToggleChatMenu();
            var menu=View();CloseChatMenu(false);
            SetChatDimensions(548,630);ZoomChat(120);
            var wide=ExampleReply("Как быстро приготовить салат?",RecipeSample);
            SavePng(Paint(993,704,2,delegate(DrawingContext dc){
                Backdrop(dc,993,704,1);
                DrawPanelShot(dc,menu,34,112,342,476);
                DrawPanelShot(dc,wide,410,37,548,630);
            }),Path.Combine(docs,"resize-23.png"));

            var backdrop=Paint(800,510,1,dc=>Backdrop(dc,800,510,0));
            NewChat();SetChatDimensions(342,476);ZoomChat(100);
            ExampleReply("Как подстроить окно?",
                "1. **Выбери место**\nПотяни за шапку чата в любую сторону.\n\n2. **Измени размер**\nПотяни за угол с тремя точками.\n\n"+
                "3. **Увеличь текст**\nЗажми `Ctrl` и покрути колесо мыши.");
            prefs.Floating=true;
            BitmapSource first=null;
            for(int i=0;i<136;i++) {
                double t=i/16.0;
                double move=Ease((i-15)/32.0),hand=Ease((i-48)/15.0),resize=Ease((i-68)/31.0);
                prefs.FloatX=.31+.69*move;prefs.FloatY=move;prefs.Bottom=move>.5;
                prefs.ChatWidth=342+(int)Math.Round(244*resize);
                prefs.ChatHeight=476+(int)Math.Round(212*resize);
                Relocate(true);Settle();
                double w=width.Value*.65,h=height.Value*.65;
                double x=302+(468-w)*map.X,y=29+(452-h)*map.Y;
                double mx=x+58-50*hand,my=y+21-13*hand;
                double from=1-Ease(i/13.0),exit=Ease((i-99)/16.0);
                mx+=68*from-42*exit;my+=98*from+77*exit;
                headerPlanet.Frame(t);
                headerPlanet.AdvancePose(1d/16,Orbi.Target(mx-(x+24),my-y-20,50));
                var shot=View();
                int step=i<49?0:i<102?1:2;
                var frame=Paint(800,510,1,delegate(DrawingContext dc) {
                    dc.DrawImage(backdrop,new Rect(0,0,800,510));
                    dc.DrawImage(logo,new Rect(35,32,38,38));Label(dc,"Atleyra",81,29,27,"#FFFFFF",true);
                    Label(dc,new[]{"01   Положение","02   Размер","03   Готово"}[step],36,159,16,"#85EDEF",true);
                    Label(dc,new[]{"За шапку","За угол","Как удобно"}[step],34,192,33,"#FFFFFF",true);
                    Label(dc,new[]{"Перенеси окно","Потяни за край","Atleyra запомнит"}[step],36,258,18,"#DFE9FA",false);
                    Label(dc,new[]{"в любую сторону.","с тремя точками.","размер и место."}[step],36,286,18,"#DFE9FA",false);
                    for(int j=0;j<3;j++) dc.DrawRoundedRectangle(Artwork.Ink(j<=step?"#7CF1E9":"#464568"),null,new Rect(37+52*j,448,44,4),2,2);
                    DrawPanelShot(dc,shot,x,y,w,h);
                    double pulse=i>=14 && i<=21?(i-13)/8d:i>=65 && i<73?(i-64)/8d:0;
                    Pointer(dc,mx,my,pulse);
                    if(i>=125) {
                        dc.PushOpacity(Ease((i-125)/10d));dc.DrawImage(first,new Rect(0,0,800,510));dc.Pop();
                    }
                });
                if(i==0) first=frame;
                SavePng(frame,Path.Combine(path,"layout-frames",i.ToString("000")+".png"));
            }
            DockAt(.5,false);SetChatDimensions(394,604);ZoomChat(100);NewChat();ClosePanel();
        }
    }
}
