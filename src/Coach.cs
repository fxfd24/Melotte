using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;

namespace Orbit {
    partial class Island {
        static bool ClassicIntent(string value) {
            switch(value) {
                case "timer_page":case "timer_pause":case "timer_resume":case "timer_reset":
                case "watch":case "player":case "stats":case "shelf":case "options":
                case "quieter":case "louder":case "next":case "previous":case "pause":
                case "play":case "time":case "mute":case "unmute":return true;
            }
            return value!=null && (value.StartsWith("volume:") || value.StartsWith("timer:"));
        }

        // Match only the user's own message. A match can present options, never
        // approve a change, download a tool or give another program access.
        static string GuideTopic(string input,string text) {
            if(text.Length==0 || text.Length>170) return "";
            string tool=ToolHint(text);
            if(tool!="") return tool;
            if(Mini.WantsTour(text)) return "tour";
            if(Regex.IsMatch(text,@"^(привет|приветик|привет " + Brand.Agent + @"|" + Brand.Agent + @" привет|здравствуй|здравствуйте|даров|добрый день|помоги|помощь|что умеешь|как начать)$")) return "hi";
            if(Regex.IsMatch(text,@"^(спасибо|благодарю|спасибо " + Brand.Agent + @")$")) return "thanks";
            if(Regex.IsMatch(text,@"\b(пиш[иу]|напиши|составь|переведи|сочини|прочитай|отправь|перешли|найди (?:чат|контакт))\b")) return "";
            if(Regex.IsMatch(text,@"^(?:" + Brand.Agent + @" )?(?:покажи |открой |где |какая у (?:тебя|нас) )?(?:лицензи\w*|условия " + Brand.Either + @"|об " + Brand.Either + @"|авторские права|источники и лицензии)(?: " + Brand.Either + @")?$")) return "about";
            if(Regex.IsMatch(text,@"\b(коротки\w* режим|режим муз\w*|винил\w*|пластинк\w*|вместо обложк\w*|вид круга|стиль круга|внутри круж\w*|быстр\w* плеер|музыкальн\w* остров\w*|дизайн плеер\w*|кнопк\w* при наведении|назван\w* при наведении|управлен\w* при наведении)\b") ||
                Regex.IsMatch(text,@"\b(песн\w*|музык\w*|плеер\w*|трек\w*|обложк\w*)\b") &&
                Regex.IsMatch(text,@"круж|круг|назван|коротк|нав[её]д|удерж|вид|настр|волну|волна|строк[ау]|переключать|кнопк|стрелк|по клику|по щелчку|управлен|задерж|начал|на паузе|после паузы|при паузе|плеер.+пауз")) return "music";
            if(Regex.IsMatch(text,@"\b(комп|компьютер|ноутбук|ноут|пк|систем[ау]|винд[уа])\b") && Regex.IsMatch(text,@"\b(лага\w*|медленн\w*|тормоз\w*|тупит|висн\w*)\b")) return "lag";
            if(Regex.IsMatch(text,@"\b(тормозит|зависает|лагает|фризит|тупит|медленн\w* (?:работает|компьютер)|очист\w* (?:память|озу)|mem reduct|закончилась память)\b")) return "lag";
            if(Regex.IsMatch(text,@"\b(3\s?[dд]|blender|блендер\w*|baku|трехмерн\w*)\b")) return "creative";
            if(Regex.IsMatch(text,@"\b(стрим\w*|режим стримера|эфир\w*|трансляци\w*|obs|обс|скрыть данные|скрой данные|защити экран)\b")) return "privacy";
            if(Regex.IsMatch(text,@"\b(погод\w*|температур\w* на улице|город погоды)\b")) return "weather";
            bool chat=Regex.IsMatch(text,@"\b(чат\w*|переписк\w*|диалог\w*)\b");
            bool adjust=Regex.IsMatch(text,@"\b(размер\w*|масштаб\w*|крупн\w*|мельче|мелк\w*|меньше|больше|по(?:мельче|меньше|больше|крупнее)|уменьш\w*|увелич\w*|сбро\w*)\b");
            if(Regex.IsMatch(text,@"\b(шрифт\w*|букв[ыау])\b") && (chat || adjust || Regex.IsMatch(text,@"\b(настрой|[0-9]{2,3})\b")) ||
                Regex.IsMatch(text,@"\bтекст\w*\b") && adjust && (chat || Regex.IsMatch(text,@"\b(крупн\w*|мельче|мелк\w*|размер\w*)\b"))) return "chatZoom";
            if(chat && (adjust || Regex.IsMatch(text,@"\b((?:по)?шире|(?:по)?уже|расшир\w*|суз\w*|растян\w*|узк\w*|широк\w*|обычн\w* чат)\b"))) return "chatSize";
            if(Regex.IsMatch(text,@"\b(глаз(?:а|к\w*|ами)?|моргани\w*|морга\w*|(?:следи|смотри)\w* за (?:курсор\w*|мыш\w*)|жив\w* " + Brand.Agent + @"|движени\w* " + Brand.Agent + @")\b") &&
                Regex.IsMatch(text,@"\b(" + Brand.Agent + @"|планет\w*|глазк\w*|перестань|выключи|включи|не (?:двигай|моргай|следи|смотри))\b")) return "face";
            if(Regex.IsMatch(text,@"\b(внизу|справа|слева|снизу|сверху|прав\w* уг\w*|лев\w* уг\w*|положение|вверх\w*|в центр\w*|по центру|посередине)\b") ||
                Regex.IsMatch(text,@"\b(перетащ\w*|передвиг\w*|двигать|перемест\w*|подвин\w*|перетаскив\w*)\b") &&
                Regex.IsMatch(text,@"\b(тебя|чат\w*|остров\w*|окно|планет\w*|" + Brand.Either + @")\b")) return "position";
            if(Regex.IsMatch(text,@"\b(монитор\w*|другой экран|экран [1234])\b")) return "monitor";
            if(Regex.IsMatch(text,@"\b(масштаб\w*|размер\w* (?:" + Brand.Agent + @"|остров\w*)|поменьше|покрупнее|увеличь остров\w*|уменьши остров\w*)\b")) return "scale";
            if(Regex.IsMatch(text,@"\b(сирен\w*|мятн\w*|персик\w*|бирюз\w*|цвет\w*|перекрась)\b")) return "colour";
            if(Regex.IsMatch(text,@"\b(скры\w* час\w*|убер\w* врем\w*|без (?:час\w*|времени)|планет\w*|часы|внешн\w* вид\w*|свернут\w* вид)\b")) return "design";
            if(Regex.IsMatch(text,@"\b(голос\w*|диктовк\w*|микрофон\w*|распознаван\w* речи)\b")) return "voice";
            if(Regex.IsMatch(text,@"\b(приветстви[ея]|здоровайся)\b")) return "greeting";
            if(Regex.IsMatch(text,@"\b(автозапуск\w*|автозагрузк\w*|при входе|при старте|вместе с windows)\b")) return "start";
            if(Regex.IsMatch(text,@"\b(наведени\w*|навод\w* м\w*)\b")) return "hover";
            if(Regex.IsMatch(text,@"\b(полноэкран\w*|игр\w*|в игре)\b")) return "games";
            if(Regex.IsMatch(text,@"\b(анимаци\w*|движени\w* " + Brand.Agent + @")\b")) return "motion";
            if(Regex.IsMatch(text,@"\b(громкост\w*|звука)\b") && Regex.IsMatch(text,@"индикатор|показыв|баннер|уведомлен")) return "level";
            if(Regex.IsMatch(text,@"\b(трек\w*|музык\w*|песн\w*)\b") && Regex.IsMatch(text,@"смен\w* трек|показыв|баннер|уведомлен")) return "tracks";
            if(Regex.IsMatch(text,@"\b(уведомлен\w*|личн\w* сообщен\w*|текст сообщен\w*)\b")) return "notices";
            if(Regex.IsMatch(text,@"\b(истори\w* (?:чат\w*|разговор\w*|диалог\w*)|^история$|сохраня\w* чаты|сохранени\w* чат\w*)\b")) return "history";
            if(Regex.IsMatch(text,@"\b(навык\w*|скилл?\w*|обучени\w*|учись на повторах)\b")) return "skills";
            if(Regex.IsMatch(text,@"\b(обновлени\w*|автообновлени\w*|обнови " + Brand.Agent + @"|обнови " + Brand.App + @"|новая версия)\b")) return "updates";
            if(Regex.IsMatch(text,@"\b(закрепи\w*|открепи\w*|поверх окон)\b")) return "pin";
            if(Regex.IsMatch(text,@"\b(lite|лайт|слаб\w* (?:пк|комп\w*|желез\w*)|режим производительности|режим работы|экономн\w*)\b")) return "lite";
            if(Regex.IsMatch(text,@"\b(выб\w* (?:нейросет\w*|модел\w*)|модели|модель выбрать|каталог|мозг\w*|какая (?:модель|нейросеть) (?:мне )?подойдет|подбери модель|скачай модель|подключи модель|большую модель|хочу общаться|хочу поговорить)\b")) return "models";
            if(Regex.IsMatch(text,@"\b(настрой\w*|помоги начать|в первый раз|под меня)\b")) return "setup";
            return "";
        }

