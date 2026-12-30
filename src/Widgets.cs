using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Shapes;
using System.Windows.Markup;
using System.Windows.Automation;
using System.Windows.Documents;
using System.Collections.Generic;

namespace Orbit {
    static class UI {
        // Only one main island lives on this UI dispatcher. Rebuild selects
        // semantic paints once. Previews may use the opposite palette explicitly.
        public static readonly Brush Clear=Brushes.Transparent;
        internal static readonly Brush Paper=Artwork.Ink("#F6F8FD"),Carbon=Artwork.Ink("#09131A");
        static readonly Brush grey=Artwork.Ink("#C2CADA"),dim=Artwork.Ink("#98A4BC"),well=Artwork.Ink("#181A20"),soft=Artwork.Ink("#252831");
        static readonly Brush navy=Artwork.Ink("#101C36"),slate=Artwork.Ink("#314366"),stone=Artwork.Ink("#475673");
        static readonly Brush snow=Artwork.Ink("#EDFFFFFF"),mist=Artwork.Ink("#D9E3F5");
        internal static bool Day {get;set;}
        internal static Brush MainInk(bool day) {return day?navy:Paper;}
        internal static Brush Secondary(bool day) {return day?slate:grey;}
        internal static Brush Surface(bool day) {return day?snow:well;}
        internal static Brush Key(bool day) {return day?mist:soft;}
        public static Brush White {get{return MainInk(Day);}}
        public static Brush Grey {get{return Secondary(Day);}}
        public static Brush Dim {get{return Day?stone:dim;}}
        public static Brush Dark {get{return Day?Brushes.White:Carbon;}}
        public static Brush Well {get{return Surface(Day);}}
        public static Brush Soft {get{return Key(Day);}}
        static readonly Dictionary<string,Brush> paintCache=new Dictionary<string,Brush>();
        internal static Brush Tone(string night,string day) {
            string key=Day?day:night;
            Brush value;
            if(!paintCache.TryGetValue(key,out value)) paintCache[key]=value=Artwork.Ink(key);
            return value;
        }
        public static readonly Brush[] Colors={Artwork.Ink("#72E6EB"),Artwork.Ink("#BEA7FF"),
            Artwork.Ink("#8AE7AE"),Artwork.Ink("#FFB57C")};
        public static T Put<T>(Canvas parent,T item,double x,double y) where T:FrameworkElement {
            Canvas.SetLeft(item,x); Canvas.SetTop(item,y);
            parent.Children.Add(item);return item;
        }
        public static Canvas Box(Canvas parent,double x,double y,double w,double h) {
            var c=new Canvas {Width=w,Height=h};
            if (parent!=null) Put(parent,c,x,y);return c;
        }
        public static Border Panel(Canvas parent,double x,double y,double w,double h,double radius,Brush brush) {
            return Put(parent,new Border {Width=w,Height=h,CornerRadius=new CornerRadius(radius), Background=brush},x,y);
        }
        public static TextBlock Text(Canvas parent,string value,double x,double y,double w,double size,Brush ink,bool bold=false,TextAlignment align=TextAlignment.Left) {
            var t=new TextBlock {Text=value,FontSize=size,FontWeight=bold ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground=ink,Width=w,TextTrimming=TextTrimming.CharacterEllipsis,TextWrapping=TextWrapping.NoWrap,
                IsHitTestVisible=false,TextAlignment=align};
            Typography.SetNumeralAlignment(t,FontNumeralAlignment.Tabular);
            return Put(parent,t,x,y);
        }
        public static void Show(UIElement el,bool visible) {el.Visibility=visible?Visibility.Visible:Visibility.Collapsed;}
        public static void Name(FrameworkElement el,string name) {
            AutomationProperties.SetName(el,name);
            el.ToolTip=name;
        }
        public static Image Picture(Canvas parent,ImageSource image,double x,double y,double side,double radius) {
            var i = new Image { Width=side, Height=side,Source=image,Stretch=Stretch.UniformToFill,IsHitTestVisible=false };
            i.Clip=new RectangleGeometry(new Rect(0,0,side,side),radius,radius);
            RenderOptions.SetBitmapScalingMode(i,BitmapScalingMode.HighQuality);
            return Put(parent,i,x,y);
        }

