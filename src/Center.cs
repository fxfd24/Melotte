using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Threading;
using System.Threading.Tasks;

namespace Orbit {
    enum Section {Models,Skills,Updates,Appearance,Performance,Shield,Player,About,Home,General,Weather,Chat,
        Phone,Tools,Desk,Studio,Goals,Game,Sleep,Shortcuts,Forecast,Startup}
    partial class Island {
        Center center;
        Page settingsOrigin;
        bool returnCompact,returnHistory;
        int savedSelection,savedLength;
        bool InSettings {get{return expanded && page==Page.Options && center!=null;}}
        void OpenCenter(Section choice) {
            if(flight!=null) return;
            EndTour();CloseChatMenu(false);ClearBanner();HideToast();
            if(!checking) {
                if(!IsVisible) {hidden=fullScreen=false;if(hideItem!=null) hideItem.Text="Скрыть островок";Show();}
                Activate();
            }
            if(InSettings) {center.Page(choice);return;}
            returnCompact=!expanded;
            settingsOrigin=page;returnHistory=IsChat && historyOpen;
            savedSelection=phraseBox.SelectionStart;savedLength=phraseBox.SelectionLength;
            center=new Center(this);
            center.Attach(dashboard);
            center.Page(choice,false);
            OpenPanel(Page.Options);
            center.FocusHeader();
        }
        void SettingsBack() {
            if(!InSettings || center.Back()) return;
            if(returnCompact) {ClosePanel();return;}
            if(settingsOrigin==Page.Agent) {SettingsChat();if(returnHistory) ShowHistory(true);}
            else OpenPanel(settingsOrigin);
        }
        void SettingsChat() {
            bool resume=settingsOrigin==Page.Agent && !returnCompact;
            OpenPanel(Page.Agent);EditCommand();ChatPaint(false);
            if(resume) phraseBox.Select(Math.Min(savedSelection,phraseBox.Text.Length),savedLength);
            if(!checking) Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(delegate {
                if(IsChat && !historyOpen) phraseBox.Focus();
            }));
        }
        void LeaveSettings() {
            var old=center;center=null;
            if(old!=null) old.Close();
        }
        void SettingsNotice(string message,string title) {
            if(checking) return;
            dialog=true;
            try {MessageBox.Show(this,message,title);}
            finally {dialog=false;}
        }
        void SelectBrain(string key,bool stay=false) {
            StopReply();EndTour();
            if(BrainKey!=key) ClearChoices();
            else DismissHandoff();
            if(ai!=null) ai.Cancel();
            if(writing!=null) writing.Cancel();
            if(brain!=null) brain.Stop();
            if(!stay && page==Orbit.Page.Agent) ClosePanel();
            actionMode=false;
            prefs.Brain=key;Save();
            Book.BreakChain();
            AssistantStatus(null);
        }
        // One visual tree and one HWND. Resize the island for dense sections only.
        sealed partial class Center {
            readonly Island host;
            internal readonly Canvas shell=UI.Box(null,0,0,Wide,AssistantTall);
            readonly Canvas body,head;
            readonly TextBlock title;
            readonly Button back,home,fold,pinButton;
            readonly Orbi badge;
            readonly System.Collections.Generic.Stack<Section> trail=new System.Collections.Generic.Stack<Section>();
            static Brush bg {get{return UI.Tone("#0D1016","#F6F8FC");}}
            static Brush card {get{return UI.Tone("#181B24","#E8EEF8");}}
            static Brush line {get{return UI.Tone("#282C38","#D4E0EE");}}
            static Brush green {get{return UI.Tone("#82EBBD","#00603F");}}
            static Brush amber {get{return UI.Tone("#FFC28E","#854509");}}
            static Brush violet {get{return IslandLook.TextInk(1,UI.Day);}}
            Brush cyan {get{return host.Accent;}}
            Section active;
            bool gone,opened;
            internal bool IsVisible {get{return !gone && host.center==this && host.InSettings && host.IsVisible;}}
            internal Section Current {get{return active;}}
            internal Center(Island island) {
                host=island;
                head=UI.Box(shell,11,9,Wide-22,46);head.Background=UI.Clear;
                host.DragHandle(head,false);
                back=UI.Symbol(head,0,3,39,"back","Назад",host.SettingsBack,UI.White);
                title=UI.Text(head,"",47,8,180,20,UI.White,true);
                home=UI.Symbol(head,0,3,39,"grid","Все настройки",delegate{Page(Section.Home);},UI.Grey);
                pinButton=UI.Symbol(head,0,3,39,"pin","Закрепить",delegate{
                    host.pinned=!host.pinned;host.UpdatePin();Header();
                },UI.Grey);
                fold=UI.Symbol(head,0,3,39,"up","Свернуть островок",host.ClosePanel,UI.Grey);
                var face=UI.Box(null,0,0,54,46);face.IsHitTestVisible=false;
                badge=UI.Put(face,new Orbi(true),-1,2);
                badge.RenderTransform=new ScaleTransform(.94,.94);
                chat=UI.Button(head,0,0,54,46,face,"Открыть чат с Айлби",host.SettingsChat);
                body=UI.Box(shell,17,65,360,516);
                KeyboardNavigation.SetTabNavigation(shell,KeyboardNavigationMode.Cycle);
                shell.IsVisibleChanged+=delegate {if(shell.IsVisible && host.IsActive) FocusHeader();};
            }
            readonly Button chat;
            internal void Attach(Canvas parent) {
                var old=shell.Parent as Canvas;
                if(old==parent) return;
                if(old!=null) old.Children.Remove(shell);
                UI.Put(parent,shell,0,0);
                Header();
            }
            internal void Close() {
                if(gone) return;
                gone=true;StopPainter();StopNews();CancelCitySearch();ClosePhone();
                if(host.center==null) host.screenButton=host.dockButton=null;
                badge.Set(false,Orbi.Mood.Ready,false);
                var parent=shell.Parent as Canvas;
                if(parent!=null) parent.Children.Remove(shell);
                body.Children.Clear();
                host.EndPreview();
            }
            internal void FocusHeader() {
                if(host.checking || !IsVisible) return;
                if(back.IsVisible) back.Focus();else if(home.IsVisible) home.Focus();else pinButton.Focus();
            }
            internal bool HandleKey(Key key,ModifierKeys modifiers=ModifierKeys.None) {
                if((modifiers==ModifierKeys.None && NavigateThemes(key)) || NewsKey(key)) return true;
                if(key!=Key.Escape) return false;
                host.SettingsBack();return true;
            }
            internal bool Back() {
                if(active==Section.Desk && DeskBack()) return true;
                if(active==Section.Studio && StudioBack()) return true;
                if(active==Section.Goals && GardenBack()) return true;
                if(active==Section.Shortcuts && CancelKey()) return true;
                if(active==Section.Phone && PhoneBack()) return true;
                if(DismissHistory() || NewsKey(Key.Escape)) return true;
                if(trail.Count==0) return false;
                Page(trail.Pop(),false);FocusHeader();return true;
            }
            // The very same chat button lives in the header or in the selected preview.
            bool PreviewAvatar {
                get {return active==Section.Appearance || active==Section.Player &&
                    (host.prefs.MusicLook!=0 || host.prefs.CoverStyle==2);}
            }
            void PlaceAvatar(Canvas parent,double x,double y) {
                var old=chat.Parent as Canvas;
                if(old!=parent) {
                    if(old!=null) old.Children.Remove(chat);
                    UI.Put(parent,chat,x,y);
                } else {Canvas.SetLeft(chat,x);Canvas.SetTop(chat,y);}
            }
            internal void Header() {
                title.Foreground=UI.White;
                back.Content=UI.Icon("back",18,UI.White);
                home.Content=UI.Icon("grid",18,UI.Grey);
                double w=head.Width=shell.Width-22;
                if(PreviewAvatar) w+=53;
                else PlaceAvatar(head,w-53,0);
                Canvas.SetLeft(fold,w-94);
                Canvas.SetLeft(pinButton,w-135);
                bool direct=active!=Section.Home && trail.Count==0;
                bool fromCompact=host.returnCompact && trail.Count==0;
                UI.Show(back,!fromCompact);
                UI.Show(home,direct);
                Canvas.SetLeft(home,fromCompact?0:w-176);
                double start=fromCompact && !direct?9:47;
                Canvas.SetLeft(title,start);
                title.Width=w-(direct && !fromCompact?181:140)-start;
                UI.Name(back,trail.Count>0?"Назад":
                    host.settingsOrigin==Orbit.Page.Agent?"Вернуться в чат":"Вернуться к виджетам");
                UI.Name(pinButton,host.pinned?"Открепить островок":"Закрепить островок");
                pinButton.Content=UI.Icon("pin",18,host.pinned?cyan:UI.Grey);
                pinButton.Background=host.pinned?UI.Soft:UI.Clear;
                fold.Content=UI.Icon(host.prefs.Bottom?"down":"up",18,UI.Grey);
                badge.Set(Model.Neural(host.BrainKey),Orbi.Mood.Ready,PreviewAvatar && host.FaceMotion);
            }
            internal double Fit(WindowMap map) {
                return Math.Min(1,Math.Min(map.LimitW/shell.Width,map.LimitH/shell.Height));
            }
            internal void FitTo(WindowMap map) {
                double ratio=Fit(map);
                shell.RenderTransform=ratio>=1?Transform.Identity:new ScaleTransform(ratio,ratio);
            }
            Button Btn(Canvas c,double x,double y,double w,string text,Action action,bool primary=false,Brush ink=null,double h=36) {
                var b=UI.Button(c,x,y,w,h,text,text,action,primary?cyan:line,12);
                b.Foreground=ink??(primary?UI.Dark:UI.White);b.FontSize=14;return b;
            }
            TextBlock Paragraph(Canvas c,double x,double y,double w,double h,string text,double size=14,Brush ink=null) {
                var t=UI.Text(c,text,x,y,w,size,ink??UI.Grey);
                t.TextWrapping=TextWrapping.Wrap;t.Height=h;return t;
            }
            Canvas Card(Canvas c,double y,double height,Brush color=null) {
                var p=UI.Box(c,0,y,640,height);
                UI.Panel(p,0,0,640,height,17,color??card);
                return p;
            }
            ScrollViewer List(Canvas parent,StackPanel contents,double y,double h) {
                var scroll=new ScrollViewer {Width=653,Height=h,Content=contents,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden,
                    HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,CanContentScroll=false,Background=UI.Clear,PanningMode=PanningMode.VerticalOnly};
                var thumb=UI.Panel(parent,647,y,3,44,2,Artwork.Ink("#556277"));
                scroll.ScrollChanged+=delegate {
                    thumb.Height=Math.Min(h,Math.Max(38,h*h/Math.Max(h,scroll.ExtentHeight)));
                    Canvas.SetTop(thumb,y+(h-thumb.Height)*scroll.VerticalOffset/Math.Max(1,scroll.ScrollableHeight));
                    UI.Show(thumb,scroll.ScrollableHeight>1);
                };
                UI.Put(parent,scroll,0,y);
                return scroll;
            }
            void Heading(string text,string subtitle) {
                title.Text=text;
                if(!String.IsNullOrEmpty(subtitle)) UI.Text(body,subtitle,3,2,body.Width-6,14,UI.Grey);
            }
            internal void Page(Section choice,bool animate=true) {
                if(gone) return;
                bool changed=!opened || choice!=active;
                if(choice==Section.Home) trail.Clear();
                else if(opened && changed && animate) {
                    if(trail.Contains(choice)) {while(trail.Pop()!=choice) {}}
                    else trail.Push(active);
                }
                opened=true;
                StopNews();
                if(choice!=Section.Updates) {zoomStory=false;newsPaused=false;askDownload=false;}
                if(choice!=Section.Chat) {confirmHistory=false;storageError=null;}
                forecast=degree=timeSample=null;
                if(active==Section.Weather && choice!=active) CancelCitySearch();
                if(active==Section.Phone && choice!=active) ClosePhone();
                if(active==Section.Desk && choice!=active) LeaveDesk();
                if(active==Section.Studio && choice!=active) ResetStudio();
                if(active==Section.Goals && choice!=active) ResetGarden();
                if(active==Section.Shortcuts && choice!=active) {keySlot=-1;keyHint=null;}
                active=choice;
                if(choice!=Section.Shield) {host.EndPreview();protectedView=null;previewOwner=null;}
                body.Children.Clear();
                bool wide=choice==Section.Models || choice==Section.Skills || choice==Section.Updates || choice==Section.Shield;
                body.Width=wide?640:360;
                body.Height=wide?570:522;
                shell.Width=body.Width+34;shell.Height=body.Height+82;
                Header();
                switch(choice) {
                    case Section.Home: HomePage();break;
                    case Section.Chat: ChatPage();break;
                    case Section.General:
                        Heading("Основные",null);host.MakeOptions();
                        UI.Put(body,host.options,0,0);break;
                    case Section.Models: ModelPage();break;
                    case Section.Skills: SkillsPage();break;
                    case Section.Updates: UpdatesPage();break;
                    case Section.Appearance: AppearancePage();break;
                    case Section.Weather: WeatherPage();break;
                    case Section.Performance: PerformancePage();break;
                    case Section.Shield: ShieldPage();break;
                    case Section.Player: PlayerPage();break;
                    case Section.About: AboutPage();break;
                    case Section.Phone: PhonePage();break;
                    case Section.Tools: ToolsPage();break;
                    case Section.Forecast: ForecastPage();break;
                    case Section.Startup: StartupPage();break;
                    case Section.Studio: StudioPage();break;
                    case Section.Desk: DeskPage();break;
                    case Section.Goals: GardenPage();break;
                    case Section.Game: GamePage();break;
                    case Section.Sleep: SleepPage();break;
                    case Section.Shortcuts: KeyPage();break;
                }
                if(host.center==this && host.InSettings) {
                    host.Retarget();
                    if(changed) FocusHeader();
                }
                body.BeginAnimation(OpacityProperty,null);
                body.RenderTransform=Transform.Identity;
                if(animate && host.Motion && !host.checking) {
                    var shift=new TranslateTransform();
                    body.RenderTransform=shift;
                    shift.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(5,0,TimeSpan.FromMilliseconds(185)) {
                        EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut}});
                    body.BeginAnimation(OpacityProperty,new DoubleAnimation(.35,1,TimeSpan.FromMilliseconds(160)));
                }
            }
            bool Confirm(string question,string title) {return host.AskUser(question,title);}
            void Link(string url) {
                try {Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}
                catch(Exception){host.SettingsNotice("Открой ссылку в браузере.\n"+url,"Atleyra");}
            }
        }
    }
}
