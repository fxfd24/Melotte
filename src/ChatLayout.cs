using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Orbit {
    partial class Island {
        double MessageSize {get{return 15.5*prefs.ChatZoom/100.0;}}
        bool restoringScroll;
        int scrollGeneration;
        Border resizeSide,resizeEnd,resizeCorner;
        Canvas gripDots;
        void ReflowMessages() {
            foreach(var fit in reflow) fit(chatArea.Width);
        }
        // Keep the same paragraph in view if someone scrolls up during an answer.
        // Leave the actual message controls and text selection in place.
        void RememberReadingPoint() {
            int generation=++scrollGeneration;
            restoringScroll=false;
            if(checking || !transcript.IsVisible || conversation.Children.Count==0) return;
            bool stick=following;
            FrameworkElement item=null;
            double part=0;
            if(!stick) {
                foreach(FrameworkElement cell in conversation.Children) {
                    var y=cell.TranslatePoint(new Point(),transcript).Y;
                    if(y+cell.ActualHeight<1) continue;
                    item=cell;part=-y/Math.Max(1,cell.ActualHeight);break;
                }
            }
            var owner=transcript;
            restoringScroll=true;
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(delegate {
                if(generation!=scrollGeneration || owner!=transcript) return;
                restoringScroll=false;
                if(stick && following) transcript.ScrollToEnd();
                else if(item!=null && item.Parent==conversation)
                    transcript.ScrollToVerticalOffset(item.TranslatePoint(new Point(),conversation).Y+part*item.ActualHeight);
            }));
        }
        double chatHandleEnd;
        void LayoutChat() {
            if(chatArea==null || composer==null || map.ChatW<=0) return;
            RememberReadingPoint();
            double w=map.ChatW-34,h=map.ChatH;
            commandPage.Width=w;commandPage.Height=h;
            assistant.Width=Math.Max(360,w);assistant.Height=Math.Max(h,AssistantTall);
            chatHead.Width=w;
            int[] order=placement.Visible(IslandLayout.Chat);
            int total=2+order.Length;
            double spacing=Math.Min(41,(w-118)/total);
            topNote.Width=w-50-spacing*total;UpdateChatNote();
            Canvas.SetLeft(chatFace,-8);
            Button[] header={historyButton,createChat,chatPin};
            foreach(var key in header) UI.Show(key,false);
            chatHandleEnd=w+5-spacing*total;
            for(int i=0;i<total;i++) {
                var key=i==total-1?chatFold:i==total-2?chatOptions:header[order[i]];
                UI.Show(key,true);
                key.Height=key.Width=spacing-2;Canvas.SetLeft(key,chatHandleEnd+spacing*i);
                Canvas.SetTop(key,(46-key.Height)*.5);
            }
            composer.Width=inputWell.Width=w;
            phraseBox.FontSize=16*prefs.ChatZoom/100.0;
            // Keep at least two full lines, even in a short high-zoom window.
            double extra=Math.Max(0,Math.Ceiling(2*phraseBox.FontFamily.LineSpacing*phraseBox.FontSize+10)-57);
            double baseY=h-134-extra;
            composer.Height=inputWell.Height=117+extra;
            Canvas.SetTop(composer,baseY);
            phraseBox.Width=w-29;phraseBox.Height=57+extra;
            placeholder.Width=w-32;placeholder.FontSize=Math.Min(16,phraseBox.FontSize);
            Canvas.SetTop(placeholder,23+extra*.5);
            Canvas.SetTop(actionToggle,66+extra);Canvas.SetTop(microphone,66+extra);
            Canvas.SetTop(modeButton,66+extra);Canvas.SetTop(sendChat,63+extra);
            double pickWidth=Math.Min(303,w-226);
            bool compactMode=w<348;
            if(compactMode) pickWidth=w-170;
            modelFace.Width=modeButton.Width=pickWidth;
            modeLabel.Width=pickWidth-51;
            Canvas.SetLeft(modelChevron,pickWidth-23);
            Canvas.SetLeft(actionToggle,14+pickWidth);
            actionToggle.Width=compactMode?43:99;
            Canvas.SetLeft(microphone,w-106);Canvas.SetLeft(sendChat,w-58);
            UpdateActionLabel();
            LayoutModelEntry(w,h);
            if(!AgentReady) baseY=h-144;
            bool hasHint=agentHint.Visibility==Visibility.Visible;
            agentHint.Width=w-6;
            Canvas.SetTop(agentHint,baseY-40);
            chatArea.Width=transcript.Width=w;
            chatArea.Height=transcript.Height=baseY-71-(hasHint?42:0);
            conversation.Width=w-12;
            ReflowMessages();
            LayoutWelcome(w,chatArea.Height);
            history.Width=w;history.Height=h-80;
            foreach(var fit in historyLayout) fit(w);
            LayoutGrips();LayoutChatMenu();LayoutTour();
        }
        void UpdateActionLabel() {
            var active=actionMode;
            if(chatHead.Width<348) actionToggle.Content=UI.Icon("pc",19,active?guideInk:UI.White);
            else actionToggle.Content=active?"✓ Действия":"Действия";
        }
        void LayoutWelcome(double w,double h) {
            if(!AgentReady) {ModelWelcome(w,h);return;}
            heroNote.TextWrapping=TextWrapping.NoWrap;heroNote.FontSize=14.5;
            Canvas.SetLeft(heroNote,0);Canvas.SetTop(heroNote,147);
            double block=Math.Min(w,510);
            if(touring) h=Math.Max(0,Canvas.GetTop(composer)-(GuideHeight+GuideGap)*Math.Min(1,w/360)-63);
            bool shortView=h<354,tiny=h<271;
            double art=touring?(h>62?Math.Min(.82,h/121):0):tiny?0:shortView?.65:Math.Min(1,w/360);
            double row=shortView?Math.Min(44,Math.Floor((h-56)/3)):50;
            double start=tiny?42:shortView?107:181;
            double content=touring?art*112:start+row*3+14;
            welcome.Width=block;welcome.Height=content;
            Canvas.SetLeft(welcome,(w-block)*.5);Canvas.SetTop(welcome,Math.Max(0,(h-content)*.42));
            UI.Show(welcomeSky,art>0);UI.Show(heroButton,art>0 && !touring);
            UI.Show(welcomeTitle,!touring);UI.Show(heroNote,!touring && !shortView);
            welcomeSky.Width=360*art;welcomeSky.Height=112*art;
            Canvas.SetLeft(welcomeSky,(block-welcomeSky.Width)*.5);
            Canvas.SetLeft(heroButton,(block-160)*.5);heroButton.Height=shortView?61:102;
            welcomeTitle.Width=heroNote.Width=block;
            welcomeTitle.FontSize=shortView?20:25.5;
            Canvas.SetTop(welcomeTitle,tiny?3:shortView?67:108);
            Canvas.SetLeft(otherHints,block-otherHints.Width);
            Canvas.SetTop(otherHints,tiny?0:shortView?63:108);
            ShowHints();
            for(int i=0;i<tips.Count;i++) {
                var tip=tips[i];
                if(touring) continue;
                var face=(Canvas)tip.Content;
                tip.Width=face.Width=block;tip.Height=face.Height=row;
                Canvas.SetTop(tip,start+i*(row+7));
                Canvas.SetTop(face.Children[0],(row-21)*.5);
                var text=(TextBlock)face.Children[1];text.Width=block-84;
                text.FontSize=block<330?14:15.2;Canvas.SetTop(text,(row-22)*.5);
                Canvas.SetLeft(face.Children[2],block-34);Canvas.SetTop(face.Children[2],(row-17)*.5);
            }
        }
        void ZoomChat(int amount) {
            int next=(int)WindowMap.Clamp(amount,80,160);
            if(next==prefs.ChatZoom) return;
            prefs.ChatZoom=next;
            LayoutChat();Save();
        }
        void SetChatDimensions(int w,int h) {
            prefs.ChatWidth=w;prefs.ChatHeight=h;
            prefs.ValidateLayout();Relocate(IsChat || InSettings,IsChat && Motion && !checking);Retarget();Save();
            SyncChatMenu();
        }
        Border Grip(bool x,bool y) {
            var b=UI.Panel(commandPage,0,0,5,5,0,UI.Clear);
            BindGesture(b,false,x,y);
            string hint=x&&y?"Изменить размер чата":x?"Изменить ширину чата":"Изменить высоту чата";
            UI.Name(b,hint+". Двойной щелчок вернёт исходный размер.");
            ToolTipService.SetInitialShowDelay(b,1100);
            b.MouseEnter+=delegate {gripDots.Opacity=.96;};
            b.MouseLeave+=delegate {gripDots.Opacity=.5;};
            return b;
        }
        void MakeGrips() {
            resizeSide=Grip(true,false);resizeSide.Cursor=Cursors.SizeWE;
            resizeEnd=Grip(false,true);resizeEnd.Cursor=Cursors.SizeNS;
            resizeCorner=Grip(true,true);
            gripDots=new Canvas {Width=22,Height=22,Opacity=.5,IsHitTestVisible=false,
                RenderTransformOrigin=new Point(.5,.5)};
            resizeCorner.Child=gripDots;
            for(int i=0;i<3;i++) {
                var dot=UI.Panel(gripDots,13-i*3.1,7+i*3.1,2.4,2.4,1.2,sideInk);
                dot.IsHitTestVisible=false;
            }
        }
        void LayoutGrips() {
            if(resizeCorner==null) return;
            bool left=map.X>.5,upper=map.Y>.5;
            double w=map.ChatW,h=map.ChatH;
            resizeSide.Width=9;resizeSide.Height=h-60;
            Canvas.SetLeft(resizeSide,left?-17:w-26);Canvas.SetTop(resizeSide,30);
            resizeEnd.Width=w-60;resizeEnd.Height=9;
            Canvas.SetLeft(resizeEnd,13);Canvas.SetTop(resizeEnd,upper?0:h-9);
            resizeCorner.Width=resizeCorner.Height=26;
            Canvas.SetLeft(resizeCorner,left?-17:w-43);Canvas.SetTop(resizeCorner,upper?0:h-26);
            resizeCorner.Cursor=left==upper?Cursors.SizeNWSE:Cursors.SizeNESW;
            gripDots.RenderTransform=new ScaleTransform(left?1:-1,upper?1:-1);
        }
        bool ChatShortcuts(KeyEventArgs e) {
            var mods=Keyboard.Modifiers;
            if(!IsChat || gesture!=null || (mods!=ModifierKeys.Control &&
                !(mods==(ModifierKeys.Control|ModifierKeys.Shift) && e.Key==Key.OemPlus))) return false;
            switch(e.Key) {
                case Key.Add:case Key.OemPlus:ZoomChat(prefs.ChatZoom+10);break;
                case Key.Subtract:case Key.OemMinus:ZoomChat(prefs.ChatZoom-10);break;
                case Key.NumPad0:case Key.D0:ZoomChat(100);break;
                case Key.OemComma:ToggleChatMenu();break;
                default:return false;
            }
            e.Handled=true;return true;
        }
    }
}