        static readonly Dictionary<string,string> Paths=new Dictionary<string,string> {
            {"device","M8 2 H16 Q19 2 19 5 V19 Q19 22 16 22 H8 Q5 22 5 19 V5 Q5 2 8 2 M10 18.5 H14"},
            {"scan","M3 9 V4 H8 M16 4 H21 V9 M21 15 V20 H16 M8 20 H3 V15 M3 12 H21"},
            {"leaf","M5 19 L15 9 M8 16 C1 5 15 5 21 3 C20 15 19 21 8 16"},
            {"game","M8 7 H16 C20 6 23 19 20 20 Q18 21 15 17 H9 Q6 21 4 20 C1 19 4 6 8 7 M7 12 H11 M9 10 V14 M15 13 H15.5 M17 11 H17.5"},
            {"key","M10 15 A6 6 0 1 1 13 12 L21 4 M17 8 L20 11 M14 11 L16 13"},
            {"moon","M20.5 15 A9 9 0 0 1 9 3.5 A9 9 0 1 0 20.5 15"},
            {"grid","M4,3 H9 V9 H3 V4 Q3,3 4,3 M15,3 H20 Q21,3 21,4 V9 H15 Z M3,15 H9 V21 H4 Q3,21 3,20 Z M15,15 H21 V20 Q21,21 20,21 H15 Z"},
            {"send","M12 20 V4 M5 11 L12 4 19 11"},
            {"more","M4,12 h1 M11.5,12 h1 M19,12 h1"},
            {"history","M3 9 A9 9 0 1 1 3.8 16 M3 3 V9 H9 M12 7 V12 L15 14"},
            {"chat","M7 4 H17 Q21 4 21 8 V14 Q21 18 17 18 H11 L6 21 V18 Q3 18 3 14 V8 Q3 4 7 4 Z"},
            {"cube","M12 2 L21 7 21 17 12 22 3 17 3 7 Z M3 7 L12 12 21 7 M12 12 V22"},
            {"pc","M5 4 H19 Q21 4 21 6 V15 Q21 17 19 17 H5 Q3 17 3 15 V6 Q3 4 5 4 M8 21 H16 M12 17 V21"},
            {"info","M12 2 A10 10 0 1 1 11.99 2 Z M12 11 V17 M12 7 V7.5"},
            {"shield","M12 2 Q17 5 21 5 V11 Q21 18 12 22 Q3 18 3 11 V5 Q7 5 12 2 Z M8 12 L11 15 16 9"},
            {"arrow","M6 17 L17 6 M7 6 H17 V16"},
            {"pointer","M4 3 L21 12 14 14 11 21 Z"},
            {"copy","M9 8 H20 V21 H9 Z M5 16 H4 V3 H15 V4"},
            {"stop","M6 6 H18 V18 H6 Z"},
            {"search","M17 10 A7 7 0 1 1 3 10 A7 7 0 1 1 17 10 M15 15 L21 21"},
            {"cloud","M6 18 A4 4 0 0 1 6 10 A6 6 0 0 1 18 10 A4 4 0 0 1 18 18 Z"},
            {"spark","M11,2 C12,9 13,10 20,11 C13,12 12,13 11,21 C10,13 9,12 2,11 C9,10 10,9 11,2Z M20,2 V7 M17.5,4.5 H22.5"},
            {"play","M6,4 Q6,2 8,3 L21,11 Q22.5,12 21,13 L8,21 Q6,22 6,20Z"},
            {"pause","M5,4 Q5,3 6,3 H9 Q10,3 10,4 V20 Q10,21 9,21 H6 Q5,21 5,20Z M14,4 Q14,3 15,3 H18 Q19,3 19,4 V20 Q19,21 18,21 H15 Q14,21 14,20Z"},
            {"next","M3,5 Q3,3.5 5,4.5 L16,11 Q17.5,12 16,13 L5,19.5 Q3,20.5 3,19Z M18,4 H21 V20 H18Z"},
            {"prev","M21,5 Q21,3.5 19,4.5 L8,11 Q6.5,12 8,13 L19,19.5 Q21,20.5 21,19Z M3,4 H6 V20 H3Z"},
            {"pin","M9,3 H15 M9.5,3 L8.5,11 5,14 V16 H19 V14 L15.5,11 14.5,3 M12,16 V22"},
            {"up","M5,15 L12,8 19,15"},
            {"down","M5,9 L12,16 19,9"},
            {"gear","M9.6,2.4 L14.4,2.4 15.1,5.1 16.9,6.1 19.7,5.5 22,9.5 20,11.3 20,13 22,15 19.7,19 16.9,18.3 15,19.4 14.4,22 9.6,22 9,19.4 7.1,18.3 4.3,19 2,15 4,13 4,11.3 2,9.5 4.3,5.5 7.1,6.1 8.9,5.1Z M15.4,12.2 A3.4,3.4 0 1 1 8.6,12.2 A3.4,3.4 0 1 1 15.4,12.2Z"},
            {"music","M9,17 V5 L20,3 V15 M9,9 L20,7 M9,17 A3.4,3.1 0 1 1 2.2,17 A3.4,3.1 0 1 1 9,17 M20,15 A3.4,3.1 0 1 1 13.2,15 A3.4,3.1 0 1 1 20,15"},
            {"timer","M20.5,13.3 A8.5,8.5 0 1 1 3.5,13.3 A8.5,8.5 0 1 1 20.5,13.3 M9,1.8 H15 M12,2 V4 M12,13.3 L15,9 M18,7 L20,5"},
            {"folder","M2,7 Q2,4 5,4 H9 L12,7 H19 Q22,7 22,10 V17 Q22,20 19,20 H5 Q2,20 2,17 Z M3,10 H21"},
            {"volume","M3,9 H7 L12,5 V19 L7,15 H3Z M16,9 Q19,12 16,15 M19,5.8 Q25,12 19,18.2"},
            {"mute","M3,9 H7 L12,5 V19 L7,15 H3Z M16,10 L21,15 M16,15 L21,10"},
            {"reset","M4,10 A8.5,8.5 0 1 1 6,18 M4,4 V10 H10"},
            {"plus","M5,12 H19 M12,5 V19"},
            {"minus","M5,12 H19"},
            {"back","M11,5 L4,12 11,19 M4,12 H20"},
            {"check","M4,12 L10,18 20,6"},
            {"close","M6,6 L18,18 M6,18 L18,6"},
            {"file","M13,2 H6 Q4,2 4,4 V20 Q4,22 6,22 H18 Q20,22 20,20 V9Z M13,2 V9 H20 M8,14 H16 M8,17 H14"},
            {"bolt","M14,2 L4,13 H11 L10,22 20,10 H13Z"},
            {"phone","M5,3 H9 L10,8 8,10 Q10,14 14,16 L16,14 21,15 V19 Q21,21 19,21 C11,21 3,13 3,5Z"},
            {"mic","M8,6 A4,4 0 1 1 16,6 V11 A4,4 0 1 1 8,11 Z M4,10 A8,8 0 0 0 20,10 M12,18 V22 M9,22 H15"},
            {"bell","M12,3 Q5,3 5,11 L3,17 H21 L19,11 Q19,3 12,3 M10,20 Q12,23 14,20"},
            {"power","M12,2 V12 M6,5 A9,9 0 1 0 18,5"},
            {"drop","M12,2 V15 M7,10 L12,15 17,10 M3,14 V18 Q3,21 6,21 H18 Q21,21 21,18 V14"},
            {"pulse","M2,12 H6 L10,3 L14,21 L18,12 H22"}
        };
        static readonly Dictionary<string,Geometry> Shapes=new Dictionary<string,Geometry>();
        public static FrameworkElement Icon(string id,double size,Brush ink) {
            Geometry g;
            if (!Shapes.TryGetValue(id,out g)) {
                g=Geometry.Parse(Paths[id]); g.Freeze(); Shapes[id]=g;
            }
            bool solid=id=="play"||id=="pause"||id=="next"||id=="prev"||id=="bolt";
            var shape = new Path {Data=g,Stroke=solid?null:ink, Fill=solid?ink:null,StrokeThickness=id=="more"?3.4:1.85,
                StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round,
                RenderTransform=new ScaleTransform(size/24,size/24),IsHitTestVisible=false};
            var c=new Canvas {Width=size,Height=size,IsHitTestVisible=false};
            c.Children.Add(shape); return c;
        }
        // Use the native ScrollBar and Track so wheel, keyboard, touch and
        // thumb dragging keep their usual behaviour in a compact dark panel.
        static readonly Style RailStyle=(Style)XamlReader.Parse(
            @"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
               xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ScrollBar'>
            <Setter Property='Width' Value='10'/>
            <Setter Property='Template'>
              <Setter.Value><ControlTemplate TargetType='ScrollBar'>
                <Grid Background='Transparent'>
                  <Grid.Resources>
                    <Style TargetType='RepeatButton'>
                      <Setter Property='Focusable' Value='False'/>
                      <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='RepeatButton'>
                        <Border Background='Transparent'/>
                      </ControlTemplate></Setter.Value></Setter>
                    </Style>
                  </Grid.Resources>
                  <Track x:Name='PART_Track' IsDirectionReversed='True' Orientation='Vertical'>
                    <Track.DecreaseRepeatButton><RepeatButton Command='{x:Static ScrollBar.PageUpCommand}'/></Track.DecreaseRepeatButton>
                    <Track.Thumb><Thumb MinHeight='14'><Thumb.Template>
                      <ControlTemplate TargetType='Thumb'>
                        <Grid Background='Transparent'><Border x:Name='handle' Width='3' CornerRadius='3' Background='#68728A'/></Grid>
                        <ControlTemplate.Triggers>
                          <Trigger Property='IsMouseOver' Value='True'>
                            <Setter TargetName='handle' Property='Width' Value='5'/>
                            <Setter TargetName='handle' Property='Background' Value='#A4AEC3'/>
                          </Trigger>
                          <Trigger Property='IsDragging' Value='True'>
                            <Setter TargetName='handle' Property='Background' Value='#D6E4FC'/>
                          </Trigger>
                        </ControlTemplate.Triggers>
                      </ControlTemplate>
                    </Thumb.Template></Thumb></Track.Thumb>
                    <Track.IncreaseRepeatButton><RepeatButton Command='{x:Static ScrollBar.PageDownCommand}'/></Track.IncreaseRepeatButton>
                  </Track>
                </Grid>
              </ControlTemplate></Setter.Value>
            </Setter></Style>");
        public static void ScrollRail(ScrollViewer view) {
            view.Resources[typeof(System.Windows.Controls.Primitives.ScrollBar)]=RailStyle;
            view.Resources[SystemParameters.VerticalScrollBarWidthKey]=10.0;
            view.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
            view.PanningMode=PanningMode.VerticalOnly;
        }
        const string TemplateMarkup=
            @"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
              xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>
              <Grid x:Name='baseGrid' RenderTransformOrigin='0.5,0.5'>
              <Border Background='{TemplateBinding Background}' CornerRadius='{Binding Tag,RelativeSource={RelativeSource TemplatedParent}}'/>
              <Border x:Name='hit' Background='Transparent' BorderThickness='1.5' CornerRadius='{Binding Tag,RelativeSource={RelativeSource TemplatedParent}}'/>
              <ContentPresenter VerticalAlignment='Center' HorizontalAlignment='Center'/>
              </Grid>
              <ControlTemplate.Triggers>
                <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='hit' Property='Background' Value='#19FFFFFF'/></Trigger>
                <Trigger Property='IsPressed' Value='True'><Setter TargetName='hit' Property='Background' Value='#34000000'/>
                <Setter TargetName='baseGrid' Property='RenderTransform'><Setter.Value><ScaleTransform ScaleX='0.96' ScaleY='0.96'/></Setter.Value></Setter></Trigger>
                <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='hit' Property='BorderBrush' Value='#BBFFFFFF'/></Trigger>
                <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.38'/></Trigger>
              </ControlTemplate.Triggers></ControlTemplate>";
        static readonly ControlTemplate BtnTemplate=(ControlTemplate)XamlReader.Parse(TemplateMarkup);
        static readonly ControlTemplate DayTemplate=(ControlTemplate)XamlReader.Parse(TemplateMarkup.Replace("#19FFFFFF","#160A2155").Replace("#BBFFFFFF","#1A3176"));
        public static Button Button(Canvas parent,double x,double y,double w,double h,object child,string hint,Action act,Brush bg=null,double radius=28) {
            var b=new Button {Template=Day?DayTemplate:BtnTemplate, Width=w, Height=h, Content=child, Cursor=Cursors.Hand,
                Background=bg??Clear, Tag=new CornerRadius(Math.Min(h/2,radius)),
                Foreground=White, FontSize=13,FontWeight=FontWeights.SemiBold,FocusVisualStyle=null};
            Name(b,hint);
            if (act!=null) b.Click+=delegate {act();};
            return Put(parent,b,x,y);
        }
        public static Button Symbol(Canvas parent,double x,double y,double side,string icon,string label,Action act,Brush ink=null,Brush bg=null,double size=18) {
            return Button(parent,x,y,side,side,Icon(icon,size,ink??White),label,act,bg);
        }
    }

