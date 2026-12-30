using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Orbit {
    partial class Island {
        void MusicGuide(string input) {
            if(Regex.IsMatch(input,"винил|пластинк|внутри круж|внутри круг|вид круга|вместо обложк|дизайн круг|стиль круг")) {DiscChoice();return;}
            if(Regex.IsMatch(input,"после пауз|при пауз|на паузе|паузе остав|остав.+пауз")) {PauseChoice();return;}
            bool onHover=Regex.IsMatch(input,"удерж|задерж|навед|разворач");
            if(Regex.IsMatch(input,"кнопк|управлен|стрелк")) {
                Tweak("Управление при наведении","Покажу стрелки и паузу в узкой панели. Плеер по клику на обложку.",
                    prefs.QuickMusic,v=>prefs.QuickMusic=v,input);return;
            }
            if(onHover && Regex.IsMatch(input,"назван|исполнител|заголов")) {
                if(!prefs.QuickMusic) {Say("Сначала включи управление при наведении.",NextChoice("Быстрые кнопки",delegate{MusicGuide("кнопки");}));return;}
                if(prefs.MusicLook==2) {Say("В режиме «Строка» название видно постоянно. Сначала выбери другой вид.",NextChoice("Выбрать вид",MusicStyles));return;}
                Tweak("Название при наведении","На месте подсказки появятся трек и исполнитель.",prefs.HoverTitle,v=>prefs.HoverTitle=v,input);return;
            }
            if(onHover || Regex.IsMatch(input,"по клику|по щелчку")) {MusicDelay();return;}
            if(Regex.IsMatch(input,"коротк|круж|круг|начал")) {ShortMusic();return;}
            if(Regex.IsMatch(input,"вид|волна|строка|обычн|стиль|дизайн")) {MusicStyles();return;}
            Say("Как показывать музыку? В круге останется обложка с ходом трека. В волне добавлю индикатор громкости. Строка всегда показывает название.",
                NextChoice("Короткий режим",ShortMusic),
                NextChoice("Выбрать вид",MusicStyles),
                NextChoice("Вид круга и поведение на паузе",DiscMenu),
                NextChoice("Кнопки и удержание",MusicButtons),
                SectionButton("Сравнить варианты",Section.Player));
        }
        void MusicButtons() {
            Say("Что поменять в компактном плеере?",
                NextChoice("Стрелки и пауза",delegate{MusicGuide("кнопки");}),
                NextChoice("Время удержания",MusicDelay),
                NextChoice("Название при наведении",delegate{MusicGuide("название при наведении");}),
                Menu("Название в начале трека","tracks"),
                SectionButton("Все настройки музыки",Section.Player));
        }
        void DiscMenu() {
            Say("Что показывать в круге и после паузы?",
                NextChoice("Вид круга",DiscChoice),NextChoice("Поведение на паузе",PauseChoice),
                SectionButton("Все настройки музыки",Section.Player));
        }
        void DiscChoice() {
            Say("Что оставить в круге во время музыки? Снаружи останется кольцо прогресса.",
                CoverNames.Select((label,i)=>ChangeButton(label,delegate{prefs.MusicLook=0;prefs.CoverStyle=i;},
                    "Поставил «"+label+"». Выбор можно поменять в разделе «Музыка».",true)).ToArray());
        }
        void PauseChoice() {
            Say("Что оставить на экране, когда ты ставишь музыку на паузу?",
                ChangeButton("Вернуть обычный вид",delegate{prefs.KeepPaused=false;},
                    "После паузы верну обычный вид островка.",true),
                ChangeButton("Оставить мини-плеер",delegate{
                    if(prefs.MusicLook==3) prefs.MusicLook=0;prefs.KeepPaused=true;
                },"Оставлю музыкальный вид на время паузы. Когда плеер закроется, верну обычный вид.",true));
        }
        void ShortMusic() {
            Say("Покажу название в начале трека и свернусь до круга. При наведении сразу появятся кнопки. Как долго оставлять название?",
                IntroChoice(0),IntroChoice(1),IntroChoice(2),IntroChoice(-1));
        }
        Choice IntroChoice(int id) {
            return ChangeButton(id<0?"Не показывать":IntroSeconds[id]+" с",delegate{
                prefs.MusicLook=0;prefs.HoverTitle=false;prefs.QuickMusic=true;
                prefs.ShowTrack=id>=0;if(id>=0) prefs.TrackIntro=id;
                if(trackBanner) ClearBanner();
            },"Включил короткий режим. При наведении появятся кнопки. Нажми на обложку, чтобы открыть плеер.",true);
        }
        void MusicStyles() {
            Say("Выбери один из четырёх вариантов. Поведение на паузе можно выбрать отдельно.",
                MusicLooks.Select((label,i)=>ChangeButton(label,delegate {prefs.MusicLook=i;},"Выбрано «"+label+"».",true)).ToArray());
        }
        void MusicDelay() {
            Say("Кнопки «Назад», «Пауза» и «Дальше» появляются сразу. Полный плеер можно открыть, задержав мышь над обложкой. Через сколько его раскрывать?",
                DwellNames.Select((label,i)=>ChangeButton(label,delegate{prefs.QuickMusic=true;prefs.PlayerDwell=i;},
                    i==3?"Плеер откроется по клику на обложку.":"Буду открывать плеер через "+label+" над обложкой.",true)).ToArray());
        }

        sealed partial class Center {
            void MusicSetting(Action edit) {
                edit();
                if(host.trackBanner) host.ClearBanner();
                host.Rebuild();
                Page(Section.Player,false);
            }
            void MusicChoice(double y,string label,string[] labels,int at,Action<int> change,bool enabled=true) {
                UI.Text(body,label,6,y+9,128,14,enabled?UI.White:UI.Grey,true);
                Segment(body,132,y,228,label,labels,at,delegate(int n) {MusicSetting(delegate{change(n);});},enabled);
            }
            void MusicSample() {
                PreviewBackground();
                var p=host.prefs;
                if(p.MusicLook==3) {CompactSample();return;}
                if(p.MusicLook==0) {
                    var circle=UI.Panel(body,151,12,58,58,29,UI.Dark);
                    circle.BorderBrush=cyan;circle.BorderThickness=new Thickness(1.7);
                    if(p.CoverStyle==2) PlaceAvatar(body,153,18);
                    else MusicFace(UI.Box(body,158,19,44,44),p.CoverStyle,host.CoverDemo,cyan,false);
                    return;
                }
                bool lineStyle=p.MusicLook==2;
                double w=lineStyle?276:148;
                var strip=UI.Box(body,(360-w)*.5,15,w,52);
                UI.Panel(strip,0,0,w,52,26,UI.Dark);
                UI.Picture(strip,host.CoverDemo,6,6,40,16);
                if(lineStyle) {
                    UI.Text(strip,"Полюс",57,4,125,15,UI.White,true);
                    UI.Text(strip,"Пример трека",57,25,125,13,UI.Grey);
                }
                UI.Put(strip,new Meter(cyan),w-92,15);
                PlaceAvatar(strip,w-61,3);
            }
            void PlayerPage() {
                var p=host.prefs;
                Heading("Музыка",null);
                MusicSample();
                Segment(body,0,94,360,"Во время воспроизведения",new[]{"Круг","Волна","Строка","Обычный"},p.MusicLook,
                    delegate(int v){MusicSetting(delegate {p.MusicLook=v;});},true,true);
                MusicChoice(153,"Внутри круга",CoverNames,p.CoverStyle,v=>p.CoverStyle=v,p.MusicLook==0);
                MusicChoice(205,"Новый трек",new[]{"2 с","4 с","6 с","Выкл."},p.ShowTrack?p.TrackIntro:3,
                    delegate(int v){p.ShowTrack=v!=3;if(p.ShowTrack) p.TrackIntro=v;},p.MusicLook!=2);
                MusicChoice(257,"На паузе",new[]{"Обычный вид","Плеер"},p.KeepPaused?1:0,v=>p.KeepPaused=v==1,p.MusicLook!=3);
                UI.Text(body,"При наведении",6,318,348,13,UI.Grey,true);
                MusicChoice(350,"Кнопки плеера",new[]{"Показывать","Скрыть"},p.QuickMusic?0:1,v=>p.QuickMusic=v==0);
                MusicChoice(402,"Название",new[]{"Показывать","Скрыть"},p.MusicLook==2 || p.HoverTitle?0:1,
                    v=>p.HoverTitle=v==0,p.QuickMusic && p.MusicLook!=2);
                MusicChoice(454,"Открыть плеер",DwellNames,p.PlayerDwell,v=>p.PlayerDwell=v,p.QuickMusic);
            }
        }
    }
}
