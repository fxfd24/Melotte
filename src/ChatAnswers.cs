using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace Orbit {
    partial class Island {
        // Match only the currently visible, locally constructed alternatives.
        // Never feed model output or previously stored messages to this method.
        bool AnswerChoice(string clean) {
            if(Regex.IsMatch(clean,@"^(нет|отмена|отмени|не надо|потом|хватит|отбой|не сейчас|оставь как есть|не меняй)$")) {
                Ask(phraseBox.Text.Trim());Say("Хорошо, оставим как есть.");return true;
            }
            if(clean.Length==0 || choices.Count==0) return false;
            if(pendingCity && !Regex.IsMatch(clean,@"^(да|хорошо|ага|ок|давай)$")) return false;
            bool yes=Regex.IsMatch(clean,@"^(да|давай|да давай|согласен|согласна|примени|подтверждаю|хорошо|ок|ага)$");
            int slot=ChoiceSlot(clean);
            Choice answer=choices.FirstOrDefault(b=>Mini.Clean(b.Label)==clean);
            if(answer==null && Regex.IsMatch(clean,@"^(2|4|6)$"))
                answer=choices.FirstOrDefault(b=>Mini.Clean(b.Label)==clean+" с");
            if(answer==null && yes) {
                var candidates=choices.Where(b=>b.CanAnswer && b.AcceptYes).ToList();
                if(candidates.Count==1) answer=candidates[0];
            }
            if(answer==null && slot>=0 && slot<choices.Count && !pendingCity) answer=choices[slot];
            if(answer==null && !yes && !pendingCity) {
                var candidates=choices.Where(b=>b.CanAnswer && ChoiceSynonym(Mini.Clean(b.Label),clean)).ToList();
                if(candidates.Count==1) answer=candidates[0];
            }
            if(answer==null && !yes && slot<0) return false;
            if(answer==null || !answer.CanAnswer) {
                phraseBox.Clear();
                AssistantStatus(pendingCity?"Напиши название города или скажи «Отмена».":answer==null?
                    "Уточни вариант. Можно нажать нужную кнопку.":"Подтверди этот выбор кнопкой «"+answer.Label+"».");
                phraseBox.Focus();return true;
            }
            phraseBox.Clear();
            if(answer.AcceptYes || !answer.Keep) {
                var d=ChatBook.Current;
                ChatBook.Touch(d);d.Add(new Message(true,answer.Label));
            }
            Choose(answer);
            return true;
        }
        static int ChoiceSlot(string text) {
            var match=Regex.Match(text,@"^(?:(?:выбираю|хочу|давай|вариант|пункт|номер) )?(перв(?:ый|ая|ое|ую)|втор(?:ой|ая|ое|ую)|трет(?:ий|ья|ье|ью)|четверт(?:ый|ая|ое|ую)|пят(?:ый|ая|ое|ую)|[1-5])(?: вариант| пункт| кнопку)?$");
            if(!match.Success) return -1;
            var word=match.Groups[1].Value;
            if(word.Length==1) return word[0]-'1';
            if(word.StartsWith("перв"))return 0;
            if(word.StartsWith("втор"))return 1;
            if(word.StartsWith("трет"))return 2;
            if(word.StartsWith("четверт"))return 3;
            return 4;
        }
        static bool ChoiceSynonym(string label,string text) {
            switch(label) {
            case "учусь или работаю":return Regex.IsMatch(text,@"^(?:я )?(?:учусь|работаю|учусь в университете|студент|студентка|для учебы|для работы|учеба|работа)$");
            case "играю или веду эфир":return Regex.IsMatch(text,@"^(?:я )?(?:играю|играю в игры|стримлю|веду эфир|стример|для игр|для стрима|игры)$");
            case "хочу настроить по пунктам":case "изменить по пунктам":return Regex.IsMatch(text,@"^(по пунктам|вручную|по отдельности|настроим по пунктам)$");
            case "широкий":return Regex.IsMatch(text,@"^(?:шире|пошире|широкий чат|большой)$");
                case "узкий":return Regex.IsMatch(text,@"^(?:уже|поуже|узкий чат|маленький)$");
                case "обычный":return Regex.IsMatch(text,@"^(?:обычный чат|как было|стандартный|как раньше)$");
                case "в центр экрана":return Regex.IsMatch(text,@"^(?:по центру|в центр|посередине)$");
                case "только айлби":return Regex.IsMatch(text,@"^(?:оставь )?(?:только |одну )?(?:планету|планетка|планета|планетку|без часов|" + Brand.Agent + @")$");
            case "часы и плеер":return Regex.IsMatch(text,@"^(часы|с часами|верни часы)$");
            case "включить":return Regex.IsMatch(text,@"^(включи|включай|включи пожалуйста)$");
            case "выключить":return Regex.IsMatch(text,@"^(выключи|отключи|отключить|выключай)$");
            case "применить":return Regex.IsMatch(text,@"^(так и сделай|применяй|да примени|подходит)$");
            case "не показывать":return Regex.IsMatch(text,@"^(не показывай|без названия|никогда|отключи|скрой название)$");
            case "оставить мини плеер":return Regex.IsMatch(text,@"^(оставь|плеер|оставь плеер|оставь музыку|мини плеер|оставь обложку)$");
            case "вернуть обычный вид":return Regex.IsMatch(text,@"^(верни|обычный|обычный вид|спрячь|скрой плеер|верни " + Brand.Agent + @")$");
            case "винил":return Regex.IsMatch(text,@"^(?:выбираю |хочу |покажи )?(?:винил|виниловую пластинку|пластинку|пластинка)$");
            case "обложка":return Regex.IsMatch(text,@"^(?:оставь |покажи |хочу )?обложку$");
            case "по клику":return Regex.IsMatch(text,@"^(только по клику|по щелчку|по нажатию|не разворачивай|по клику мыши)$");
            case "2 с":case "4 с":case "6 с":
                string number=label.Substring(0,1);
                string words=number=="2"?"две|два":number=="4"?"четыре":"шесть";
                return Regex.IsMatch(text,@"^(?:(?:через|на|давай|показывай|показывай на) )?(?:"+words+"|"+number+@") (?:с|сек|секунд[ыау]?)$");
            case "85":return text=="85 процентов" || text=="восемьдесят пять процентов";
            case "100":return text=="100 процентов" || text=="сто процентов";
            case "115":return text=="115 процентов" || text=="сто пятнадцать процентов";
            default:return false;
            }
        }
        static bool ClearLocalCommand(string text) {
            return text.Split(' ').Length<7 && ShortCommand(text) &&
                Regex.IsMatch(text,@"\b(таймер\w*|минут\w*|полчаса|секундомер\w*|врем\w*|час|фокус|пауз\w*|плеер\w*|трек\w*|музык\w*|тише|громк\w*|звук\w*|настройки|статистик\w*|полк\w*)\b");
        }
        static bool ShortCommand(string text) {
            return Regex.IsMatch(text,@"^(?:" + Brand.Agent + @" )?(?:пожалуйста )?(?:запусти|открой|поставь|поставить|пауза|на паузу|возобнови|приостанови|включи|выключи|убавь|прибавь|выведи|покажи|громкост\w*|секундомер|плеер|таймер|сбрось|фокус|начни|продолжи|останови|переключи|следующ\w* трек|предыдущ\w* трек|тише|громче|настройки|сколько времени|который час|время|без звука|отключи звук)\b");
        }
    }
}