        static string MiniGuide(string input,string clean) {
            if(input.Length>100 || clean.Split(' ').Length>6 || input.Contains("?")) return "";
            string intent=Mini.Intent(input);
            switch(intent) {
                case "setup":case "design":case "privacy":case "weather":
                case "creative":case "voice":case "lag":case "skills":case "updates":case "models":
                    return intent;
            }
            return "";
        }

        static bool RelevantToOrbit(string topic,string clean) {
            if(topic!="" && topic==ToolHint(clean)) return true;
            if(topic=="tour") return Mini.WantsTour(clean);
            if(topic=="setup") return Regex.IsMatch(clean,@"^(?:" + Brand.Agent + @" )?(?:настрой (?:все |меня )?(?:под меня|" + Brand.Either + @"|островок)|настройки(?: " + Brand.Agent + @"| " + Brand.App + @"| островка)?|помоги начать|в первый раз|под меня|хочу настроить\w*(?: все)?)$");
            if(topic=="hi") return Regex.IsMatch(clean,@"^(?:помощь|что умеешь|как начать)$");
            if(topic=="thanks" || topic=="") return false;
            if(clean.Length>145 || Regex.IsMatch(clean,@"^(объясни|опиши|сравни|придумай|для чего|что такое|расскажи|перечисли|можно ли|зачем|когда|сколько|в каком|кто|какой (?:цвет|город)|почему (?!компьютер|тормозит|лагает|ноутбук|комп ))\b")) return false;
            if((topic=="chatSize" || topic=="chatZoom") &&
                Regex.IsMatch(clean,@"\b(?:в|для) (?!чат\w*|переписк\w*|диалог\w*|сообщени\w*|" + Brand.Agent + @"\b|" + Brand.App + @"\b)\w+")) return false;
            if(Regex.IsMatch(clean,@"\b(остров\w*|" + Brand.Either + @"|мини " + Brand.Agent + @")\b")) return true;
            if(Regex.IsMatch(clean,@"^(?:пожалуйста )?(?:настрой\w*|включи|выключи|отключи|активируй|скрой|свернись|скрывай\w*|показывай|закрепи|открепи|убери|оставь|поставь|размести|измен[ия]\w*|перекрась|перемести|увеличь|уменьши|поменяй|открой настройки|выбери|подбери|помоги настроить)\b")) return true;
            switch(topic) {
            case "lag":return Regex.IsMatch(clean,@"\b(комп\w*|ноут\w*|винд\w*|пк|озу|память|mem reduct|система)\b");
            case "creative":return Regex.IsMatch(clean,@"\b(хочу|сдела\w*|созда\w*|инструмент|софт|посоветуй|нужна|чем|помоги|моделирова\w*)\b");
            case "models":return Regex.IsMatch(clean,@"\b(нейросет\w*|модел\w* (?:мне )?подойдет|модель выбрать|для пк|хочу (?:общаться|поговорить)|каталог моделей|мозг для)\b");
            case "privacy":return Regex.IsMatch(clean,@"\b(защит\w*|пряч\w*|скр\w*|режим стример\w*|для стрим\w*|данные|приватн\w*)\b");
            case "music":return Regex.IsMatch(clean,@"коротк|режим|навед|удерж|кнопк|круж|круг|обложк|стрелк|плеер|винил|пластинк");
                case "chatSize":case "chatZoom":return true;
                case "position":return Regex.IsMatch(clean,@"перетащ|передвиг|двигать|перемест|внизу справа|снизу справа|по центру экрана|в центр экрана");
                case "face":case "motion":return Regex.IsMatch(clean,@"глазк|не (?:двигай|моргай|следи|смотри)|анимаци");
                case "about":return true;
            default:return Regex.IsMatch(clean,@"^(?:хочу )?(?:погод[ау]|без часов|только планету|навыки|автозапуск|голос|диктовку|истори[яю] чат\w*|обновления|масштаб|lite|лайт|внизу справа|снизу справа|поменьше|покрупнее|мои навыки)$");
            }
        }