    sealed class Level : FrameworkElement {
        public Action<double,bool> Move;
        public Brush Fill;
        double value;
        public bool Scrubbing {get{return IsMouseCaptured;}}
        public double Value {get {return value;} set {
            double next=Math.Max(0,Math.Min(1,value));
            if (this.value!=next) {this.value=next;InvalidateVisual();}
        }}
        public Level(double w, Brush ink, string name, Action<double,bool> move) {
            Width=w;Height=26;Fill=ink;Move=move;Focusable=true;
            Cursor=Cursors.Hand; UI.Name(this,name);
            MouseEnter+=delegate{InvalidateVisual();};
            MouseLeave+=delegate{InvalidateVisual();};
            IsKeyboardFocusedChanged+=delegate{InvalidateVisual();};
        }
        protected override void OnRender(DrawingContext dc) {
            double x=5+(Width-10)*value, r=IsMouseOver||IsMouseCaptured||IsKeyboardFocused?3.5:2.5;
            dc.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,Width,Height));
            dc.DrawRoundedRectangle(UI.Tone("#806982A3","#657285A4"),null,new Rect(5,13-r,Width-10,2*r),r,r);
            dc.DrawRoundedRectangle(Fill,null,new Rect(5,13-r,x-5,2*r),r,r);
            if (IsEnabled) dc.DrawEllipse(UI.White,null,new Point(x,13),r+2,r+2);
        }
        void Set(MouseEventArgs e,bool final) {
            Value=(e.GetPosition(this).X-5)/(Width-10);Move(value,final);e.Handled=true;
        }
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) {CaptureMouse();Set(e,false);}
        protected override void OnMouseMove(MouseEventArgs e) {if (Scrubbing) Set(e,false);}
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) {
            if (Scrubbing) {ReleaseMouseCapture();Set(e,true);InvalidateVisual();}
        }
        protected override void OnKeyDown(KeyEventArgs e) {
            if (e.Key!=Key.Left && e.Key!=Key.Right) return;
            Value+=(e.Key==Key.Right?.02:-.02);Move(value,true);e.Handled=true;
        }
    }

    sealed class Meter : FrameworkElement {
        readonly double[] bands={.4,.78,.56,1,.62,.34};
        readonly double[] levels=new double[6];
        public Brush Ink;
        public Meter(Brush ink) {Width=25;Height=22;Ink=ink;Update(0,0,false);}
        public void Update(double peak,double time,bool animate) {
            bool redraw=false;
            for (int i=0;i<6;i++) {
                double n=animate?Math.Min(1,Math.Sqrt(peak)*1.6)*(.62+.38*Math.Sin(i*2.7+time*(7+i))):0;
                double h=2+bands[i]*(9+10*n)+4*n;
                if (Math.Abs(levels[i]-h)>.08) {levels[i]=h;redraw=true;}
            }
            if (redraw) InvalidateVisual();
        }
        protected override void OnRender(DrawingContext dc) {
            for(int i=0;i<6;i++)dc.DrawRoundedRectangle(Ink,null,new Rect(i*4.4,11-levels[i]/2,2.7,levels[i]),1.35,1.35);
        }
    }
}
