using System;
using System.Windows;
using System.Windows.Controls;

namespace Orbit {
    sealed class SleepMusic {
        internal readonly object Player;
        internal readonly double Ends;
        internal int BaseLevel=-1,Expected=-1;
        internal string Output;
        internal bool Released,Pausing;
        internal SleepMusic(object identity,double now,int minutes) {
            if(identity==null || minutes<1 || minutes>180) throw new ArgumentOutOfRangeException();
            Player=identity;Ends=now+60*minutes;
        }
        internal bool KeepVolume(int volume,string output,bool muted) {
            return Expected>=0 && !muted && volume==Expected && Output==output && !Released;
        }
        // Only touch the original endpoint during the last minute. A manual
        // volume change, mute or device switch permanently releases the fade.
        internal int Fade(double now,int volume,string output,bool muted) {
            if(Released || Ends-now>60 || now>=Ends) return -1;
            if(Expected<0) {
                if(muted || volume<=0 || String.IsNullOrEmpty(output)) {Released=true;return -1;}
                Expected=BaseLevel=volume;Output=output;
            }
            if(!KeepVolume(volume,output,muted)) {Released=true;return -1;}
            double f=Math.Max(0,Math.Min(1,(Ends-now)/60));
            int level=Math.Max(1,(int)Math.Round(BaseLevel*f*f));
            if(level>=Expected) return -1;
            Expected=level;return level;
        }
    }
    partial class Island {
        SleepMusic sleepMusic;
        string sleepResult;
        double nextSleepStep;
        void EndSleep(string result,bool restore) {
            var timer=sleepMusic;sleepMusic=null;sleepResult=result;
            if(timer!=null && restore && !checking && timer.KeepVolume(devices.Volume,devices.EndpointId,devices.Muted) &&
                timer.BaseLevel>devices.Volume) devices.SetVolume(timer.BaseLevel);
            if(center!=null) center.SleepChanged();
        }
        async void TickSleep(double now) {
            var timer=sleepMusic;
            if(timer==null || checking || now<nextSleepStep || timer.Pausing) return;
            nextSleepStep=now+.55;
            if(media.PlayerIdentity!=timer.Player) {EndSleep("Плеер сменился. Таймер остановлен.",true);return;}
            if(now>=timer.Ends) {
                timer.Pausing=true;
                bool paused=await media.PauseMatching(timer.Player);
                if(timer!=sleepMusic) return;
                EndSleep(paused?"Музыка на паузе.":"Плеер не подтвердил паузу. Проверь громкость.",paused);
                return;
            }
            int level=timer.Fade(now,devices.Volume,devices.EndpointId,!devices.HasAudio || devices.Muted);
            if(level>0) devices.SetVolume(level);
            if(center!=null) center.ShowSleepTime(now);
        }
        sealed partial class Center {
            TextBlock fadeTime;
            int sleepChoice=1;
            static readonly int[] Durations={15,30,45,60};
            internal void SleepChanged() {if(!gone && active==Section.Sleep) Page(active,false);}
            internal void ShowSleepTime(double now) {
                if(active!=Section.Sleep || fadeTime==null || host.sleepMusic==null) return;
                fadeTime.Text=Counter.Format(Math.Max(0,host.sleepMusic.Ends-now),true);
            }
            void SleepPage() {
                Heading("Таймер сна",null);
                var timer=host.sleepMusic;
                UI.Panel(body,0,3,360,188,21,UI.Tone("#1B1C39","#E6E7FF"));
                UI.Put(body,UI.Icon("moon",37,violet),161,24);
                fadeTime=UI.Text(body,"",3,67,354,42,UI.White,true,TextAlignment.Center);
                UI.Text(body,timer==null?"До паузы":timer.Pausing?"Ставлю на паузу":"До выключения музыки",0,137,360,15,violet,true,TextAlignment.Center);
                if(timer==null) {
                    fadeTime.Text=Durations[sleepChoice]+":00";
                    Chips(213,"Минуты",new[]{"15 мин","30 мин","45 мин","60 мин"},sleepChoice,delegate(int i){
                        sleepChoice=i;host.sleepResult=null;Page(active,false);
                    });
                } else {
                    ShowSleepTime(Now);
                    UI.Text(body,timer.Released?"Громкость под твоим управлением":"Таймер активен",2,223,356,16,cyan,true,TextAlignment.Center);
                }
                Paragraph(body,6,282,347,112,"В последнюю минуту плавно убавлю общий звук. Поставлю текущий плеер на паузу и верну громкость. Изменишь её сам — оставлю твой уровень. ПК продолжит работать.",14.5);
                Btn(body,0,399,360,timer==null?"Запустить":"Отменить таймер сна",delegate {
                    if(timer!=null) {host.EndSleep("Таймер остановлен.",true);return;}
                    if(host.checking || host.media.PlayerIdentity==null || !host.media.Playing) host.sleepResult="Включи музыку в системном плеере и повтори.";
                    else {host.sleepMusic=new SleepMusic(host.media.PlayerIdentity,Now,Durations[sleepChoice]);host.sleepResult=null;}
                    Page(active,false);
                },timer==null,null,45).IsEnabled=timer==null || !timer.Pausing;
                if(host.sleepResult!=null) Paragraph(body,5,460,350,52,host.sleepResult,14,amber);
            }
        }
    }
}