        bool Guide(string input,string clean,bool keepDraft=false) {
            if(WidgetGuide(input,clean,keepDraft)) return true;
            if(ToolHint(clean)!="") return false;
            // The chosen language model owns ordinary chat. Mini may suggest
            // a guide only in command-only mode, and can never infer a tour.
            bool neural=Model.Neural(BrainKey);
            var topic=GuideTopic(input,clean);
            if(topic=="" && !neural) topic=MiniGuide(input,clean);
            if(topic=="" || neural && !RelevantToOrbit(topic,clean)) return false;
            Ask(input,keepDraft);
            switch(topic) {
                case "hi":
                    Say("Привет! Я Айлби. Могу настроить островок, проверить нагрузку на ПК и подсказать модель для разговоров. С чего начнём?",
                    NextChoice("Настрой всё под меня",SetupHome),NextChoice("Покажи возможности",delegate{StartTour(false);}),
                    NextChoice("Подобрать модель",delegate{SuggestModel("");}));break;
            case "about":
                Say("Atleyra "+ReleaseInfo.Version+" выпускает fxfd24. Сведения о компонентах, условиях моделей и обработке данных собраны в разделе «Об Atleyra».",
                    SectionButton("Об Atleyra",Section.About));break;
                case "thanks":Say("Рад помочь!");break;
                case "tour":
                    Say("Покажу элементы чата. Нажми Esc или просто начни печатать, чтобы закончить.");
                    StartTour(false);break;
                case "setup":SetupHome();break;
                case "models":SuggestModel("");break;
                case "creative":CreativeTip();break;
                case "lag":ComputerTip();break;
                case "music":MusicGuide(clean);break;
                case "weather":WeatherGuide();break;
                case "privacy":ShieldGuide();break;
                case "voice":
                    Say(VoicePack.Ready?"Русская речь уже работает без интернета. После записи я покажу фразу. Для команд на ПК потребуется подтверждение.":
                        "Для диктовки скачаю Vosk и русскую модель, всего 61 МБ. После этого сможешь говорить без интернета. Запись включается только по нажатию.",
                        Pick(VoicePack.Ready?"Начать запись":"Скачать голос",Talk,true));break;
                default:Setting(topic,clean);break;
            }
            return true;
        }

