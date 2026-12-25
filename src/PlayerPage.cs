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
            void MusicStyle(int id) {
                bool on=host.prefs.MusicLook==id;
                var c=UI.Box(null,0,0,154,124);
                c.IsHitTestVisible=false;
                var backdrop=UI.Panel(c,0,0,154,124,17,on?Artwork.Ink("#153039"):card);
                backdrop.BorderBrush=on?cyan:line;backdrop.BorderThickness=new Thickness(on?1.5:1);
                var art=host.CoverDemo;
                if(id==0) {
                    var circle=UI.Panel(c,50,24,54,54,27,UI.Dark);
                    circle.BorderBrush=cyan;circle.BorderThickness=new Thickness(1.7);
                    MusicFace(UI.Box(c,55,29,44,44),host.prefs.CoverStyle,art,cyan,Model.Neural(host.BrainKey));
                } else if(id==1) {
                    UI.Panel(c,9,26,136,48,24,UI.Dark);
                    UI.Picture(c,art,14,32,36,14);
                    UI.Put(c,new Meter(cyan),57,39);
                } else if(id==2) {
                    UI.Panel(c,9,29,136,42,21,UI.Dark);
                    UI.Picture(c,art,14,34,32,12);
                    UI.Text(c,"Полюс",50,33,54,13.4,UI.White,true);
                    UI.Text(c,"Пример",50,50,54,11.8,UI.Grey);
                } else {
                    var mini=UI.Put(c,new Orbi(true),47,27);
                    mini.Set(false,Orbi.Mood.Ready,false);
                }
                if(id==1 || id==2) {
                    var mini=UI.Put(c,new Orbi(true),id==1?89:101,id==1?31:35);
                    double scale=id==1?.86:.67;
                    mini.RenderTransform=new ScaleTransform(scale,scale);
                    mini.Set(Model.Neural(host.BrainKey),Orbi.Mood.Ready,false);
                }
                if(on) UI.Put(c,UI.Icon("check",16,cyan),128,8);
                UI.Text(c,MusicLooks[id],2,88,150,15.2,on?cyan:UI.White,true,TextAlignment.Center);
                UI.Button(body,id*162,35,154,124,c,MusicLooks[id]+(on?" · выбран":""),delegate {MusicSetting(delegate{host.prefs.MusicLook=id;});},UI.Clear,17);
            }
            void MusicOption(Canvas c,double y,string label,string[] values,int chosen,Action<int> change,bool enabled=true) {
                UI.Text(c,label,16,y+7,213,14.4,enabled?UI.White:UI.Grey,true);
                for(int i=0;i<values.Length;i++) {
                    int n=i;
                    double w=388.0/values.Length;
                    var b=Btn(c,238+w*i,y,w-6,values[i],delegate{MusicSetting(delegate{change(n);});},false,chosen==i?cyan:UI.Grey,36);
                    b.Background=chosen==i?Artwork.Ink("#23434E"):bg;
                    b.IsEnabled=enabled;b.FontSize=13.4;
                    UI.Name(b,label+" · "+values[i]+(chosen==i?" · выбрано":""));
                }
            }
            void PlayerPage() {
                var p=host.prefs;
                Heading("Музыка","Выбери вид островка во время музыки. Пример вверху меняется вместе с настройками.");
                for(int i=0;i<4;i++) MusicStyle(i);
                var settings=Card(body,172,285);
                MusicOption(settings,12,"Внутри круга",CoverNames,p.CoverStyle,
                    v=>{p.MusicLook=0;p.CoverStyle=v;},p.MusicLook==0);
                MusicOption(settings,57,"Название в начале",new[]{"2 с","4 с","6 с","Выкл."},p.ShowTrack?p.TrackIntro:3,
                    delegate(int v){p.ShowTrack=v!=3;if(p.ShowTrack) p.TrackIntro=v;},p.MusicLook!=2);
                MusicOption(settings,102,"Кнопки при наведении",new[]{"Показывать","Скрыть"},p.QuickMusic?0:1,v=>p.QuickMusic=v==0);
                MusicOption(settings,147,"Раскрыть плеер",DwellNames,p.PlayerDwell,v=>p.PlayerDwell=v,p.QuickMusic);
                MusicOption(settings,192,"Название при наведении",new[]{"Показывать","Скрыть"},p.MusicLook==2 || p.HoverTitle?0:1,
                    v=>p.HoverTitle=v==0,p.QuickMusic && p.MusicLook!=2);
                MusicOption(settings,237,"На паузе",new[]{"Обычный вид","Оставить плеер"},p.KeepPaused?1:0,v=>p.KeepPaused=v==1,p.MusicLook!=3);
                var help=Card(body,469,87);
                UI.Put(help,UI.Icon("pointer",22,cyan),18,17);
                Paragraph(help,53,13,570,68,!p.QuickMusic?
                    "Компактное управление выключено. Щелчок по Айлби откроет чат. Плеер доступен через «Виджеты».":
                    "Наведи мышь для паузы и смены трека. "+(p.PlayerDwell==3?
                    "Нажми на обложку для полного плеера.":"Задержись над обложкой на "+DwellNames[p.PlayerDwell]+" для полного плеера.")+
                    " Щелчок по планете откроет чат.",14.6);
            }
        }
    }
}
