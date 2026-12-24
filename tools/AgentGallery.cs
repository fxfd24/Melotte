// Release illustrations use the real controls and a fictional messaging
// surface drawn on an off-screen WPF visual. No applications or captures.
using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Orbit {
    partial class Island {
        const string DemoBody="Встречаемся в пять?";
        const string DemoRequest="Открой в приложении Пример чат „Роман“ и отправь сообщение „Встречаемся в пять?“";
        const int W22=896,H22=524;
        public void Gallery() {
            string rootPath=AppDomain.CurrentDomain.BaseDirectory;
            string docs=Path.GetFullPath(Path.Combine(rootPath,"../docs"));
            prefs.Bottom=false;prefs.Floating=false;prefs.Anchor=.5;prefs.Appearance=0;prefs.Scale=0;prefs.Accent=0;
            prefs.Animate=true;prefs.AnimateOrbi=true;prefs.Brain="mini";prefs.LearnSkills=true;
            Rebuild();NewChat();GalleryState(Page.Agent);
            SetChatDimensions(394,604);ZoomChat(100);
            ReviewIllustration(rootPath,docs,"В приложении Пример отправь ❤️ в чат „Роман“","❤️","message-221.png",false);
#if ARCHIVE21
            prefs.Brain="mini";Rebuild();NewChat();GalleryState(Page.Agent);
            planet.Frame(1.25);
            planet.AdvancePose(.5,Orbi.Target(-100,20,124));
            headerPlanet.AdvancePose(.32,Orbi.Target(-190,180,64));
            var chat=View(2);
            SavePng(Paint(1040,576,2,delegate(DrawingContext dc) {
                Backdrop(dc,1040,576,0);
                dc.DrawImage(logo,new Rect(58,57,73,73));
                Label(dc,"Orbit",149,38,65,"#FFFFFF",true);
                dc.DrawRoundedRectangle(Artwork.Ink("#3547CFF8"),null,new Rect(327,71,84,40),20,20);
                Label(dc,ReleaseInfo.Version,344,76,18,"#90F4F4",true);
                Label(dc,"Твой агент",56,171,62,"#F7FBFF",true);
                Label(dc,"для Windows",56,242,65,"#8DF3F5",true);
                Label(dc,"Попроси Орби помочь в программе.",60,368,22,"#E3EDFF",false);
                Label(dc,"Он покажет, что собирается сделать.",60,402,22,"#E3EDFF",false);
                Label(dc,"Windows 10 и 11    ·    x64    ·    Бесплатно",60,492,17,"#9AE9F5",true);
                DrawPanelShot(dc,chat,629,31,Wide*.85,AssistantTall*.85);
            }),Path.Combine(docs,"hero-22.png"));
            WriteTour(rootPath,true);
            ReviewIllustration(rootPath,docs,DemoRequest,DemoBody,"review-22.png",true);
            ArchiveGallery();
#endif
        }
        void ReviewIllustration(string rootPath,string docs,string request,string body,string output,bool animate) {
            var text=new TaskText(request);
            if(!text.ExactDraft || text.Payload!=body || text.Recipient!="Роман")
                throw new InvalidDataException("Sample command does not match the preview.");
            prefs.Brain="Qwen3.5-4B";Rebuild();GalleryState(Page.Agent);EditCommand();
            var app=new DeskApp {Name="Пример",Window=new IntPtr(1),Pid=1,Started=1};
            var run=flight=new Flight {Step=1,Escape=true,Opening=true};
            var open=new DeskAction {Op=Operation.Open,App=app};
            Review("Шаг 1   ·   Доступ к окну",ApprovalBody(open,request,"",""),ApprovalNote(open,request),AuthorizeLabel(open,request),Orbi.Mood.Review);
            Settle();var access=View();
            run.Opening=false;run.Briefed=true;run.Step=4;
            var confirm=DemoConfirmation(app,request,body);
            SavePng(Paint(928,596,2,delegate(DrawingContext dc) {
                Backdrop(dc,928,596,1);
                Label(dc,"01",48,40,22,"#9AF6F0",true);
                Label(dc,"Дай доступ",96,33,30,"#FFFFFF",true);
                Label(dc,"02",486,40,22,"#9AF6F0",true);
                Label(dc,"Сверь текст",534,33,30,"#FFFFFF",true);
                DrawPanelShot(dc,access,48,100,Wide,access.PixelHeight/2.0);
                DrawPanelShot(dc,confirm,486,100,Wide,confirm.PixelHeight/2.0);
            }),Path.Combine(docs,output));
            if(animate) WriteActivity(rootPath,run,confirm);
            StopFlight();run.Stop.Dispose();EditCommand();ClosePanel();
        }
        BitmapSource DemoConfirmation(DeskApp app,string request,string body) {
            var window=new Scene {App=app,Title="Роман"};
            var note=new ControlView {Key="editor",Name="Сообщение…",Edit=true,Enabled=true,Value=body};
            window.Controls.Add(note);
            var grant=new WindowPermit(app,request,false);
            grant.Record(new DeskAction {View=window,Item=note,Op=Operation.Type,Argument=body});
            var action=new DeskAction {View=window,Op=Operation.Click,Item=new ControlView {Enabled=true,Name="Отправить",Clickable=true}};
            Review("Отправить сообщение?",ApprovalBody(action,request,"","",grant),
                "Проверь адресата и текст. Орби нажмёт «Отправить» один раз.","Отправить",Orbi.Mood.Review);
            Settle();return View();
        }
        static BitmapSource DemoWindow(bool open,bool filled) {
            return Paint(384,432,2,delegate(DrawingContext dc) {
                var outline=new Pen(Artwork.Ink("#52617E"),1);
                var rule=new Pen(Artwork.Ink("#2E3A54"),1);
                dc.DrawRoundedRectangle(Artwork.Ink("#111B2E"),outline,new Rect(1,1,382,430),24,24);
                dc.DrawLine(rule,new Point(1,68),new Point(383,68));
                if(open) {
                    var p=new Pen(Artwork.Ink("#B0D5F5"),2);
                    dc.DrawLine(p,new Point(22,34),new Point(37,34));
                    dc.DrawLine(p,new Point(22,34),new Point(29,27));
                    dc.DrawLine(p,new Point(22,34),new Point(29,41));
                    DemoInitial(dc,78,34,"Р",0);
                    Label(dc,"Роман",111,10,19,"#FFFFFF",true);
                    Label(dc,"Пример",111,37,14,"#92B3D8",false);
                    for(int i=0;i<3;i++) dc.DrawEllipse(Artwork.Ink("#A3BFE8"),null,new Point(338+i*9,34),2,2);
                    Label(dc,"Сегодня",165,179,14,"#86A0CC",false);
                    dc.DrawRoundedRectangle(Artwork.Ink("#22324E"),null,new Rect(22,240,272,73),17,17);
                    Label(dc,"Во сколько собираемся?",38,253,18,"#F3F7FF",false);
                    Label(dc,"16:28",234,287,13,"#95B5DE",false);
                    dc.DrawRoundedRectangle(Artwork.Ink("#1D2941"),new Pen(Artwork.Ink(filled?"#6193D2":"#314666"),1),
                        new Rect(16,354,352,60),22,22);
                    Label(dc,filled?DemoBody:"Сообщение…",33,371,18,filled?"#FFFFFF":"#93A8C6",false);
                    dc.DrawEllipse(Artwork.Ink(filled?"#76DAFF":"#344662"),null,new Point(338,384),21,21);
                    var ink=new Pen(Artwork.Ink(filled?"#0B1934":"#B4C7E4"),2.3) {StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
                    dc.DrawLine(ink,new Point(338,375),new Point(338,392));
                    dc.DrawLine(ink,new Point(338,375),new Point(331,382));
                    dc.DrawLine(ink,new Point(338,375),new Point(345,382));
                } else {
                    Label(dc,"Пример",25,17,23,"#F6F9FF",true);
                    Label(dc,"Сообщения",261,24,15,"#9DB4D5",false);
                    dc.DrawRoundedRectangle(Artwork.Ink("#202D46"),null,new Rect(20,88,344,43),16,16);
                    var glass=new Pen(Artwork.Ink("#A5B9DA"),1.7);
                    dc.DrawEllipse(null,glass,new Point(44,108),6.5,6.5);
                    dc.DrawLine(glass,new Point(49,113),new Point(55,119));
                    Label(dc,"Поиск",68,97,17,"#A6BAD7",false);
                    var names=new[]{"Роман","Проект","Книжный клуб"};
                    for(int n=0;n<3;n++) {
                        int y=184+86*n;
                        DemoInitial(dc,49,y,names[n].Substring(0,1),n);
                        Label(dc,names[n],88,y-24,18,"#FFFFFF",true);
                        Label(dc,new[]{"16:28","15:03","13:49"}[n],316,y-19,13,"#9FB3D3",false);
                        dc.DrawRoundedRectangle(Artwork.Ink("#2A3A54"),null,new Rect(90,y+11,180-n*31,7),3.5,3.5);
                        if(n<2) dc.DrawLine(rule,new Point(88,y+44),new Point(364,y+44));
                    }
                }
            });
        }
        static void DemoInitial(DrawingContext dc,int x,int y,string text,int style) {
            Brush color=style==0?Wash("#4E9EDD","#5F4CC6",41):style==1?Wash("#0396AA","#2658A4",58):Wash("#9550BA","#CE6C96",36);
            dc.DrawEllipse(color,null,new Point(x,y),23,23);
            Label(dc,text,x-7,y-14,20,"#F8F9FF",true);
        }
        void WriteActivity(string rootPath,Flight run,BitmapSource confirm) {
            var backdrop=Paint(W22,H22,1,dc=>Backdrop(dc,W22,H22,0));
            var perimeter=Paint(W22,H22,1,dc=>AgentEdge.Paint(dc,new Rect(0,0,W22,H22),true));
            var list=DemoWindow(false,false);var empty=DemoWindow(true,false);var message=DemoWindow(true,true);
            var marker=new AgentMarker();
            const int originX=40,originY=48,chatX=470,chatY=46;
            const double scale=.94;
            var center=new Point(originX+36*scale,originY+32*scale);
            var row=new Point(chatX+162,chatY+181);
            var line=new Point(chatX+25,chatY+406);
            var submit=new Point(chatX+338,chatY+384);
            for(int i=0;i<220;i++) {
                bool reviewing=i>=155;
                int step=i<60?2:i<122?3:4;
                bool acting=i>=15 && i<60 || i>=79 && i<110;
                run.Step=step;
                string status=step==2?(acting?"Открыть «Роман»":"Читаю окно…"):
                    step==3?(acting?"Ввести в «Сообщение…»":"Проверяю адресата…"):"Проверяю перед отправкой…";
                Busy(run,status,acting?Orbi.Mood.Acting:Orbi.Mood.Looking);Settle();
                double t=i/25.0;
                double amount=Ease((i-13)/30.0);
                double second=Ease((i-75)/24.0);
                double third=Ease((i-128)/19.0);
                var target=RingPointer.At(RingPointer.At(RingPointer.At(center,row,amount),line,second),submit,third);
                double morph=Math.Min(1,Math.Max(0,(i-11)/22.0));
                double pulse=i>=43 && i<52?(i-43)/9d:i>=99 && i<108?(i-99)/9d:-1;
                workPlanet.Departure=Ease(morph/.2);workPlanet.Frame(t);
                workPlanet.AdvancePose(.04,Orbi.Target(target.X-center.X,target.Y-center.Y,65));
                var progress=View();
                marker.Draw(morph,pulse,scale);
                var art=Raster(marker,112,112,2);
                var frame=Paint(W22,H22,1,delegate(DrawingContext dc) {
                    dc.DrawImage(backdrop,new Rect(0,0,W22,H22));
                    dc.PushOpacity(Ease((220-i)/8d));
                    DrawPanelShot(dc,i<55?list:i<108?empty:message,chatX,chatY,384,432);
                    double blend=Ease((i-154)/7.0);
                    if(blend<1) {
                        dc.PushOpacity(1-blend);
                        DrawPanelShot(dc,progress,originX,originY,Wide*scale,136*scale);
                        Label(dc,"Действия",44,254,36,"#FFFFFF",true);
                        Label(dc,"Орби показывает каждый шаг.",46,323,19,"#BFD1E9",false);
                        Label(dc,"Перед отправкой он попросит",46,368,19,"#BFD1E9",false);
                        Label(dc,"сверить имя и текст.",46,397,19,"#BFD1E9",false);
                        dc.DrawImage(perimeter,new Rect(0,0,W22,H22));
                        if(i>11) dc.DrawImage(art,new Rect(target.X-56,target.Y-56,112,112));
                        dc.Pop();
                    }
                    if(reviewing) {
                        dc.PushOpacity(blend);
                        DrawPanelShot(dc,confirm,originX,originY+18*(1-blend),Wide*scale,confirm.PixelHeight*.5*scale);
                        dc.Pop();
                    }
                    dc.Pop();
                });
                SavePng(frame,Path.Combine(rootPath,"agent-frames",i.ToString("000")+".png"));
            }
        }
    }
}