        void CreativeTip() {
            Say("Для 3D попробуй Baku. Он запускает Blender без обычного окна. Агент может собрать сцену, проверить результат и откатить изменения.\n\nЕсть сборка для Windows. Пока Baku не подключён к Atleyra, я помогу составить задание.",
                ResourceButton("Baku для Windows","https://anoma.ly/baku/"),
                Pick("Пример задания",delegate {
                    Say("Попробуй так. «Сделай настольный светильник в форме Сатурна. Радиус шара 9 см, наклон кольца 22°. Белое основание, тёплый свет. Покажи вид сбоку и сверху до экспорта в GLB».",
                        ResourceButton("Открыть сайт Baku","https://anoma.ly/baku/"));
                },true));
        }
        Choice ResourceButton(string title,string url) {
            return Pick(title,delegate {
                if(checking) return;
                try {Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}
                catch(Exception) {AssistantStatus("Не удалось открыть ссылку. Проверь браузер.");}
            },true);
        }

        async void ComputerTip() {
            if(checking) {ComputerAdvice(47,32,12);return;}
            int current=turn;
            var d=ChatBook.Current;
            long i,k,u,i2,k2,u2;
            bool cpu=GetSystemTimes(out i,out k,out u);
            ChatPaint();ChatStatus("Проверяю загрузку процессора и памяти…");
            await Task.Delay(550);
            if(turn!=current || d!=ChatBook.Current || chatGeneration!=null || ai!=null || historyOpen) return;
            var ram=new MemoryStatus {Length=(uint)Marshal.SizeOf(typeof(MemoryStatus))};
            if(!GlobalMemoryStatusEx(ref ram)) {Say("Сейчас Windows не сообщает объём свободной памяти. Загляни в Диспетчер задач.");return;}
            int load=-1;
            if(cpu && GetSystemTimes(out i2,out k2,out u2)) {
                long diff=k2+u2-k-u;
                if(diff>0) load=(int)Math.Max(0,Math.Min(100,Math.Round(100-100.0*(i2-i)/diff)));
            }
            ComputerAdvice((int)ram.Load,ram.Total/Hardware.GiB,load);
        }
        void ComputerAdvice(int used,double total,int load) {
            string hint=used>=85?"Памяти осталось мало. Сохрани работу и закрой тяжёлые вкладки. В Диспетчере задач отсортируй процессы по памяти.":
                load>=80?"Процессор сейчас загружен. В Диспетчере задач отсортируй процессы по ЦП. Проверь, какая программа наверху.":
                "По этому замеру перегрузки не видно. Открой «Систему», когда снова начнутся задержки.";
            Say("Сейчас занято "+used+"% из "+Hardware.Format(total)+" ОЗУ."+(load>=0?" Загрузка процессора "+load+"%.":"")+"\n\n"+hint+
                "\n\nMem Reduct показывает расход памяти и умеет очищать кэш. Ускорение не гарантировано. Сначала проверь причину.",
                Pick("Открыть «Систему»",delegate {Switch(Page.Stats);},true),
                ResourceButton("Mem Reduct на GitHub","https://github.com/henrypp/memreduct/releases/latest"),
                Pick("Как облегчить Atleyra?",delegate {Setting("lite","");},true));
        }
    }
}
