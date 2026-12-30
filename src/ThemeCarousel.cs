using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Orbit {
    partial class Island {
        sealed partial class Center {
            static readonly int[][] skies={new[]{0,9,1,2,3,4},new[]{8,7,10,11,12,13},new[]{5,6,14}};
            internal static readonly int[] Order={0,9,1,2,3,4,8,7,10,11,12,13,5,6,14};
            double lastTurn=-10;
            int turn;
            static int ShelfFor(int wall) {
                for(int i=0;i<skies.Length;i++) if(Array.IndexOf(skies[i],wall)>=0) return i;
                return 0;
            }
            void SetPreset(IslandTheme theme) {
                theme.Style(draft);skyGroup=ShelfFor(theme.Wall);
                StyleTab(StudioTab.Edit);
            }
            void Turn(int step,bool keyboard) {
                int from=Array.IndexOf(Order,draft.Wall);
                turn=step;
                SetPreset(IslandTheme.All[Order[(from+step+Order.Length)%Order.Length]]);
                if(keyboard) (step>0?nextTheme:previousTheme).Focus();
            }
            bool NavigateThemes(Key key) {
                if(active!=Section.Studio || studio!=StudioTab.Edit || (key!=Key.Left && key!=Key.Right)) return false;
                Turn(key==Key.Left?-1:1,true);
                return true;
            }
            Button previousTheme,nextTheme;
            void Carousel() {
                var stage=UI.Box(body,0,0,360,144);
                stage.Clip=new RectangleGeometry(new Rect(0,0,360,144),18,18);
                var sky=UI.Box(stage,0,0,360,144);
                sky.IsHitTestVisible=false;
                sampleScene=UI.Put(sky,new IslandScene(true),0,0);
                sampleScene.Size(360,144,draft.Wall,draft.Paint);
                UI.Panel(sky,0,70,360,74,0,CaptionShade);
                string label=draft.Paint==null?draft.Backdrop:"Айлби · "+draft.Backdrop;
                UI.Text(sky,label,16,99,210,20,UI.Paper,true);
                string counter=draft.Paint!=null?"Свой стиль":(Array.IndexOf(Order,draft.Wall)+1)+" / "+Order.Length;
                UI.Text(sky,counter,224,105,119,14,UI.Paper,true,TextAlignment.Right);
                // One animation for the newly selected frame only. Repeated turns
                // replace the visual tree, never queue images or change preferences.
                if(turn!=0 && host.Motion && !host.checking) {
                    var move=new TranslateTransform();
                    sky.RenderTransform=move;
                    move.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(30*turn,0,TimeSpan.FromMilliseconds(270)) {
                        EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}});
                    sky.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(.58,1,TimeSpan.FromMilliseconds(168)));
                }
                turn=0;
                var handle=UI.Box(stage,0,0,360,144);
                handle.Background=UI.Clear;handle.Cursor=Cursors.ScrollWE;
                Point start=new Point();
                handle.MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs ev) {
                    start=ev.GetPosition(handle);handle.CaptureMouse();ev.Handled=true;
                };
                handle.MouseLeftButtonUp+=delegate(object sender,MouseButtonEventArgs ev) {
                    if(!handle.IsMouseCaptured) return;
                    var delta=ev.GetPosition(handle)-start;
                    handle.ReleaseMouseCapture();ev.Handled=true;
                    if(Math.Abs(delta.X)>=28 && Math.Abs(delta.Y)<Math.Abs(delta.X)) Turn(delta.X<0?1:-1,false);
                    else if(delta.Length<6) StyleTab(StudioTab.Themes);
                };
                stage.PreviewMouseWheel+=delegate(object sender,MouseWheelEventArgs ev) {
                    ev.Handled=true;
                    if(ev.Delta==0 || Now-lastTurn<.16) return;
                    lastTurn=Now;Turn(ev.Delta<0?1:-1,false);
                };
                var glass=Artwork.Ink("#B2121828");
                previousTheme=UI.Symbol(stage,9,41,40,"back","Предыдущая тема",delegate{Turn(-1,true);},UI.Paper,glass,21);
                nextTheme=UI.Symbol(stage,311,41,40,"back","Следующая тема",delegate{Turn(1,true);},UI.Paper,glass,21);
                var face=(FrameworkElement)nextTheme.Content;
                face.RenderTransform=new RotateTransform(180,10.5,10.5);
                if(!host.Motion || draft.Paint!=null && !draft.Paint.Animated) {
                    UI.Panel(sky,14,10,104,25,12,glass);
                    UI.Text(sky,"Без анимации",16,13,100,12.5,UI.Paper,false,TextAlignment.Center);
                }
            }
        }
    }
}
