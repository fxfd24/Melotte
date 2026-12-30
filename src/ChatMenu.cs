using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Automation;

namespace Orbit {
    partial class Island {
        static readonly int[] chatWidths={342,394,640},chatHeights={476,604,792};
        static readonly string[] chatFormats={"Узкий","Обычный","Широкий"};
        Canvas chatShade,chatMenu;
        Button toolsSkills,toolsStream,toolsTour,toolsSettings,textLess,textReset,textMore;
        Button[] formats;
        TextBlock sizeLabel;
        bool menuShown;

        Button MenuItem(double y,string icon,string label,Action choose) {
            var c=UI.Box(null,0,0,271,39);
            c.IsHitTestVisible=false;
            UI.Put(c,UI.Icon(icon,19,sideInk),10,10);
            UI.Text(c,label,43,9,220,14.4,UI.White,true);
            var b=UI.Button(chatMenu,10,y,272,39,c,label,delegate {
                CloseChatMenu(false);
                choose();
            },UI.Clear,11);
            b.ToolTip=null;
            return b;
        }
        void MakeChatMenu() {
            chatShade=UI.Box(commandPage,-17,0,394,604);
            chatShade.Background=Artwork.Ink("#63030912");
            chatShade.MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e) {
                if(e.OriginalSource!=chatShade) return;
                e.Handled=true;CloseChatMenu(true);
            };
            UI.Show(chatShade,false);
            var card=UI.Panel(chatShade,0,0,294,351,21,UI.Tone("#171A22","#FBFCFF"));
            card.BorderBrush=UI.Tone("#404656","#798BB1");card.BorderThickness=new Thickness(1);
            chatMenu=new Canvas {Width=292,Height=349,Background=UI.Clear};
            card.Child=chatMenu;
            KeyboardNavigation.SetTabNavigation(chatMenu,KeyboardNavigationMode.Cycle);
            chatMenu.PreviewKeyDown+=delegate(object sender,KeyEventArgs e) {
                if(e.Key!=Key.Up && e.Key!=Key.Down) return;
                var focused=Keyboard.FocusedElement as UIElement;
                if(focused!=null) focused.MoveFocus(new TraversalRequest(e.Key==Key.Down?FocusNavigationDirection.Next:FocusNavigationDirection.Previous));
                e.Handled=true;
            };
            chatWidgets=MenuItem(8,"grid","Виджеты",delegate {Switch(lastPage);});
            toolsSkills=MenuItem(47,"spark","Навыки",delegate {OpenCenter(Section.Skills);});
            toolsStream=MenuItem(86,"shield","Защита эфира",delegate {if(historyOpen) ShowHistory(false);ShieldGuide();});
            toolsTour=MenuItem(125,"pointer","Обзор",delegate {StartTour(false);});
            toolsSettings=MenuItem(164,"gear","Настройки",delegate{Switch(Page.Options);});
            UI.Panel(chatMenu,18,211,256,1,0,UI.Tone("#363B49","#C2D2EA"));
            UI.Text(chatMenu,"Размер чата",20,222,145,13.6,sideInk,true);
            sizeLabel=UI.Text(chatMenu,"",156,222,115,13,UI.Grey,false,TextAlignment.Right);
            formats=new Button[3];
            for(int i=0;i<3;i++) {
                int n=i;
                formats[i]=UI.Button(chatMenu,14+89*i,247,86,35,chatFormats[i],"Размер окна",delegate {
                    SetChatDimensions(chatWidths[n],chatHeights[n]);
                },UI.Soft,11);
            }
            UI.Text(chatMenu,"Текст",20,302,78,14,sideInk,true);
            textLess=UI.Symbol(chatMenu,125,295,36,"minus","Уменьшить текст  ·  Ctrl −",delegate {ZoomChat(prefs.ChatZoom-10);},UI.White,UI.Soft,16);
            textReset=UI.Button(chatMenu,163,295,69,36,"100%","Сбросить размер текста  ·  Ctrl 0",delegate {ZoomChat(100);});
            textMore=UI.Symbol(chatMenu,234,295,36,"plus","Увеличить текст  ·  Ctrl +",delegate {ZoomChat(prefs.ChatZoom+10);},UI.White,UI.Soft,16);
        }
        void LayoutChatMenu() {
            if(chatShade==null) return;
            chatShade.Width=map.ChatW;chatShade.Height=map.ChatH;
            Canvas.SetLeft(chatShade.Children[0],map.ChatW-309);
            Canvas.SetTop(chatShade.Children[0],59);
            SyncChatMenu();
        }
        void SyncChatMenu() {
            if(formats==null) return;
            sizeLabel.Text=map.ChatW+" × "+map.ChatH;
            textReset.Content=prefs.ChatZoom+"%";
            textLess.IsEnabled=prefs.ChatZoom>80;textMore.IsEnabled=prefs.ChatZoom<160;
            for(int i=0;i<3;i++) {
                bool on=prefs.ChatWidth==chatWidths[i] && prefs.ChatHeight==chatHeights[i];
                var b=formats[i];
                b.Background=on?Accent:UI.Soft;
                b.Foreground=on?UI.Dark:UI.White;
                string label=chatFormats[i]+" чат   "+chatWidths[i]+" × "+chatHeights[i];
                UI.Name(b,label+(on?"  ·  выбран":""));
            }
            bool idle=ai==null && chatGeneration==null && !speech.Busy;
            chatWidgets.IsEnabled=toolsSettings.IsEnabled=toolsSkills.IsEnabled=idle;
            toolsStream.IsEnabled=toolsTour.IsEnabled=idle && downloading==null;
        }
        void ToggleChatMenu() {
            if(!IsChat) return;
            if(menuShown) {CloseChatMenu(true);return;}
            EndTour();
            menuShown=true;SyncChatMenu();
            UI.Show(chatShade,true);chatOptions.Background=UI.Soft;
            KeyboardNavigation.SetTabNavigation(commandPage,KeyboardNavigationMode.Cycle);
            UI.Name(chatOptions,"Закрыть меню  ·  Esc");
            if(Motion && !checking) {
                chatShade.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(105)) {FillBehavior=FillBehavior.Stop});
            }
            if(!checking) (chatWidgets.IsEnabled?chatWidgets:formats[1]).Focus();
        }
        void CloseChatMenu(bool focus) {
            if(!menuShown) return;
            menuShown=false;chatShade.BeginAnimation(UIElement.OpacityProperty,null);
            UI.Show(chatShade,false);chatOptions.Background=UI.Clear;
            UI.Name(chatOptions,"Ещё  ·  инструменты и размер чата");
            if(focus && !checking && IsChat) {
                if(historyOpen || !phraseBox.IsEnabled) chatOptions.Focus();else phraseBox.Focus();
            }
        }
    }
}
