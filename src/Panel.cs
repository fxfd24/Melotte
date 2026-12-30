using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Orbit {
    enum Page { Music, Time, Files, Stats, Options, Agent }

    partial class Island {
        const double Wide=394, Tall=334;
        static readonly CultureInfo Russian=CultureInfo.GetCultureInfo("ru-RU");
        static readonly string[] TabNames={"Плеер","Время","Файлы","Система"};
        static readonly string[] TabIcons={"music","timer","folder","pulse"};
        static readonly int[] Presets={5,15,25,45};
        readonly BitmapSource logo=Artwork.Logo(96,false);
        BitmapSource night;
        Brush Accent {get {return UI.Colors[prefs.Accent];}}
        Page page=Page.Music, lastPage=Page.Music;
        Canvas panelHead,dashboard, work, options, timerPage, musicPage, filePage;
        TextBlock date,clock,power,readout,track,artist,elapsed,remaining,lapText,volumeNumber;
        Button pin,mute,start,play,watchMode,timerMode;
        Button[] presets=new Button[4], tabs=new Button[4];
        Canvas adjust, lapRow;
        Image album;
        Meter playerMeter;
        Level timeline, volume;
        bool watch;
        int laps;
        double lastLap;
        int previousStart=-1,previousPlay=-1,previousMute=-1;
        string previousDate;
        void MakeDashboard() {
            dashboard=UI.Box(surface,0,0,Wide,AssistantTall);
            var head=panelHead=UI.Box(dashboard,16,11,362,36);
            head.Background=UI.Clear;
            DragHandle(head, false);
            panelFold=UI.Symbol(head,-3,1,34,prefs.Bottom?"down":"up","Свернуть  ·  Esc",ClosePanel,UI.Grey);
            clock=UI.Text(head,"",38,5,55,18,UI.White,true);
            date=UI.Text(head,"",95,9,78,13,UI.Grey);
            power=UI.Text(head,"",172,9,54,13,Accent,true,TextAlignment.Right);
            pin=UI.Symbol(head,235,1,34,"pin","Закрепить панель",delegate {pinned=!pinned;UpdatePin();});
            UI.Symbol(head,272,1,34,"gear","Настройки",delegate{Switch(page==Page.Options?lastPage:Page.Options);},UI.Grey);
            var shortcut=UI.Box(head,312,-2,52,40);shortcut.Background=UI.Clear;
            panelPlanet=UI.Put(shortcut,new Orbi(true),-1,1);
            panelPlanet.RenderTransform=new ScaleTransform(.88,.88);
            panelPlanet.Set(Model.Neural(BrainKey),Orbi.Mood.Ready,false);
            PlanetHandle(shortcut,"Открыть чат с Айлби");
            UpdatePin();

            work=UI.Box(dashboard,17,56,360,260);
            MakeTime();
            MakeMusic();
            MakeStats();
            filePage=UI.Box(work,0,0,360,172);
            RefreshFiles();

            mute=UI.Symbol(work,-3,176,36,"volume","Отключить звук",delegate{ChangeMute(!devices.Muted);});
            volume=UI.Put(work,new Level(272,Accent,"Громкость",delegate(double val,bool final) {
                if(final && devices.HasAudio) VolumeTo((int)Math.Round(val*100));
                else devices.SetVolume((int)Math.Round(val*100));
            }),38,181);
            volumeNumber=UI.Text(work,"",311,184,45,14,UI.Grey,true,TextAlignment.Right);
            UI.Panel(work,0,220,360,43,21.5,UI.Well);
            for (int i=0;i<tabs.Length;i++) {
                Page dest=(Page)i;
                tabs[i]=UI.Button(work,4+i*86,224,i==3?94:86,35,null,TabNames[i],delegate{Switch(dest);});
            }
            if(options==null) options=UI.Box(null,0,0,360,522);
            if(center!=null) center.Attach(dashboard);
            MakeOptions();
            MakeAssistant();
            MakeProgress();
            SelectPage();
            previousDate=null;
            previousStart=previousPlay=previousMute=-1;
            RefreshDevice();
            RefreshMusic();
            RefreshTime();
        }
        void UpdatePin() {
            pin.Content=UI.Icon("pin",18,pinned?Accent:UI.Grey);
            pin.Background=pinned?UI.Soft:UI.Clear;
            UI.Name(pin,pinned?"Открепить панель":"Закрепить панель");
        }
        void Switch(Page destination) {
            if(destination==Page.Options && center==null) {OpenCenter(Section.Home);return;}
            bool entering=destination==Page.Agent && page!=Page.Agent && page!=Page.Options;
            if(page==Page.Agent && page!=destination) HoldHints();
            if(page==Page.Options && destination!=page) LeaveSettings();
            if (page==Page.Agent && destination!=page) CancelAssistant();
            page=destination;
            if(entering && phraseBox!=null && phraseBox.Text.Length==0) RefreshHints();
            else if(destination==Page.Agent) HoldHints();
            if (page!=Page.Options && page!=Page.Agent) lastPage=page;
            SelectPage();
            if (expanded) Retarget();
        }
        void SelectPage() {
            UI.Show(panelHead,page!=Page.Agent && page!=Page.Options);
            UI.Show(work,page!=Page.Options && page!=Page.Agent);
            UI.Show(assistant,page==Page.Agent && !Observing);
            UI.Show(working,Observing);
            AnimateAgent();
            UI.Show(timerPage,page==Page.Time);
            UI.Show(musicPage,page==Page.Music);
            UI.Show(filePage,page==Page.Files);
            UI.Show(statsPage,page==Page.Stats);
            if (page==Page.Stats) RefreshStats();
            for (int i=0;i<tabs.Length;i++) {
                var selected=(int)page==i;
                var ink=selected ? Accent:UI.Grey;
                tabs[i].Background=selected?UI.Soft:UI.Clear;
                var group=new StackPanel { Orientation=Orientation.Horizontal, IsHitTestVisible=false };
                group.Children.Add(UI.Icon(TabIcons[i],17,ink));
                group.Children.Add(new TextBlock {Text=TabNames[i],Margin=new Thickness(5,-1,0,0),Foreground=ink});
                tabs[i].Content=group;
            }
        }
        void MakeTime() {
            timerPage=UI.Box(work,0,0,360,172);
            var bg=new ImageBrush(night);
            bg.Stretch=Stretch.Fill;
            UI.Panel(timerPage,0,0,360,130,20,bg);
            timerMode=UI.Button(timerPage,12,12,76,29,"Таймер","Обратный отсчёт",delegate{watch=false;TimeMode();});
            watchMode=UI.Button(timerPage,91,12,104,29,"Секундомер","Секундомер",delegate{watch=true;TimeMode();});
            readout=UI.Text(timerPage,"",16,42,249,50,UI.White,true);
            readout.FontFamily=new FontFamily("Segoe UI");
            start=UI.Symbol(timerPage,282,48,57,"play","Запустить",ToggleTime,UI.Dark,Accent,25);
            UI.Panel(timerPage,20,115,319,2,1,Artwork.Ink("#49F2FAFF"));
            timeProgress=UI.Panel(timerPage,20,115,319,2,1,Accent);
            adjust=UI.Box(timerPage,0,139,360,32);
            UI.Symbol(adjust,0,0,32,"minus","Убавить минуту",delegate{SetMinutes(prefs.Minutes-1,false);},UI.White,UI.Well,16);
            for (int i=0;i<4;i++) {
                int m=Presets[i];
                presets[i]=UI.Button(adjust,38+i*62,0,56,32,m.ToString(),m+" мин",delegate {SetMinutes(m,true);},UI.Well);
            }
            UI.Symbol(adjust,286,0,32,"plus","Добавить минуту",delegate{SetMinutes(prefs.Minutes+1,false);},UI.White,UI.Well,16);
            lapRow=UI.Box(timerPage,0,139,312,32);
            lapText=UI.Text(lapRow,lapResult,5,6,181,14,UI.Grey,true);
            lapButton=UI.Button(lapRow,192,0,125,32,"Круг","Отметить круг",RecordLap,UI.Well);
            UI.Symbol(timerPage,328,139,32,"reset","Сбросить",ResetTime,UI.Grey,UI.Well,17);
            TimeMode();
        }
        Button lapButton;
        string lapResult="Первый круг";
        Border timeProgress;
        void RecordLap() {
            double elapsedNow=stopwatch.Read(Now);
            if (!stopwatch.Running) return;
            lapResult="Круг "+(++laps)+"    "+WatchText(elapsedNow-lastLap);
            lapText.Text=lapResult;
            lastLap=elapsedNow;
        }
        void TimeMode() {
            UI.Show(adjust,!watch);UI.Show(lapRow,watch);
            UI.Show(timeProgress,!watch);
            timerMode.Background=watch?UI.Clear:Artwork.Ink("#32D8E9FC");
            watchMode.Background=watch?Artwork.Ink("#32D8E9FC"):UI.Clear;
            var pale=Artwork.Ink("#C8D6EA");
            timerMode.Foreground=watch?pale:UI.White;
            watchMode.Foreground=watch?UI.White:pale;
            for (int i=0;i<4;i++) {
                bool chosen=prefs.Minutes==Presets[i];
                presets[i].Foreground=chosen?Accent:UI.Grey;
                presets[i].Background=chosen?UI.Soft:UI.Well;
            }
            previousStart=-1;
            RefreshTime();
        }
        Counter Current {get{return watch?stopwatch:countdown;}}
        void ToggleTime() {
            bool starting=!watch && !countdown.Running && (!countdown.Active || countdown.Finished);
            Current.Toggle(Now);
            if (!watch) ClearAlarm();
            RefreshTime();
            if(starting && countdown.Running) Learn("timer:"+prefs.Minutes);
        }
        void ResetTime() {
            if (watch) {
                stopwatch.Reset(0); laps=0; lastLap=0; lapResult=lapText.Text="Первый круг";
            } else {
                countdown.Reset(prefs.Minutes*60);ClearAlarm();
            }
            RefreshTime();
        }
        void SetMinutes(int minutes,bool preset) {
            minutes=Math.Max(1,Math.Min(180,minutes));
            if (preset) countdown.Reset(minutes*60);
            else countdown.Adjust((minutes-prefs.Minutes)*60);
            prefs.Minutes=minutes; Save(); ClearAlarm();TimeMode();
        }
        static string WatchText(double value) {
            return Counter.Format(value,false)+","+((int)(value*100)%100).ToString("00");
        }
        void RefreshTime() {
            var current=Current;
            double n=current.Read(Now);
            string value=watch?WatchText(n):Counter.Format(n,true);
            if (readout.Text!=value) {
                readout.Text=value;
                readout.FontSize=value.Length>9?34:value.Length>5?43:51;
                Canvas.SetTop(readout,value.Length>5?51:41);
            }
            if (!watch) timeProgress.Width=319*n/countdown.Length;
            lapButton.IsEnabled=stopwatch.Running;
            int state=current.Running?1:0;
            if (previousStart!=state) {
                previousStart=state;
                start.Content=UI.Icon(state==1?"pause":"play",25,UI.Dark);
                UI.Name(start,state==1?"Пауза":"Запустить");
            }
        }
        void MakeMusic() {
            musicPage=UI.Box(work,0,0,360,172);
            album=UI.Picture(musicPage,logo,3,0,66,14);
            track=UI.Text(musicPage,"",84,7,231,18,UI.White,true);
            artist=UI.Text(musicPage,"",84,34,233,14,UI.Grey);
            UI.Symbol(musicPage,319,-2,38,"gear","Музыка в свёрнутом островке",delegate {OpenCenter(Section.Player);},UI.Grey,null,17);
            playerMeter=UI.Put(musicPage,new Meter(Accent),326,36);
            timeline=UI.Put(musicPage,new Level(273,UI.White,"Перемотка",delegate(double fraction,bool final) {
                elapsed.Text=Counter.Format(fraction*media.Duration,false);
                if (final) media.Seek(fraction*media.Duration);
            }),43,68);
            elapsed=UI.Text(musicPage,"",3,72,43,12,UI.Grey);
            remaining=UI.Text(musicPage,"",315,72,42,12,UI.Grey,false,TextAlignment.Right);
            UI.Symbol(musicPage,81,109,48,"prev","Предыдущий трек",media.Previous,UI.White,null,24);
            play=UI.Symbol(musicPage,151,104,58,"play","Воспроизвести",media.Toggle,UI.Dark,Accent,26);
            UI.Symbol(musicPage,231,109,48,"next","Следующий трек",media.Next,UI.White,null,24);
        }
        void RefreshMusic() {
            album.Source=media.Cover??logo;
            track.Text=media.Title.Length>0?media.Title:media.Available?"Медиаплеер":"Сейчас тихо";
            artist.Text=!media.Available?"Включи музыку или видео":media.Artist.Length>0?media.Artist:media.SourceName;
            timeline.IsEnabled=media.CanSeek;
            timeline.Opacity=media.Duration>0?1:.5;
            remaining.Text=media.Duration>0?Counter.Format(media.Duration,false):"–:––";
            int state=media.Playing?1:0;
            if (previousPlay!=state) {
                play.Content=UI.Icon(state==1?"pause":"play",26,UI.Dark);
                UI.Name(play,state==1?"Пауза":"Воспроизвести");
                previousPlay=state;
            }
            UpdateSeek();
        }
        void UpdateSeek() {
            if (timeline.Scrubbing) return;
            var position=media.Position;
            timeline.Value=media.Duration>0?position/media.Duration:0;
            string time=media.Duration>0?Counter.Format(position,false):"–:––";
            if (elapsed.Text!=time) elapsed.Text=time;
        }
        void RefreshDevice() {
            int state=devices.Muted?1:0;
            if (state!=previousMute) {
                mute.Content=UI.Icon(state==1?"mute":"volume",20,state==1?Accent:UI.White);
                UI.Name(mute,state==1?"Включить звук":"Выключить звук");
                previousMute=state;
            }
            volume.IsEnabled=mute.IsEnabled=devices.HasAudio;
            if (!volume.Scrubbing) volume.Value=devices.Volume/100.0;
            volume.Opacity=devices.HasAudio&&!devices.Muted?1:.4;
            volume.ToolTip=devices.HasAudio?devices.OutputName:"Нет аудиоустройства";
            volumeNumber.Text=devices.HasAudio?devices.Volume+"%":"—";
            power.Text=devices.HasBattery?(devices.OnAC?"⚡ ":"")+devices.Battery+"%":"";
        }
        void RefreshClock() {
            var stamp=DateTime.Now;
            var label=stamp.ToString("HH:mm");
            if (label!=previousDate) {
                clock.Text=label;
                if(InSettings) center.UpdateClock(label);
                date.Text=stamp.ToString("ddd, d MMM",Russian).TrimEnd('.');
                previousDate=label;
            }
            CompactClock(label);
        }
    }
}
