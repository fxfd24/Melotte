using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Orbit {
    // A single packaged drawing per sky. Only the active island and its large
    // preview can tick. The small samples share a separate, downsampled atlas.
    sealed partial class IslandScene:FrameworkElement {
        static readonly ImageBrush[] thumbs=new ImageBrush[IslandLook.Skies.Length];
        static readonly WeakReference[] images=new WeakReference[IslandLook.Skies.Length];
        static readonly Brush shade=Wash("#D8050712","#89030815","#D3080A15");
        static readonly Brush night=Artwork.Ink("#8705080B");
        static readonly Brush[] stars={Artwork.Ink("#8DFDFEFF"),Artwork.Ink("#A5A5EFFA"),Artwork.Ink("#7CFBD8FF")};
        static readonly Brush[] fire={Artwork.Ink("#DCFF9851"),Artwork.Ink("#D5FFA282"),Artwork.Ink("#BEFFC981")};
        static readonly Pen[] rain={Stroke("#353F8AD8",.7),Stroke("#5367B7EE",1),Stroke("#728FD5FF",1.3)};
        static readonly Pen[] traffic={Stroke("#DA7CF8FF",1.5),Stroke("#CCFF8BCD",1.5)};
        static readonly Pen sunlight=Stroke("#D8FFE494",1);
        static Brush Wash(string a,string b,string c) {
            var brush=new LinearGradientBrush(Artwork.ColorOf(a),Artwork.ColorOf(c),90);
            brush.GradientStops.Add(new GradientStop(Artwork.ColorOf(b),.55));
            brush.Freeze();return brush;
        }
        static Pen Stroke(string color,double width) {
            var pen=new Pen(Artwork.Ink(color),width);pen.Freeze();return pen;
        }
        internal static ImageBrush ImageFor(int id,bool small) {
            if(small && thumbs[id]!=null) return thumbs[id];
            var saved=images[id];
            var full=saved==null?null:saved.Target as ImageBrush;
            if(!small && full!=null) return full;
            var image=new BitmapImage();
            using(var source=typeof(IslandScene).Assembly.GetManifestResourceStream("Orbit.Sky"+id)) {
                image.BeginInit();
                image.CacheOption=BitmapCacheOption.OnLoad;
                if(small) image.DecodePixelWidth=352;
                image.StreamSource=source;image.EndInit();
            }
            image.Freeze();
            var brush=new ImageBrush(image){Stretch=Stretch.UniformToFill};
            brush.Freeze();
            if(small) thumbs[id]=brush;
            else images[id]=new WeakReference(brush);
            return brush;
        }
        readonly bool sample;
        int kind=-1;
        ThemeRecipe paint;
        ImageBrush scene;
        double phase;
        internal IslandScene(bool preview=false) {
            sample=preview;IsHitTestVisible=false;ClipToBounds=true;
            RenderOptions.SetBitmapScalingMode(this,BitmapScalingMode.Linear);
        }
        internal void Size(double w,double h,int look,ThemeRecipe recipe=null) {
            if(w!=Width || h!=Height) {Width=w;Height=h;}
            if(look==kind && (paint==recipe || paint!=null && recipe!=null && paint.Code==recipe.Code)) return;
            kind=look;paint=recipe;phase=0;
            var material=recipe!=null && recipe.Kind!=6?null:ImageFor(look,sample && w<200);
            scene=recipe==null?material:ThemePainter.Create(recipe,material);
            InvalidateVisual();
        }
        internal void Frame(double value) {
            if(kind<0 || value==phase || paint!=null && !paint.Animated) return;
            phase=value;InvalidateVisual();
        }
        static double Fraction(double x) {return x-Math.Floor(x);}
        // In-app layers use the illustration's normalized coordinates. Keep
        // bright accents away from glyphs, independent of the UI scale.
        static readonly Brush[] halos={Flare("#6693EBFF"),Flare("#A1FF993F"),Flare("#81FB73F5"),Flare("#94FFFFFF"),Flare("#595071D3"),Flare("#76FF3535")};
        static readonly Brush[] petals={Artwork.Ink("#EAFFB6CE"),Artwork.Ink("#EEC65088"),Artwork.Ink("#EFFFF7F6")};
        static readonly Pen spray=Stroke("#AEE1FFFF",1.1),comet=Stroke("#C5ECFCFF",1.2),mist=Stroke("#6DD2F9FF",.9);
        static readonly Pen shadow=Stroke("#88788BCF",.8);
        static readonly Brush dawn=Wash("#CDF8FBFF","#85FFFFFF","#C7F9FBFF");
        static readonly Brush softDay=Wash("#45FAFBFF","#2EFBFAFF","#76F9FCFF");
        static readonly Brush nightPlate=Wash("#81050C1C","#98030713","#77040A17");
        static readonly Brush dayPlate=Wash("#76FAFCFF","#A9FAFCFF","#81FAFCFF");
        static Brush Flare(string value) {
            Color center=Artwork.ColorOf(value),edge=center;edge.A=0;
            var glow=new RadialGradientBrush(center,edge);
            glow.Freeze();return glow;
        }
        static void Glint(DrawingContext dc,Brush brush,double x,double y,double a,double b) {
            dc.DrawEllipse(brush,null,new Point(x,y),a,b);
        }
        static void Shine(DrawingContext dc,double x,double y,double strength) {
            ChatStarlight.Flare(dc,new Point(x,y),strength*3.1);
        }
        static void WeatherLayer(DrawingContext dc,int mode,double t,double w,double h,bool day) {
            if(mode==1 || mode==6) {
                for(int i=0;i<36;i++) {
                    double pulse=(1+Math.Sin(t*1.6+i*.732))*.5;
                    double x=w*Fraction(.58+i*.63015),y=h*Fraction(.837+i*.27853);
                    double r=.3+pulse*1.1;
                    Glint(dc,day?petals[1]:stars[i%3],x,y,r,r);
                    if(i%9==0 && pulse>.65) Shine(dc,x,y,1+(pulse-.65)*6);
                }
                if(mode==6) {
                    double a=Fraction(t/6.4);
                    if(a<.29) {
                        double x=w*(1.34-5.9*a),y=h*(.05+2.18*a);
                        Glint(dc,halos[0],x,y,6,6);
                        dc.DrawLine(comet,new Point(x,y),new Point(x+w*.14,y-h*.05));
                        dc.DrawLine(mist,new Point(x+w*.14,y-h*.05),new Point(x+w*.24,y-h*.09));
                    }
                }
            } else if(mode==2) {
                // Three depths travel at different velocities along parallel paths.
                for(int i=0;i<52;i++) {
                    double f=Fraction(i*.5837+t*(.53+.27*(i%3)));
                    double len=(6+5*(i%3))*Math.Min(1,h/148);
                    double x=w*Fraction(i*.385162+.19-f*.117),y=(h+36)*f-19;
                    dc.DrawLine(day?shadow:rain[i%3],new Point(x,y),new Point(x-len*.21,y+len));
                }
                for(int j=0;j<5;j++) {
                    double hit=Fraction(t*.83+j*.361);
                    if(hit<.57) dc.DrawEllipse(null,mist,new Point(w*Fraction(.258+j*.31),h*(.8+.17*Fraction(.77*j))),1+14*hit,.5+2.7*hit);
                }
            } else if(mode==3 || mode==4 || mode==5) {
                bool ember=mode==5,petal=mode==4;
                for(int i=0;i<(petal?19:32);i++) {
                    double depth=.38+.6*Fraction(i*.467);
                    double f=Fraction(t*(.07+.14*depth)+i*.771);
                    double x=w*Fraction(.53+i*.719+.21*f+.064*Math.Cos(3*i+f*7)),y=(h+46)*(ember?1-f:f)-23;
                    double r=(petal?3.6:1.8)*depth;
                    if(ember) Glint(dc,halos[1],x,y,r*3,r*3);
                    var material=petal?petals[i%3]:ember?fire[i%3]:stars[0];
                    if(petal) {
                        dc.PushTransform(new RotateTransform(t*(90*depth)+i*67,x,y));
                        Glint(dc,material,x,y,r,r*(.19+.46*Math.Abs(Math.Cos(2*t+i))));
                        dc.Pop();
                    } else Glint(dc,material,x,y,r,r*(ember?1.56:1));
                }
            } else if(mode==7) {
                for(int i=0;i<4;i++) {
                    double speed=t*.45+.68*i;
                    Glint(dc,halos[day?4:i%3],w*(.5+.48*Math.Sin(speed)),h*(.44+.25*Math.Cos(speed*1.3)),w*.35,h*.27);
                }
            }
        }
        void LightPass(DrawingContext dc,double w,double h) {
            double t=phase;
            if(paint!=null) {
                if(paint.Animated) WeatherLayer(dc,paint.Effect,t*(paint.Tempo==1?.44:paint.Tempo==2?1:1.62)+paint.Seed*.001,w,h,paint.Light);
                return;
            }

            if(kind==1) {
                double x=w*(.46+.27*Math.Sin(t*.43));
                Glint(dc,halos[0],x,h*.31,w*.38,h*(.22+.095*Math.Cos(t*.76)));
                Glint(dc,halos[2],w-x,h*.27,w*.19,h*.29);
                for(int i=0;i<25;i++) {
                    double f=Fraction(i*.417);
                    double y=h*(.26+.14*Math.Sin(5*f+t*.86)+.03*Math.Cos(15*f-t*1.32));
                    double length=h*(.14+.06*Math.Cos(i*.6+t));
                    dc.DrawLine(rain[i%2],new Point(w*f,y),new Point(w*f+h*.08,y-length));
                }
            } else if(kind==2 || kind==7) {
                WeatherLayer(dc,2,t*(kind==7?.73:1),w,h,false);
            } else if(kind==4) {
                WeatherLayer(dc,6,t,w,h,false);
            } else if(kind==14) {
                WeatherLayer(dc,4,t*.69,w,h,true);
            }
            // The source is cropped with UniformToFill, including in landscape previews.
            double scale=Math.Max(w/864,h/600);
            dc.PushTransform(new MatrixTransform(scale,0,0,scale,(w-864*scale)/2,(h-600*scale)/2));
            double pulse=.5+.5*Math.Sin(t*1.5);
            if(kind==9) {
                double u=Fraction(t*.071);
                double x=1100*u-118;
                double y=474-.38*x+17*Math.Cos(.008*x);
                double power=Math.Sin(Math.PI*u);
                dc.PushOpacity(.62*power);
                Glint(dc,halos[3],x,y,152,68);
                Glint(dc,halos[4],x-48,y+22,91,40);
                dc.Pop();
                for(int i=0;i<13;i++) {
                    double grain=Fraction(i*.634+t*.065);
                    double at=x-95+190*grain;
                    double py=474-.38*at+17*Math.Cos(.008*at);
                    Glint(dc,halos[3],at,py-9+18*Fraction(i*.297),8,1+3*power);
                }
            } else if(kind==1) {
                for(int i=0;i<19;i++) {
                    double x=365+137*Math.Sin(i*2.54+t*.44),y=360+Fraction(i*.673+t*.03)*221;
                    dc.DrawLine(spray,new Point(x,y),new Point(x+14*Math.Sin(t*2.24+i),y));
                }
            } else if(kind==2) {
                Glint(dc,halos[1],154,157,51+pulse*39,61+pulse*47);
                Glint(dc,halos[1],147,546,41+pulse*18,26);
            } else if(kind==3) {
                Glint(dc,halos[1],642,204,76+Math.Cos(2*t)*22,71+Math.Cos(1.7*t)*13);
                for(int i=0;i<32;i++) {
                    double u=Fraction(t*(.19+.1*Fraction(i*.82))+i*.783);
                    double x=642+36*Math.Sin(2*t+4*i)*u-235*u*Fraction(.82*i);
                    double y=202-246*u+34*Math.Cos(t+i);
                    Glint(dc,fire[i%3],x,y,1.3+1.2*(1-u),2.3+1.4*(1-u));
                }
                for(int i=0;i<14;i++) {
                    double v=Fraction(i*.132+t*.095);
                    Glint(dc,halos[1],600-v*558+48*Math.Sin(v*16),225+v*230,29,10);
                }
            } else if(kind==4) {
                double x=110+660*Fraction(t*.052);
                Shine(dc,x,490-.34*x,6+7*pulse);
            } else if(kind==5) {
                Glint(dc,halos[1],602,171,166+26*pulse,153);
                for(int i=0;i<5;i++) {
                    double x=865-888*Fraction(t*.046+.054*i),y=185+21*Math.Sin(i+18.5)+22*Math.Sin(t*.35+i);
                    double wing=Math.Sin(t*3.2+i*.51)*4;
                    dc.DrawLine(shadow,new Point(x-10,y-wing),new Point(x,y));
                    dc.DrawLine(shadow,new Point(x,y),new Point(x+9,y-wing));
                }
            } else if(kind==6) {
                for(int i=0;i<3;i++) {
                    double theta=t*(i==1?-.22:.19)+i*2.2,rad=i==0?209:i==1?244:273;
                    Shine(dc,520+rad*Math.Cos(theta),260+rad*Math.Sin(theta),4+4.4*Math.Abs(Math.Sin(t*2+i)));
                }
            } else if(kind==7) {
                Glint(dc,halos[2],573,160,131+34*pulse,123+18*pulse);
                double u=Fraction(t/5.6);
                double x=330+535*u*u,y=423-.31*x;
                Glint(dc,halos[0],x,y,68,32);
                for(int i=0;i<8;i++) {
                    double z=x-15*i*(.42+u);
                    if(z<333) break;
                    dc.DrawLine(traffic[i%2],new Point(z,423-.31*z),new Point(z-9,426-.31*z));
                }
            } else if(kind==8 || kind==13) {
                bool city=kind==8;
                int x=city?607:337,y=city?361:325;
                double warm=city?pulse:Math.Pow(pulse,3);
                Glint(dc,halos[5],x,y,42+60*warm,18+38*warm);
                Glint(dc,halos[5],city?756:169,y,23+52*warm,15+31*warm);
                if(city) {
                    for(int i=0;i<14;i++){
                        double f=Fraction(i*.617+t*.12);
                        double at=166+73*Math.Cos(2.51*i+t*.32);
                        dc.DrawLine(sunlight,new Point(at,352+182*f),new Point(at+8,352+182*f));
                    }
                } else {
                    for(int i=0;i<7;i++) {
                        double f=Fraction(i*.619+t*.22);
                        Glint(dc,halos[0],405-f*521,448+35*Math.Cos(f*4.1+i),112+f*57,20+f*47);
                    }
                }
            } else if(kind==10) {
                Glint(dc,halos[1],592,329,49+18*pulse,42+16*pulse);
                Glint(dc,halos[3],370+291*Math.Sin(t*.24),173,264,21);
                for(int i=0;i<26;i++){
                    double f=Fraction(i*.717+t*.037);
                    Glint(dc,fire[i%3],824-846*f,295+143*Math.Cos(3.4*f+i),1.6,1.6);
                }
            } else if(kind==11) {
                double u=Fraction(t*.116);
                Glint(dc,halos[3],524+86*Math.Cos(3*u),366-44*u,87+119*u,37+62*u);
                Glint(dc,halos[1],302+38*Math.Sin(t*.45),289,154,151);
                for(int i=0;i<21;i++) {
                    double f=Fraction(i*.72+t*.055);
                    Glint(dc,stars[0],112+498*f,283+119*Math.Sin(11*i+3*f),1.5,1.5);
                }
            } else if(kind==12) {
                for(int i=0;i<32;i++) {
                    double f=Fraction(i*.653+t*(.46+.58*Fraction(i*.711)));
                    double px=608+20*f+52*Math.Sin(i*3.413);
                    double py=306+261*f*f;
                    dc.DrawLine(spray,new Point(px,py),new Point(px+1.8,py+5+23*f));
                }
                Glint(dc,halos[0],619,531,105+35*pulse,64);
            } else if(kind==14) {
                Glint(dc,halos[1],216,546,66+18*pulse,17);
            }
            dc.Pop();
        }
        protected override void OnRender(DrawingContext dc) {
            double w=ActualWidth,h=ActualHeight;
            if(w<=0 || h<=0 || scene==null) return;
            var bounds=new Rect(0,0,w,h);
            if(paint==null && kind==0) Carbon(dc,w,h,phase);
            else {
                dc.DrawRectangle(scene,null,bounds);
                if(phase!=0) LightPass(dc,w,h);
            }
            if(!sample) {
                bool light=paint!=null?paint.Light:IslandLook.Daylight(kind);
                bool calm=paint==null && (kind==0 || kind==9);
                // Fade the scrim with the spring. A hard change of plate used to
                // flash halfway through unfolding and cover the compact artwork.
                double amount=WindowMap.Clamp((h-64)/104,0,1);
                if(amount<1) {
                    if(amount>0) dc.PushOpacity(1-amount);
                    dc.DrawRectangle(light?dayPlate:paint==null && kind==0?carbonPlate:nightPlate,null,bounds);
                    if(amount>0) dc.Pop();
                }
                if(amount>0) {
                    if(amount<1) dc.PushOpacity(amount);
                    dc.DrawRectangle(light?(calm?softDay:dawn):(calm?night:shade),null,bounds);
                    if(amount<1) dc.Pop();
                }
            }
        }
    }
    partial class Island {
        readonly IslandScene scenery=new IslandScene();
        bool skyAttached;
        double skyTime;
        TimeSpan lastSkyFrame=TimeSpan.MinValue;
        bool WelcomeVisible {get{return !InSettings && !touring && IsChat && welcomeSky!=null && welcomeSky.IsVisible;}}
        bool BackgroundMoving {get{return !InSettings && scenery.IsVisible && scenery.Opacity>0 && (artwork==null || artwork.Animated);}}
        void ScenePulse() {
            bool show=Motion && nativeLayout && IsVisible && IsLoaded && !hidden && !fullScreen;
            bool constellation=show && WelcomeVisible;
            bool animate=constellation || show && (InSettings?center.SceneAnimating:BackgroundMoving);
            if(!constellation && welcomeSky!=null && welcomeSky.Moving) welcomeSky.Run(0,false);
            if(animate && !skyAttached) {
                skyAttached=true;lastSkyFrame=TimeSpan.MinValue;
                CompositionTarget.Rendering+=DrawSky;
            } else if(!animate) {
                StopSky();
                if(!Motion) {
                    scenery.Frame(0);
                    if(InSettings) center.ShowScene(0);
                }
            }
        }
        void StopSky() {
            if(!skyAttached) return;
            CompositionTarget.Rendering-=DrawSky;
            skyAttached=false;
        }
        void InitSky() {
            IsVisibleChanged+=delegate {ScenePulse();};
            Unloaded+=delegate {StopSky();};
        }
        void DrawSky(object sender,EventArgs e) {
            var time=((RenderingEventArgs)e).RenderingTime;
            if(time==lastSkyFrame) return;
            ScenePulse();
            if(!skyAttached) return;
            // Time-based movement at presentation cadence. Do not leap across a
            // scene after a busy dispatcher or resume from a hidden window.
            if(lastSkyFrame!=TimeSpan.MinValue)
                skyTime+=WindowMap.Clamp((time-lastSkyFrame).TotalSeconds,0,.05);
            lastSkyFrame=time;
            if(WelcomeVisible) welcomeSky.Run(Now,heroButton.IsMouseOver || heroButton.IsKeyboardFocused);
            if(InSettings) center.ShowScene(skyTime);
            else if(BackgroundMoving) scenery.Frame(skyTime);
        }
    }
}
