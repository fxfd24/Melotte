using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Orbit {
    partial class Island {
        Canvas compact,banner;
        TextBlock compactText,bannerTitle,bannerBody,bannerValue;
        Image smallArt;
        Meter smallMeter;
        Border bannerIcon;
        Level indicator;
        bool alarm,hasBanner,noticeActive,trackBanner;
        double bannerUntil;
        string lastTrack="";
        int lastVolume=-1,lastBattery=-1;
        bool lastMuted,lastAC;
        void MakeCompact() {
            compact=UI.Box(surface,0,0,156,42);
            compact.Background=UI.Clear;
            DragHandle(compact,true);
            smallArt=UI.Picture(compact,logo,11,8,26,6);
            compactText=UI.Text(compact,"",40,9,76,16,UI.White,true,TextAlignment.Center);
            smallMeter=UI.Put(compact,new Meter(Accent),120,10);
        }
        void CompactClock(string time) {
            var c=countdown.Active && !countdown.Finished ? countdown:stopwatch.Active?stopwatch:null;
            bool song=c==null && media.Playing && media.Title.Length!=0;
            double size=song?252:c==null?156:182;
            string value=song?media.Title:c==null?time:Counter.Format(c.Read(Now),c==countdown);
            if (compactText.Text!=value) compactText.Text=value;
            compactText.Foreground=c==null?UI.White:Accent;
            compactText.FontSize=song?14:16;
            Canvas.SetTop(compactText,song?11:9);
            smallArt.Source=c!=null?logo:media.Cover??logo;
            if (compact.Width!=size) {
                compact.Width=size;
                compactText.Width=size-80;
                Canvas.SetLeft(smallMeter,size-36);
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
            if (expanded || (alarm && icon!="timer")) return;
            if (hasBanner && bannerLink.HasValue && !alarm && icon!="spark") return;
            bannerLink=null;
            bool sound=(icon=="volume"||icon=="mute");
            noticeActive=icon=="bell"||icon=="phone";
            trackBanner=icon=="music";
            banner.Width=sound?242:306;banner.Height=sound?48:66;
            bannerIcon.Width=bannerIcon.Height=sound?28:40;
            Canvas.SetLeft(bannerIcon,sound?10:13);Canvas.SetTop(bannerIcon,sound?10:13);
            bannerIcon.Background=sound?UI.Clear:UI.Well;
            bannerIcon.Child=icon=="music" && media.Cover!=null?
                (FrameworkElement)new Image{Source=media.Cover,Stretch=Stretch.UniformToFill,Clip=new RectangleGeometry(new Rect(0,0,40,40),10,10)}:
                UI.Icon(icon,21,Accent);
            UI.Show(bannerTitle,!sound);UI.Show(bannerBody,!sound);
            UI.Show(bannerValue,sound);UI.Show(indicator,sound);
            bannerTitle.Text=title;bannerBody.Text=body;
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
            RefreshMusic();RefreshClock();
            if (trackBanner && media.Cover!=null)
                bannerIcon.Child=new Image {Source=media.Cover,Stretch=Stretch.UniformToFill,Clip=new RectangleGeometry(new Rect(0,0,40,40),10,10)};
            if (peekDeadline>0 && media.Available) Switch(Page.Music);
            if (media.Playing && media.Title!=lastTrack && media.Title.Length>0) {
                if (prefs.ShowTrack) Banner("music",media.Title,media.Artist.Length>0?media.Artist:media.SourceName,3.3);
                lastTrack=media.Title;
            }
            if (!media.Available) lastTrack="";
        }
    }
}
