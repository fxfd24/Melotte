using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Automation;

namespace Orbit {
    partial class Island {
        Canvas chatShade,chatMenu;
        Button toolsTour,toolsSettings,textLess,textReset,textMore;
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
            var card=UI.Panel(chatShade,0,0,294,196,21,UI.Tone("#171A22","#FBFCFF"));
            card.BorderBrush=UI.Tone("#404656","#798BB1");card.BorderThickness=new Thickness(1);
            chatMenu=new Canvas {Width=292,Height=194,Background=UI.Clear};
            card.Child=chatMenu;
            KeyboardNavigation.SetTabNavigation(chatMenu,KeyboardNavigationMode.Cycle);
            chatMenu.PreviewKeyDown+=delegate(object sender,KeyEventArgs e) {
                if(e.Key!=Key.Up && e.Key!=Key.Down) return;
                var focused=Keyboard.FocusedElement as UIElement;
                if(focused!=null) focused.MoveFocus(new TraversalRequest(e.Key==Key.Down?FocusNavigationDirection.Next:FocusNavigationDirection.Previous));
                e.Handled=true;
            };
            chatWidgets=MenuItem(8,"grid","Виджеты",delegate {Switch(lastPage);});
            toolsTour=MenuItem(47,"pointer","Обзор",delegate {StartTour(false);});
            toolsSettings=MenuItem(86,"gear","Настройки",delegate{Switch(Page.Options);});
            UI.Panel(chatMenu,18,132,256,1,0,UI.Tone("#363B49","#C2D2EA"));
            UI.Text(chatMenu,"Текст",20,151,78,14,sideInk,true);
            textLess=UI.Symbol(chatMenu,125,144,36,"minus","Уменьшить текст  ·  Ctrl −",delegate {ZoomChat(prefs.ChatZoom-10);},UI.White,UI.Soft,16);
            textReset=UI.Button(chatMenu,163,144,69,36,"100%","Сбросить размер текста  ·  Ctrl 0",delegate {ZoomChat(100);});
            textMore=UI.Symbol(chatMenu,234,144,36,"plus","Увеличить текст  ·  Ctrl +",delegate {ZoomChat(prefs.ChatZoom+10);},UI.White,UI.Soft,16);
        }
        void LayoutChatMenu() {
            if(chatShade==null) return;
            chatShade.Width=map.ChatW;chatShade.Height=map.ChatH;
            Canvas.SetLeft(chatShade.Children[0],map.ChatW-309);
            Canvas.SetTop(chatShade.Children[0],59);
            SyncChatMenu();
        }
        void SyncChatMenu() {
            if(textReset==null) return;
            textReset.Content=prefs.ChatZoom+"%";
            textLess.IsEnabled=prefs.ChatZoom>80;textMore.IsEnabled=prefs.ChatZoom<160;
            bool idle=ai==null && chatGeneration==null && !speech.Busy;
            chatWidgets.IsEnabled=toolsSettings.IsEnabled=idle;
            toolsTour.IsEnabled=idle && downloading==null && AgentReady;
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
            if(!checking) (chatWidgets.IsEnabled?chatWidgets:textReset).Focus();
        }
        void CloseChatMenu(bool focus) {
            if(!menuShown) return;
            menuShown=false;chatShade.BeginAnimation(UIElement.OpacityProperty,null);
            UI.Show(chatShade,false);chatOptions.Background=UI.Clear;
            UI.Name(chatOptions,"Ещё  ·  инструменты и текст");
            if(focus && !checking && IsChat) {
                if(historyOpen || !phraseBox.IsEnabled) chatOptions.Focus();else phraseBox.Focus();
            }
        }
    }
}
