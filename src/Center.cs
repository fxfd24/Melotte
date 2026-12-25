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
    enum Section {Models,Skills,Updates,Appearance,Performance,Shield,Player,About}
    partial class Island {
        Center center;
        void OpenCenter(Section choice) {
            if (checking) return;
            EndTour();ClearBanner();ClosePanel();
            if(center==null) {
                center=new Center(this);
                center.Closed+=delegate {center=null;};
            }
            center.Page(choice);
            if(!center.IsVisible) center.Show();
            if(center.WindowState==WindowState.Minimized) center.WindowState=WindowState.Normal;
            center.Activate();
        }
        void SelectBrain(string key,bool stay=false) {
            StopReply();EndTour();DismissHandoff();
            if(ai!=null) ai.Cancel();
            if(writing!=null) writing.Cancel();
            if(brain!=null) brain.Stop();
            if(!stay && page==Orbit.Page.Agent) ClosePanel();
            actionMode=false;
            prefs.Brain=key;Save();
            Book.BreakChain();
            AssistantStatus(null);
        }
        sealed partial class Center : Window {
            readonly Island host;
            internal readonly Canvas shell=UI.Box(null,0,0,890,656);
            readonly Canvas body;
            readonly Button[] navigation=new Button[Enum.GetValues(typeof(Section)).Length];
            readonly Brush bg=Artwork.Ink("#0D1016"),card=Artwork.Ink("#181D26"),line=Artwork.Ink("#252D39");
            readonly Brush green=Artwork.Ink("#82EBBD"),amber=Artwork.Ink("#FFC28E"),cyan=UI.Colors[0],violet=UI.Colors[1];
            readonly Border bodyFrame;
            Section active;
            bool gone;
            internal Center(Island island) {
                host=island;
                Title="Atleyra   ·   Центр управления";
                Icon=Artwork.Logo(64,true);
                FontFamily=new FontFamily("Segoe UI");
                WindowStyle=WindowStyle.None;
                ResizeMode=ResizeMode.NoResize;
                WindowStartupLocation=WindowStartupLocation.CenterScreen;
                AllowsTransparency=true;Background=Brushes.Transparent;
                var area=SystemParameters.WorkArea;
                double ratio=Math.Min(1,Math.Min((area.Width-16)/890,(area.Height-18)/656));
                Width=890*ratio;Height=656*ratio;
                Content=new Viewbox {Child=shell,Stretch=Stretch.Uniform};
                TextOptions.SetTextFormattingMode(this,TextFormattingMode.Ideal);
                TextOptions.SetTextRenderingMode(this,TextRenderingMode.Grayscale);
                UI.Panel(shell,0,0,890,656,23,Artwork.Ink("#11151D"));
                var frame=UI.Panel(shell,0,0,890,656,23,UI.Clear);
                frame.BorderThickness=new Thickness(1);frame.BorderBrush=Artwork.Ink("#3B4353");
                bodyFrame=UI.Panel(shell,198,7,685,642,19,bg);
                var drag=UI.Panel(shell,1,1,794,56,22,UI.Clear);
                drag.MouseLeftButtonDown+=delegate {try{DragMove();}catch(InvalidOperationException){}};
                UI.Picture(shell,host.logo,22,18,38,10);
                UI.Text(shell,"Atleyra",66,20,110,23,UI.White,true);
                UI.Symbol(shell,799,19,32,"minus","Свернуть",delegate{WindowState=WindowState.Minimized;},UI.Grey);
                UI.Symbol(shell,837,19,32,"close","Закрыть",Close,UI.Grey);
                UI.Text(shell,"Айлби",24,82,150,13,UI.Grey,true);
                AddNav(Section.Models,"Модели","pulse",107);
                AddNav(Section.Skills,"Навыки","spark",155);
                AddNav(Section.Shield,"Защита эфира","shield",203);
                UI.Text(shell,"Островок",24,274,151,13,UI.Grey,true);
                AddNav(Section.Appearance,"Внешний вид","grid",299);
                AddNav(Section.Player,"Музыка","music",347);
                AddNav(Section.Performance,"Режим работы","bolt",395);
                AddNav(Section.Updates,"Обновления","drop",443);
                AddNav(Section.About,"Об Atleyra","info",489);
                UI.Panel(shell,21,535,156,1,0,line);
                var open=UI.Button(shell,15,555,167,42,"Чат с Айлби","Вернуться к ассистенту",delegate{
                    if(!host.checking) {host.EndPreview();Hide();host.OpenAssistant(false);}
                },line,13);
                open.FontSize=14;
                modeLabel=UI.Text(shell,host.ModeLabel,23,607,155,13,UI.Dim,true);
                body=UI.Box(shell,217,63,648,567);
                PreviewKeyDown+=delegate(object s,KeyEventArgs e) {
                    if(NewsKey(e.Key)) e.Handled=true;
                    else if(e.Key==Key.Escape) {Close();e.Handled=true;}
                };
                Closed+=delegate {gone=true;StopNews();CancelCitySearch();host.EndPreview();};
            }
            void AddNav(Section target,string title,string icon,int y) {
                var cell=UI.Box(null,0,0,169,44);cell.IsHitTestVisible=false;
                UI.Put(cell,UI.Icon(icon,21,cyan),13,12);
                UI.Text(cell,title,44,11,120,15,UI.White,true);
                navigation[(int)target]=UI.Button(shell,14,y,169,44,cell,title,delegate{Page(target);},UI.Clear,14);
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
                UI.Text(body,text,3,-40,565,25,UI.White,true);
                UI.Text(body,subtitle,4,3,635,14,UI.Grey);
            }
            internal void Page(Section choice,bool animate=true) {
                if(gone) return;
                StopNews();
                if(choice!=Section.Updates) {zoomStory=false;newsPaused=false;}
                if(active==Section.Appearance && choice!=active) CancelCitySearch();
                active=choice;
                if(choice!=Section.Shield) {host.EndPreview();protectedView=null;previewOwner=null;}
                body.Children.Clear();
                for(int i=0;i<navigation.Length;i++) navigation[i].Background=(int)choice==i?Artwork.Ink("#25303D"):UI.Clear;
                if(choice==Section.Models) ModelPage();
                if(choice==Section.Skills) SkillsPage();
                if(choice==Section.Updates) UpdatesPage();
                if(choice==Section.Appearance) AppearancePage();
                if(choice==Section.Performance) PerformancePage();
                if(choice==Section.Shield) ShieldPage();
                if(choice==Section.Player) PlayerPage();
                if(choice==Section.About) AboutPage();
                if(animate && host.Motion && !host.checking) {
                    var shift=new TranslateTransform();
                    body.RenderTransform=shift;
                    shift.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(7,0,TimeSpan.FromMilliseconds(225)) {
                        EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut}});
                    body.BeginAnimation(OpacityProperty,new DoubleAnimation(.25,1,TimeSpan.FromMilliseconds(185)));
                }
            }
            bool Confirm(string question,string title) {
                return !host.checking && MessageBox.Show(this,question,title,MessageBoxButton.YesNo,MessageBoxImage.Question,
                    MessageBoxResult.No)==MessageBoxResult.Yes;
            }
            void Link(string url) {
                try {Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}
                catch(Exception){MessageBox.Show(this,"Открой ссылку в браузере.\n"+url,"Atleyra");}
            }
        }
    }
}
