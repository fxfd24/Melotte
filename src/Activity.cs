using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Orbit {
    partial class Island {
        Canvas compact,banner;
        Orbi smallPlanet;
        TextBlock weatherLabel;
        TextBlock compactText,bannerTitle,bannerBody,bannerValue;
        Meter smallMeter;
        Border bannerIcon;
        Level indicator;
        bool alarm,hasBanner,noticeActive,trackBanner;
        double bannerUntil;
        string lastTrack="";
        int lastVolume=-1,lastBattery=-1;
        bool lastMuted,lastAC;
        void MakeCompact() {
            compact=UI.Box(surface,0,0,66,48);
            compact.Background=UI.Clear;
            DragHandle(compact,true);
            compactText=UI.Text(compact,"",40,9,76,16,UI.White,true,TextAlignment.Center);
            smallMeter=UI.Put(compact,new Meter(Accent),120,10);
            weatherLabel=UI.Text(compact,"",8,26,93,12.5,UI.Grey,true,TextAlignment.Center);
            UI.Show(weatherLabel,false);
            smallPlanet=UI.Put(compact,new Orbi(true),4,2);
            smallPlanet.Set(Model.Neural(BrainKey),Orbi.Mood.Ready,false);
            UI.Name(compact,"Открыть чат с Айлби  ·  Потяни, чтобы переместить островок");
        }
        void CompactClock(string time) {
            if(ShowRecord()) return;
            bool classic=prefs.Appearance==2;
            if(!classic) {
                bool weather=prefs.Appearance==1;
                double target=weather?165:68;
                if(compact.Width!=target || compact.Height!=48) {
                    compact.Width=target;compact.Height=48;
                    UI.Show(smallMeter,false);smallPlanet.RenderTransform=Transform.Identity;
                    UI.Show(smallPlanet,true);UI.Show(compactText,weather);UI.Show(weatherLabel,weather);
                    Canvas.SetLeft(smallPlanet,target-64);Canvas.SetTop(smallPlanet,2);
                    if(weather) compact.ToolTip=weatherHint;
                    Canvas.SetLeft(compactText,8);Canvas.SetTop(compactText,2);
                    compactText.Width=93;compactText.Foreground=UI.White;compactText.FontSize=17;
                    if(!expanded && !hasBanner && !alarm) Retarget();
                }
                smallPlanet.Set(Model.Neural(BrainKey),chatGeneration==null?Orbi.Mood.Ready:ReplyExpression,animatingFaces);
                if(weather && compactText.Text!=WeatherShort) compactText.Text=WeatherShort;
                if(weather) {
                    var detail=String.IsNullOrEmpty(sky)?"Погода":sky;
                    if(weatherLabel.Text!=detail) weatherLabel.Text=detail;
                }
                return;
            }
            if(compact.Height!=42) {
                UI.Show(weatherLabel,false);UI.Show(smallPlanet,true);UI.Show(smallMeter,true);UI.Show(compactText,true);
                smallPlanet.RenderTransform=new ScaleTransform(.83,.83);
                Canvas.SetTop(smallPlanet,3);
                Canvas.SetLeft(compactText,37);Canvas.SetLeft(smallMeter,7);compact.Height=42;
            }
            var c=countdown.Active && !countdown.Finished ? countdown:stopwatch.Active?stopwatch:null;
            bool song=c==null && prefs.MusicLook!=3 && media.Playing && media.Title.Length!=0;
            double size=song?252:c==null?156:182;
            string value=song?media.Title:c==null?time:Counter.Format(c.Read(Now),c==countdown);
            if (compactText.Text!=value) compactText.Text=value;
            compactText.Foreground=c==null?UI.White:Accent;
            compactText.FontSize=song?14:16;
            Canvas.SetTop(compactText,song?11:9);
            smallPlanet.Set(Model.Neural(BrainKey),chatGeneration==null?Orbi.Mood.Ready:ReplyExpression,animatingFaces);
            if (compact.Width!=size) {
                compact.Width=size;
                compactText.Width=size-94;
                Canvas.SetLeft(smallPlanet,size-56);
                if (!expanded && !hasBanner && !alarm) Retarget();
            }
        }
        void MakeBanner() {
            banner=UI.Box(surface,0,0,306,66);
            banner.Background=UI.Clear;
            DragHandle(banner,true);
            bannerIcon=UI.Panel(banner,13,13,40,40,14,UI.Well);
            bannerTitle=UI.Text(banner,"",64,11,225,15,UI.White,true);
            bannerBody=UI.Text(banner,"",64,33,225,13,UI.Grey);
            bannerValue=UI.Text(banner,"",185,14,42,14,UI.White,true,TextAlignment.Right);
            indicator=UI.Put(banner,new Level(134,Accent,"Громкость",null),43,11);
            indicator.IsEnabled=false;indicator.IsHitTestVisible=false;indicator.Focusable=false;
        }
        void Banner(string icon,string title,string body,double seconds) {
            if (expanded || (alarm && icon!="timer") || quick && (icon=="music" || icon=="volume" || icon=="mute")) return;
            if(quick) QuickExit(false);
            if (hasBanner && bannerLink.HasValue && !alarm && icon!="spark") return;
            bannerLink=null;
            bool sound=(icon=="volume"||icon=="mute");
            noticeActive=icon=="bell"||icon=="phone";
            trackBanner=icon=="music";
            banner.Width=sound?242:306;banner.Height=sound?48:66;
            bool greeting=icon=="welcome";
            foldingGreeting=false;
            bannerIcon.Width=greeting?60:sound?28:40;
            bannerIcon.Height=greeting?44:sound?28:40;
            Canvas.SetLeft(bannerIcon,greeting?224:sound?10:13);Canvas.SetTop(bannerIcon,greeting?11:sound?10:13);
            Canvas.SetLeft(bannerTitle,greeting?20:64);Canvas.SetLeft(bannerBody,greeting?20:64);
            bannerTitle.Width=bannerBody.Width=greeting?Double.NaN:225;
            bannerTitle.Opacity=bannerBody.Opacity=greeting?0:1;
            bannerIcon.Background=sound||greeting?UI.Clear:UI.Well;
            if(greeting) {
                var face=new Orbi(true){RenderTransform=greetingScale};
                face.Set(Model.Neural(BrainKey),Orbi.Mood.Done,FaceMotion);
                bannerIcon.Child=face;
            } else bannerIcon.Child=icon=="music" && media.Cover!=null?
                (FrameworkElement)new Image{Source=media.Cover,Stretch=Stretch.UniformToFill,Clip=new RectangleGeometry(new Rect(0,0,40,40),10,10)}:
                UI.Icon(icon,21,Accent);
            UI.Show(bannerTitle,!sound);UI.Show(bannerBody,!sound);
            UI.Show(bannerValue,sound);UI.Show(indicator,sound);
            bannerTitle.Text=title;bannerBody.Text=body;
            if(greeting) MeasureGreeting();
            indicator.Value=devices.Muted?0:devices.Volume/100.0;
            bannerValue.Text=devices.Muted?"0%":devices.Volume+"%";
            hasBanner=true;bannerUntil=Now+seconds;
            Retarget();
        }
        void ClearNotice() {if (noticeActive) ClearBanner();}
        void ClearAlarm() {if (alarm) {alarm=false;ClearBanner();}}
        void ClearBanner() {
            if (!hasBanner) return;
            bannerLink=null;
            hasBanner=noticeActive=trackBanner=false;
            if(bannerIcon.Child is Orbi) {
                foldingGreeting=!expanded && !recordVisible && !quick;
                bannerIcon.Child=null;
            }
            bannerTitle.Text=bannerBody.Text="";
            Retarget();
        }
        void NoticeReceived(string app,string title,string body,bool call) {
            if (hidden||fullScreen||expanded) return;
            Banner(call?"phone":"bell",prefs.Private?app:title,prefs.Private?(call?"Входящий звонок":"Новое уведомление"):
                app+(String.IsNullOrEmpty(body)?"":"  ·  "+body),call?7:4);
        }
        void DeviceChanged() {
            RefreshDevice();
            if (lastVolume>=0 && devices.HasAudio && (devices.Volume!=lastVolume || devices.Muted!=lastMuted) && prefs.ShowVolume)
                Banner(devices.Muted?"mute":"volume","","",1.4);
            if (lastBattery>=0 && devices.HasBattery) {
                if (lastAC!=devices.OnAC)
                    Banner("bolt",devices.OnAC?"Питание подключено":"Питание от батареи","Заряд  ·  "+devices.Battery+"%",3);
                else if (!devices.OnAC && devices.Battery<=20 && lastBattery>20)
                    Banner("bolt","Низкий заряд  ·  "+devices.Battery+"%","Подключи зарядное устройство",6);
            }
            lastVolume=devices.HasAudio?devices.Volume:-1;
            lastMuted=devices.Muted;lastAC=devices.OnAC;lastBattery=devices.HasBattery?devices.Battery:-1;
        }
        void MediaChanged() {
            RefreshMusic();
            SyncQuick(media.Available,media.Playing,media.Cover,media.Title,media.Artist.Length>0?media.Artist:media.SourceName,media.Paused);
            if (trackBanner && media.Cover!=null)
                bannerIcon.Child=new Image {Source=media.Cover,Stretch=Stretch.UniformToFill,Clip=new RectangleGeometry(new Rect(0,0,40,40),10,10)};
            if (peekDeadline>0 && media.Available) Switch(Page.Music);
        }
    }
}
