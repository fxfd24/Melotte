using System;
using System.Text.RegularExpressions;

namespace Orbit {
    static class LocalCommands {
        public static int Minutes(string text) {
            var match=Regex.Match(text,@"^(?:(?:поставь|включи|запусти|установи)\s+)?таймер (?:на )?(.+?)\s*(?:минут[уы]?|мин)?[.?!]?$",RegexOptions.IgnoreCase);
            if (!match.Success) return 0;
            int value;
            string number=match.Groups[1].Value.Trim().ToLowerInvariant();
            if (!Int32.TryParse(number,out value)) {
                string[] small="ноль один два три четыре пять шесть семь восемь девять десять одиннадцать двенадцать тринадцать четырнадцать пятнадцать шестнадцать семнадцать восемнадцать девятнадцать".Split(' ');
                string[] tens="- - двадцать тридцать сорок пятьдесят шестьдесят семьдесят восемьдесят девяносто".Split(' ');
                string[] parts=number.Replace("одну","один").Replace("одна","один").Replace("две","два").Split(' ');
                if (parts.Length>2) return 0;
                value=Array.IndexOf(small,parts[0]);
                if (value<0) {
                    int tensPart=Array.IndexOf(tens,parts[0]);
                    int units=parts.Length==2?Array.IndexOf(small,parts[1]):0;
                    if (tensPart<2 || units<0 || units>9) return 0;
                    value=tensPart*10+units;
                } else if (parts.Length>1) return 0;
            }
            return value>=1 && value<=180?value:0;
        }

        // A model can only propose one phrase. All execution goes through the same
        // preview, validation and explicit confirmation as manually typed input.
        public static readonly string[] Actions={"открой","переключись на","сверни окно","разверни окно","восстанови окно",
            "новая вкладка","следующая вкладка","предыдущая вкладка","найди в интернете","напечатай","таймер","громкость",
            "тише","громче","пауза","следующий трек","отказ"};
        public static string Compose(string action,string value) {
            if (Array.IndexOf(Actions,action)<0 || action=="отказ" || value==null ||
                value.Length>860 || Regex.IsMatch(value,@"[\p{C}\u2028\u2029]")) return "";
            value=value.Trim();
            switch(action) {
                case "открой":case "переключись на":case "напечатай":case "найди в интернете":
                    return value==""?"":action+" "+value;
                case "таймер":case "громкость":
                    int amount;
                    if(!Regex.IsMatch(value,@"\A[0-9]{1,3}\z") || !Int32.TryParse(value,out amount)) return "";
                    return action=="таймер"?(amount>0 && amount<=180?"таймер на "+amount+" минут":""):
                        (amount<=100?"громкость на "+amount:"");
                default: return action;
            }
        }
        public const string Instruction=@"Ты переводишь одну просьбу в JSON. В command запиши действие из списка, в argument только его параметр или пустую строку.
Допустимые действия: открой, переключись на (параметр — название приложения), сверни окно, разверни окно, восстанови окно, новая вкладка, следующая вкладка, предыдущая вкладка, найди в интернете (запрос), напечатай (текст), таймер (минуты цифрами), громкость (процент цифрами), тише, громче, пауза, следующий трек, отказ.
Хочу что-нибудь записать = {""command"":""открой"",""argument"":""блокнот""}
Нужно посчитать расходы = {""command"":""открой"",""argument"":""калькулятор""}
Дай мне пять минут = {""command"":""таймер"",""argument"":""5""}
Сохраняй смысл и имена. Не придумывай адрес или имя. Для путей, скриптов, удаления, отправки, платежей и прочих действий выбери отказ.";
    }
}
