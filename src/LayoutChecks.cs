using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Xml.Serialization;

namespace Orbit {
    partial class Island {
        void CheckNewLayout() {
            CheckWindowMap();
            CheckGaze();
            CheckMoving();
            CheckChatSize();
            CheckReplyFormatting();
            CheckSizeGuide();
            CheckConversation();
            CheckChatHints();
            CheckRing();
            CheckSettingsFlow();
            CheckProfileRecovery();
            CheckDrafts();
            NewChat();ClosePanel();
            CheckGreeting();
            DockAt(.5,false);prefs.FloatX=.5;prefs.FloatY=0;
            prefs.ChatWidth=394;prefs.ChatHeight=604;prefs.ChatZoom=100;
            prefs.AnimateOrbi=prefs.Animate=true;
            prefs.Appearance=0;prefs.Hover=false;prefs.Scale=0;Rebuild();
        }
        void CheckWindowMap() {
            var serializer=new XmlSerializer(typeof(Preferences));
            var legacy=(Preferences)serializer.Deserialize(new StringReader(
                "<Preferences><Bottom>true</Bottom><Anchor>0.85</Anchor><Scale>1</Scale><Animate>false</Animate></Preferences>"));
            legacy.ValidateLayout();
            Assert(legacy.Bottom && legacy.Anchor==.85 && !legacy.Floating && !legacy.Animate && legacy.AnimateOrbi &&
                legacy.ChatWidth==394 && legacy.ChatHeight==604 && legacy.ChatZoom==100,"Existing dock, motion and default layout survive migration");
            var old=new WindowMap(legacy,new Rect(-1024,56,1024,696));
            Assert(old.Y==1 && old.X==1 && old.Scale==1,"Legacy docking at the right boundary");
            legacy.Floating=true;legacy.FloatX=.35;legacy.FloatY=.72;legacy.ChatWidth=590;legacy.ChatHeight=783;legacy.ChatZoom=140;
            using(var buffer=new MemoryStream()) {
                serializer.Serialize(buffer,legacy);buffer.Position=0;
                var restored=(Preferences)serializer.Deserialize(buffer);
                restored.ValidateLayout();
                Assert(restored.Floating && restored.FloatX==.35 && restored.FloatY==.72 && restored.Bottom &&
                    restored.ChatWidth==590 && restored.ChatHeight==783 && restored.ChatZoom==140,"Window settings persist");
            }
            legacy.FloatY=Double.NaN;legacy.FloatX=-1;legacy.ChatWidth=Int32.MaxValue;legacy.ChatHeight=-700;legacy.ChatZoom=94;
            legacy.ValidateLayout();
            Assert(!legacy.Floating && legacy.ChatWidth==394 && legacy.ChatHeight==604 && legacy.ChatZoom==100,"Corrupt geometry is reset");
            var areas=new[]{new Rect(0,0,1920,1040),new Rect(-1280,-100,1280,696),new Rect(81,0,1024,568),
                new Rect(0,-450,800,450),new Rect(35,0,640,384),new Rect(1080,152,480,777),new Rect(-1200,440,900,1440)};
            foreach(var area in areas)
            foreach(int scale in new[]{0,1,2})
            foreach(double x in new[]{0,.17,.5,.75,1})
            foreach(double y in new[]{0,.25,.5,.83,1}) {
                var p=new Preferences {Floating=true,Scale=scale,FloatX=x,FloatY=y,ChatWidth=980,ChatHeight=1280};
                var layout=new WindowMap(p,area);
                var panels=new[]{new Size(68,48),new Size(165,48),new Size(366,60),new Size(394,334),
                    new Size(394,604),new Size(342,450),new Size(layout.ChatW,layout.ChatH)};
                foreach(var panel in panels) {
                    var point=layout.Origin(panel.Width,panel.Height);
                    var bound=new Rect(point,new Size(panel.Width*layout.Scale,panel.Height*layout.Scale));
                    var margin=area;margin.Inflate(.001,.001);
                    Assert(margin.Contains(bound),"Fully visible at every edge");
                    layout.Move(p,area,point.X,point.Y,panel.Width,panel.Height);
                    Assert(Math.Abs(p.FloatX-x)<.00001 && Math.Abs(p.FloatY-y)<.00001,"Drag preserves visible position across DPI and screen sizes");
                }
                Assert(layout.ResizeX(394,x>.5?-4000:4000)==layout.LimitW && layout.ResizeY(604,y>.5?-4000:4000)==layout.LimitH,
                    "Resize stops at the available work area");
                Assert(layout.ResizeX(394,x>.5?4000:-4000)==WindowMap.MinWidth && layout.ResizeY(604,y>.5?4000:-4000)==WindowMap.MinHeight,
                    "Resize cannot hide controls");
                layout.Move(p,area,area.Right+45,area.Top-50,68,48);
                Assert(p.FloatX==1 && p.FloatY==0 && !p.Bottom,"Pointer beyond workspace");
            }
        }
        void CheckGaze() {
            var actor=new Orbi(true);
            Assert(Orbi.Target(0,0,100).Length==0 && Orbi.Target(20000,100,64).Length<1,"Gaze never leaves the visor");
            var dir=Orbi.Target(500,-200,80);
            actor.AdvancePose(.04,dir);
            Assert(actor.Direction.X>0 && actor.Direction.X<dir.X && actor.Direction.Y<0,"Eyes turn gently");
            actor.AdvancePose(.8,dir);
            Assert((actor.Direction-dir).Length<.001,"Gaze converges");
            actor.AdvancePose(.8,Orbi.Target(-900,500,70));
            Assert(actor.Direction.X<0 && actor.Direction.Y>0,"Gaze can reverse");
            Assert(Orbi.Openness(3.1)<.1 && Orbi.Openness(3.27)>.99 && Orbi.Openness(7.9)<.1,"Brief blink and recovery");
            Assert(!smallPlanet.Running && !headerPlanet.Running && !reviewBadge.Running && !actor.Running,"No timers for hidden or static faces");
            ClosePanel();
            smallPlanet.AdvancePose(.35,Orbi.Target(-120,95,64));Snapshot("look-left");
            smallPlanet.AdvancePose(.35,Orbi.Target(120,-95,64));Snapshot("look-right");
            prefs.Appearance=1;temperature="+18°";sky="Ясно";Rebuild();Snapshot("weather-right");
            Assert(Canvas.GetLeft(smallPlanet)>=Canvas.GetLeft(compactText)+compactText.Width,"Right edge in weather mode");
            prefs.Appearance=2;Rebuild();Snapshot("clock-right");
            Assert(Canvas.GetLeft(smallPlanet)>Canvas.GetLeft(compactText)+compactText.Width,"Right edge in classic mode");
            prefs.Appearance=0;temperature="…";sky="";Rebuild();
        }
        void MockMove(int dx,int dy,bool x=false,bool y=false,bool undo=false) {
            Settle();
            var point=map.Origin(width.Value,height.Value);
            CaptureStart(null,new POINT{x=450,y=375},x,y,point);
            MoveGesture(new POINT{x=450+dx,y=375+dy});
            FinishGesture(undo);
            Assert(gesture==null && !movingWindow,"Mouse capture released after move");
        }
        void CheckMoving() {
            DockAt(.5,false);Place();ClosePanel();
            MockMove(1,2);
            Assert(!prefs.Floating,"Natural click tolerance");
            MockMove(0,175);
            var expected=map.Origin(width.Value,height.Value);
            Assert(prefs.Floating && Math.Abs(expected.Y-185)<.01 && map.X==.5,"Vertical drag from top dock");
            MockMove(-326,0);
            var moved=map.Origin(width.Value,height.Value);
            Assert(Math.Abs(moved.X-expected.X+326)<.01 && moved.Y==expected.Y,"Horizontal drag remains possible");
            OpenPanel(Page.Music);
            var mark=map.Origin(width.Value,height.Value);
            MockMove(54,130);
            var after=map.Origin(width.Value,height.Value);
            Assert((after-mark-new Vector(54,130)).Length<.001 && page==Page.Music && expanded,"Drag player diagonally");
            Snapshot("free-player");
            MockMove(-400,235,false,false,true);
            Assert((map.Origin(width.Value,height.Value)-after).Length<.01,"Escape restores position");
            OpenPanel(Page.Options);MockMove(4500,4500);
            Assert(prefs.Bottom && map.X==1 && map.Y==1 && DockLabel=="Свободно","Move settings to lower right");
            OpenPanel(Page.Agent);EditCommand();NewChat();
            MockMove(-90,-50,true,true);
            Assert(map.ChatW==500 && map.ChatH==663 && prefs.Bottom,"Opposite corner grows a bottom-right chat");
            var end=map.Origin(width.Value,height.Value);
            Assert(Math.Abs(end.Y+map.ChatH*map.Scale-workArea.Bottom)<.01 && Math.Abs(end.X+map.ChatW*map.Scale-workArea.Right)<.01,"Right and bottom fixed");
            MockMove(-54,-61,true,false,true);
            Assert(map.ChatW==500 && map.ChatH==663,"Cancelled edge resize");
            MockMove(63,30,false,true);
            Assert(map.ChatW==500 && map.ChatH==628,"Single-axis resize");
            ClosePanel();
            Assert(map.X==1 && map.Y==1 && stage.Width==Wide && stage.Height==AssistantTall,"Collapse releases large transparent bounds");
            MockMove(-4400,-4400);
            Assert(map.X==0 && map.Y==0 && !prefs.Bottom,"Top-left clamp");
            DockAt(.5,false);Place();SetChatDimensions(394,604);
        }
        void CheckChatSize() {
            OpenPanel(Page.Agent);EditCommand();NewChat();
            Assert(IsChat && !menuShown && chatShade.Visibility!=Visibility.Visible &&
                chatWidgets.Parent==chatMenu && Canvas.GetLeft(chatFace)+chatFace.Width<Canvas.GetLeft(topNote) &&
                Canvas.GetLeft(chatOptions)+chatOptions.Width<Canvas.GetLeft(chatFold),
                "Chat mascot at the left, single menu and fold at the right");
            SetChatDimensions(342,450);Snapshot("narrow-welcome");
            StartTour(false);
            for(int i=0;i<tourSteps.Length;i++) {
                TourFrame(StepSeconds*i+1.25);
                Assert(new Rect(0,0,commandPage.Width,commandPage.Height).Contains(tourSteps[i].Target),"Tour is on screen");
            }
            Snapshot("narrow-tour");EndTour();
            ToggleChatMenu();Snapshot("chat-tools");
            Assert(menuShown && toolsTour.IsEnabled && toolsSettings.IsEnabled,"Menu accessible in narrow chat");
            formats[2].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(menuShown && width.Target==640 && height.Target==792,"Menu preset resizes the visible window");
            CloseChatMenu(false);
            string draft="Здесь остался мой черновик";
            phraseBox.Text=draft;
            var thread=ChatBook.Current;
            thread.Add(new Message(true,"Как поменять размер чата?"));
            var reply=new Message(false,"Потяни за угол с тремя точками. Если хочешь изменить размер текста, зажми Ctrl и крути колесо мыши.","Aylbi Mini","guide"){Complete=false};
            thread.Add(reply);ChatPaint();Snapshot("wide-chat");
            var editor=liveReply;
            var first=editor.Document.Blocks.FirstBlock.ContentStart.GetNextInsertionPosition(System.Windows.Documents.LogicalDirection.Forward);
            editor.Selection.Select(first,first.GetPositionAtOffset(6));
            var selected=editor.Selection.Text;
            phraseBox.Select(3,5);
            ZoomChat(200);SetChatDimensions(342,450);
            Assert(phraseBox.Text==draft && phraseBox.SelectionStart==3 && phraseBox.SelectionLength==5 &&
                liveReply==editor && selected.Length==6 && editor.Selection.Text==selected && editor.FontSize>24 && prefs.ChatZoom==160,
                "Preserve draft, selection and live response on resize");
            var space=chatArea.Height;
            Assert(space==Canvas.GetTop(composer)-71 && phraseBox.Height>=2*phraseBox.FontSize*phraseBox.FontFamily.LineSpacing+7 &&
                Canvas.GetTop(composer)+composer.Height==map.ChatH-17,"Compact transcript and two lines fit the composer");
            AssistantStatus("Сообщение о работе Айлби");
            Assert(chatArea.Height==space-42,"Status only borrows space on demand");
            AssistantStatus(null);Snapshot("small-chat");
            ToggleChatMenu();ZoomChat(10);
            Assert(prefs.ChatZoom==80 && !textLess.IsEnabled && textMore.IsEnabled && !String.IsNullOrEmpty(sizeLabel.Text),"Lower zoom bound");
            textReset.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(prefs.ChatZoom==100 && prefs.Scale==0,"Reset only the text");
            ToggleChatMenu();ShowHistory(true);SetChatDimensions(542,520);
            Assert(historyOpen && history.Width==508 && history.Height==440,"History fits resized chat");
            ShowHistory(false);Review("Проверка","Пример текста","Пример шага","Продолжить",Orbi.Mood.Review);
            Assert(!IsChat && width.Target==Wide && height.Target==AssistantTall && !menuShown,"Review is not clipped by chat sizing");
            EditCommand();
            Assert(IsChat && width.Target==542 && height.Target==520 && phraseBox.Text==draft,"Chat size survives review");
            reply.Complete=true;
            for(int i=0;i<40;i++) {
                thread.Add(new Message(true,"Запрос "+i));
                thread.Add(new Message(false,new string('Я',170),"Мини"));
            }
            ChatPaint();
            foreach(int w in new[]{342,358,380,386,394,640,980}) {
                SetChatDimensions(w,450);ZoomChat(w==342?160:120);CheckTourPath();
                Assert(Canvas.GetLeft(actionToggle)+actionToggle.Width<=Canvas.GetLeft(microphone) &&
                    Canvas.GetLeft(microphone)+microphone.Width<=Canvas.GetLeft(sendChat) &&
                    Canvas.GetLeft(sendChat)+sendChat.Width<=composer.Width,"No overlapping input controls at breakpoints");
            }
            Assert(conversation.Children.Count==80 && ChatBook.Current==thread && phraseBox.Text==draft,"Long transcript preserves active thread");
            NewChat();SetChatDimensions(394,604);ZoomChat(100);
        }
        void CheckSizeGuide() {
            Request("Сделай чат шире");
            Assert(map.ChatW==394 && choices[0].Label=="Широкий","Chat resize waits for a decision");
            Request("Нет");Assert(map.ChatW==394,"Decline resize");
            Request("Сделай чат шире");Request("Да");
            Assert(map.ChatW==640 && map.ChatH==792 && prefs.Scale==0,"Spoken window preset");
            Request("Увеличь шрифт в чате до 130%");Request("Да");
            Assert(prefs.ChatZoom==130 && map.ChatW==640,"Spoken text size is independent");
            Request("Настрой размер чата");Request("Поуже");
            Assert(map.ChatW==342 && prefs.ChatZoom==130,"Narrow preset by name");
            Request("Поставь островок в центр экрана");Request("В центр");
            Assert(prefs.Floating && map.X==.5 && map.Y==.5,"Go to centre");
            Request("Поставь островок внизу справа");Request("Первый");
            Assert(!prefs.Floating && prefs.Bottom && prefs.Anchor==1,"Explicit docking replaces free placement");
            Assert(GuideTopic("","как перетащить окно")=="position" && GuideTopic("","орби не двигай глазами")=="face" &&
                GuideTopic("","переведи текст чата")=="" && GuideTopic("","увеличь островок")=="scale","Separate chat, motion and global scale commands");
            if(Motion) {
                Request("Айлби, не следи за курсором");Request("Да");
                Assert(!prefs.AnimateOrbi && prefs.Animate,"Disable face without changing other animations");
                Request("Включи движение Айлби");Request("Да");
                Assert(prefs.AnimateOrbi,"Restore motion");
            }
        }
    }
}
