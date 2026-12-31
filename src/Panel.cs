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
        const double Wide=394, Tall=302;
        static readonly CultureInfo Russian=CultureInfo.GetCultureInfo("ru-RU");
        static readonly string[] TabNames={"Плеер","Время","Файлы","Система"};
        static readonly string[] TabIcons={"music","timer","folder","pulse"};
        static readonly int[] Presets={5,15,25,45};
        readonly BitmapSource logo=Artwork.Logo(96,false);
        BitmapSource night;
        Brush Accent {get {return IslandLook.TextInk(IslandLook.ColorIndex(prefs),UI.Day);}}
        Brush Finish {get {return IslandLook.ButtonFill(IslandLook.ColorIndex(prefs),UI.Day);}}
        Page page=Page.Music, lastPage=Page.Music;
        Canvas panelHead,dashboard, work, options, timerPage, musicPage, filePage;
        IslandLayout placement=IslandLayout.Load(null);
        Canvas navBar,soundStrip;
        Button soundButton;
        bool soundOpen;
        Button[] playerControls;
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
            placement=IslandLayout.Load(prefs.Controls);
            outline.BorderBrush=UI.Day?Artwork.Ink("#B4C5DD"):IslandLook.Trim(IslandLook.ColorIndex(prefs));
            var order=placement.Visible(IslandLayout.Dock);
            if(Array.IndexOf(order,(int)lastPage)<0) lastPage=(Page)order[0];
            if(page!=Page.Options && page!=Page.Agent && Array.IndexOf(order,(int)page)<0) page=lastPage;
            dashboard=UI.Box(surface,0,0,Wide,AssistantTall);
            var head=panelHead=UI.Box(dashboard,16,11,362,36);
            head.Background=UI.Clear;
            DragHandle(head, false);
            panelFold=UI.Symbol(head,-3,1,34,prefs.Bottom?"down":"up","Свернуть  ·  Esc",ClosePanel,UI.Grey);
            clock=UI.Text(head,"",34,6,44,17,UI.White,true);
            date=UI.Text(head,"",80,10,64,12,UI.Grey);
            power=UI.Text(head,"",146,10,52,12.2,Accent,true,TextAlignment.Right);
            pin=UI.Symbol(head,200,1,34,"pin","Закрепить панель",delegate {pinned=!pinned;UpdatePin();});
            MakeSoundStrip(head);
            ArrangeHeader();
            UI.Symbol(head,272,1,34,"gear","Настройки",delegate{Switch(page==Page.Options?lastPage:Page.Options);},UI.Grey);
            var shortcut=UI.Box(head,312,-2,52,40);shortcut.Background=UI.Clear;
            panelPlanet=UI.Put(shortcut,new Orbi(true),-1,1);
            panelPlanet.RenderTransform=new ScaleTransform(.88,.88);
            panelPlanet.Set(Model.Neural(BrainKey),Orbi.Mood.Ready,false);
            PlanetHandle(shortcut,"Открыть чат с Айлби");
            UpdatePin();

            work=UI.Box(dashboard,17,placement.AtTop?112:60,360,172);
            MakeTime();
            MakeMusic();
            MakeStats();
            filePage=UI.Box(work,0,0,360,172);
            RefreshFiles();

            navBar=UI.Box(dashboard,17,placement.AtTop?56:244,360,43);
            NavigationBase(navBar,placement);
            double cell=352.0/order.Length;
            for (int i=0;i<tabs.Length;i++) {
                Page dest=(Page)i;
                int slot=Array.IndexOf(order,i);
                tabs[i]=UI.Button(navBar,4+Math.Max(0,slot)*cell,4,cell,35,null,TabNames[i],delegate{Switch(dest);},UI.Clear,placement.Surface==1?9:18);
                UI.Show(tabs[i],slot>=0);
                if(slot>=0) System.Windows.Input.KeyboardNavigation.SetTabIndex(tabs[i],slot);
                if(placement.Labels==1) tabs[i].ToolTip=TabNames[i];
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
        void MakeSoundStrip(Canvas head) {
            soundOpen=false;
            soundStrip=UI.Box(head,34,0,201,36);
            UI.Panel(soundStrip,0,0,201,36,18,UI.Surface(UI.Day));
            mute=UI.Symbol(soundStrip,1,1,34,"volume","Выключить звук",delegate {ChangeMute(!devices.Muted);});
            volume=UI.Put(soundStrip,new Level(117,Accent,"Громкость",delegate(double val,bool final) {
                if(!devices.HasAudio) return;
                int percent=(int)Math.Round(val*100);
                if(final) VolumeTo(percent);else devices.SetVolume(percent);
            }),35,5);
            volumeNumber=UI.Text(soundStrip,"",152,9,40,13,UI.White,true,TextAlignment.Right);
            soundButton=UI.Symbol(head,236,1,34,"volume","Громкость",delegate{ShowSound(!soundOpen,true);},UI.Grey);
            UI.Show(soundStrip,false);
        }
        void SoundIcon(bool redraw=true) {
            string label=soundOpen?"Скрыть громкость":devices.HasAudio?"Громкость · "+devices.Volume+"%":"Громкость · Нет аудиоустройства";
            string glyph=soundOpen?"close":devices.Muted?"mute":"volume";
            if(redraw) {
                soundButton.Content=UI.Icon(glyph,19,soundOpen || devices.Muted?Accent:UI.Grey);
                soundButton.Background=soundOpen?UI.Soft:UI.Clear;
            }
            if((soundButton.ToolTip as string)!=label) UI.Name(soundButton,label);
        }
        void ShowSound(bool show,bool focus=false) {
            if(soundOpen==show) return;
            soundOpen=show;
            if(!show && volume.Scrubbing) volume.ReleaseMouseCapture();
            UI.Show(soundStrip,show);ArrangeHeader();SoundIcon();
            if(!focus) return;
            if(show && volume.IsEnabled) volume.Focus();
            else soundButton.Focus();
        }
        void ArrangeHeader() {
            FrameworkElement[] fields={clock,date,power,pin};
            var order=placement.Visible(IslandLayout.Header);
            double x=34;
            foreach(var field in fields) UI.Show(field,false);
            if(soundOpen) return;
            foreach(int index in order) {
                if(index==2 && String.IsNullOrEmpty(power.Text)) continue;
                var field=fields[index];
                if(index==3 && order[order.Length-1]==3) x=200;
                Canvas.SetLeft(field,x);
                UI.Show(field,true);x+=field.Width+2;
            }
        }
        static void NavigationBase(Canvas bar,IslandLayout style,bool? light=null) {
            if(style.Surface==2) return;
            UI.Panel(bar,0,0,360,43,style.Surface==1?12:21.5,UI.Surface(light??UI.Day));
        }
        static StackPanel TabFace(int i,bool selected,IslandLayout style,Brush accent,out Brush fill,bool? light=null) {
            bool day=light??UI.Day;
            bool solid=style.Surface==1 && selected;
            Brush ink=solid?(day?Brushes.White:UI.Carbon):selected?accent:UI.Secondary(day);
            fill=solid?IslandLook.Fill(accent):selected?UI.Key(day):UI.Clear;
            var group=new StackPanel {Orientation=Orientation.Horizontal,IsHitTestVisible=false};
            if(style.Labels!=2) group.Children.Add(UI.Icon(TabIcons[i],style.Labels==1?20:17,ink));
            if(style.Labels!=1) group.Children.Add(new TextBlock {Text=TabNames[i],
                Margin=new Thickness(style.Labels==2?0:5,-1,0,0),Foreground=ink});
            return group;
        }
        void UpdatePin() {
            pin.Content=UI.Icon("pin",18,pinned?Accent:UI.Grey);
            pin.Background=pinned?UI.Soft:UI.Clear;
            UI.Name(pin,pinned?"Открепить панель":"Закрепить панель");
        }
        void Switch(Page destination) {
            ShowSound(false);
            if(destination==Page.Options && center==null) {OpenCenter(Section.Home);return;}
            bool entering=destination==Page.Agent && page!=Page.Agent && page!=Page.Options;
            if(page==Page.Agent && page!=destination) HoldHints();
            if(page==Page.Options && destination!=page) LeaveSettings();
            if (page==Page.Agent && destination!=page) CancelAssistant();
            page=destination;
            if(destination==Page.Agent) {checkedBrain=null;CheckSavedOllama();}
            if(entering && phraseBox!=null && phraseBox.Text.Length==0) RefreshHints();
            else if(destination==Page.Agent) HoldHints();
            if (page!=Page.Options && page!=Page.Agent && Array.IndexOf(placement.Visible(IslandLayout.Dock),(int)page)>=0) lastPage=page;
            SelectPage();
            if (expanded) Retarget();
        }
        void SelectPage() {
            UI.Show(panelHead,page!=Page.Agent && page!=Page.Options);
            UI.Show(work,page!=Page.Options && page!=Page.Agent);
            UI.Show(navBar,page!=Page.Options && page!=Page.Agent);
            UI.Show(assistant,page==Page.Agent && !Observing);
            UI.Show(working,Observing);
            AnimateAgent();
            UI.Show(timerPage,page==Page.Time);
            UI.Show(musicPage,page==Page.Music);
            UI.Show(filePage,page==Page.Files);
            UI.Show(statsPage,page==Page.Stats);
            if (page==Page.Stats) RefreshStats();
            for (int i=0;i<tabs.Length;i++) {
                Brush fill;
                tabs[i].Content=TabFace(i,(int)page==i,placement,Accent,out fill);
                tabs[i].Background=fill;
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
            UI.Panel(timerPage,20,115,319,2,1,UI.Tone("#49F2FAFF","#536A749B"));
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
            timerMode.Background=watch?UI.Clear:UI.Tone("#32D8E9FC","#385377BA");
            watchMode.Background=watch?UI.Tone("#32D8E9FC","#385377BA"):UI.Clear;
            var pale=UI.Tone("#C8D6EA","#364961");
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
            Current.Toggle(Now);
            if (!watch) ClearAlarm();
            RefreshTime();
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
            playerMeter=UI.Put(musicPage,new Meter(Accent),328,21);
            timeline=UI.Put(musicPage,new Level(273,UI.White,"Перемотка",delegate(double fraction,bool final) {
                elapsed.Text=Counter.Format(fraction*media.Duration,false);
                if (final) media.Seek(fraction*media.Duration);
            }),43,68);
            elapsed=UI.Text(musicPage,"",3,72,43,12,UI.Grey);
            remaining=UI.Text(musicPage,"",315,72,42,12,UI.Grey,false,TextAlignment.Right);
            var prev=UI.Symbol(musicPage,81,109,48,"prev","Предыдущий трек",media.Previous,UI.White,null,24);
            play=UI.Symbol(musicPage,151,104,58,"play","Воспроизвести",media.Toggle,UI.Dark,Finish,26);
            if(IslandLook.ColorIndex(prefs)==8) play.Tag=new CornerRadius(16);
            var next=UI.Symbol(musicPage,231,109,48,"next","Следующий трек",media.Next,UI.White,null,24);
            playerControls=new[]{prev,play,next};
            PlaceTransport(playerControls,false);
        }
        void PlaceTransport(Button[] controls,bool small) {
            int[] order=placement.Visible(IslandLayout.Player);
            double x=small?24:placement.MusicX(order.Length)+29;
            foreach(var key in controls) UI.Show(key,false);
            foreach(int index in order) {
                Button key=controls[index];
                Canvas.SetLeft(key,x-key.Width*.5);
                UI.Show(key,true);
                x+=small?46:75;
            }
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
            SoundIcon(state!=previousMute);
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
            bool hadBattery=!String.IsNullOrEmpty(power.Text);
            power.Text=devices.HasBattery?PowerText(devices.OnAC,devices.Battery):"";
            if(hadBattery!=devices.HasBattery) ArrangeHeader();
        }
        static string PowerText(bool plugged,int percent) {
            return (plugged?"⚡\u2009":"")+percent+"%";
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
