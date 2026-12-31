using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Threading;
using System.Threading.Tasks;

namespace Orbit {
    partial class Island {
        Section? bannerLink;
        void ChangeMute(bool muted) {
            if(devices.Muted!=muted) devices.ToggleMute();
        }
        void VolumeTo(int target) {
            if(!devices.HasAudio) throw new InvalidOperationException();
            devices.SetVolume(target);
        }
        void StartMinutes(int minutes) {
            watch=false;SetMinutes(minutes,true);TimeMode();ToggleTime();Switch(Page.Time);
        }
        void PrepareIsland(string intent) {
            description=Skill.Label(intent);
            if (intent.StartsWith("timer:")) {
                int duration=Int32.Parse(intent.Substring(6));
                if(countdown.Active) description+=". Текущий таймер сбросится.";
                localAction=delegate{StartMinutes(duration);};return;
            }
            if(intent.StartsWith("volume:")) {
                int level=Int32.Parse(intent.Substring(7));
                localAction=delegate{VolumeTo(level);};return;
            }
            switch(intent) {
                case "timer_page":description="Показать таймер";localAction=delegate{watch=false;TimeMode();Switch(Page.Time);};break;
                case "timer_pause":description="Приостановить таймер";localAction=delegate{watch=false;if(countdown.Running) ToggleTime();TimeMode();Switch(Page.Time);};break;
                case "timer_resume":description="Продолжить отсчёт";localAction=delegate{watch=false;if(!countdown.Running) ToggleTime();TimeMode();Switch(Page.Time);};break;
                case "timer_reset":description="Сбросить таймер";localAction=delegate{watch=false;ResetTime();TimeMode();Switch(Page.Time);};break;
                case "watch":description="Показать секундомер";localAction=delegate{watch=true;TimeMode();Switch(Page.Time);};break;
                case "player":description="Открыть плеер";localAction=delegate{Switch(Page.Music);};break;
                case "stats":description="Показать загрузку процессора и памяти";localAction=delegate{Switch(Page.Stats);};break;
                case "shelf":description="Показать полку файлов";localAction=delegate{Switch(Page.Files);};break;
                case "options":description="Настройки островка";localAction=delegate{Switch(Page.Options);};break;
                case "quieter":case "louder":
                    int diff=intent=="quieter"?-5:5;
                    description=diff<0?"Уменьшить громкость на 5%":"Увеличить громкость на 5%";
                    localAction=delegate{if(!devices.HasAudio) throw new InvalidOperationException();devices.SetVolume(devices.Volume+diff);};break;
                case "mute":case "unmute":localAction=delegate{if(!devices.HasAudio) throw new InvalidOperationException();ChangeMute(intent=="mute");};break;
                case "next":description="Следующий трек";localAction=media.Next;break;
                case "previous":description="Предыдущий трек";localAction=media.Previous;break;
                case "pause":case "play":
                    description=(intent=="play"?"Продолжить":"Приостановить")+" воспроизведение"+
                        (String.IsNullOrEmpty(media.SourceName)?"":" · "+media.SourceName);
                    localAction=media.RequestPlayback(intent=="play",text=>Balloon("Плеер",text));break;
                case "time":description=DateTime.Now.ToString("HH:mm  ·  d MMMM, dddd",Russian);localAction=delegate{};break;
                case "models":description="Выбрать локальную модель";localAction=delegate{OpenCenter(Section.Models);};break;
                case "updates":description="Открыть обновления Atleyra";localAction=delegate{OpenCenter(Section.Updates);};break;
            }
        }
    }
}
