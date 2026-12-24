using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Orbit {
    // Orthographic suggestions for transcription without capitalization. These are grammatical
    // word forms, not identities or aliases. They never add a control, choose a row, or grant access.
    internal static class RussianForms {
        static readonly Dictionary<string,List<string>> Index=new Dictionary<string,List<string>>(StringComparer.OrdinalIgnoreCase);
        static void Add(string form,string word) {
            List<string> list;
            if(!Index.TryGetValue(form,out list)) Index[form]=list=new List<string>();
            if(!list.Contains(word)) list.Add(word);
        }
        static void Nouns(string words,int trim,params string[] endings) {
            foreach(var word in words.Split(' ')) {
                string stem=word.Substring(0,word.Length-trim);
                foreach(string ending in endings) Add(stem+ending,word);
            }
        }
        static RussianForms() {
            Nouns("Адам Азамат Айдар Александр Антон Арсен Артём Артур Богдан Борис Вадим Валентин Виктор Владимир Владислав "+
                "Всеволод Вячеслав Герман Глеб Давид Даниил Данил Данис Денис Егор Захар Иван Ильдар Кирилл Константин Леонид "+
                "Макар Максим Марат Марк Михаил Назар Олег Платон Ринат Роберт Роман Руслан Рустам Святослав Семён Станислав "+
                "Степан Тимур Фёдор Филипп Эдуард Ярослав",0,"а","у","ом","е");
            Nouns("Алексей Андрей Игорь Камиль Матвей Николай Сергей Тимофей Эмиль",1,"я","ю","ем","е");
            Nouns("Аркадий Василий Виталий Геннадий Георгий Григорий Дмитрий Евгений Юрий",1,"я","ю","ем","и");
            Nouns("Аня Боря Ваня Валя Вася Витя Володя Галя Даня Дарья Дуня Женя Зоя Илья Катя Коля Костя Лёня Люся Майя "+
                "Маня Марья Митя Надя Настя Наталья Оля Петя Соня Софья Таня Федя Юля",1,"и","е","ю","ей");
            Nouns("Алина Алиса Алёна Ангелина Анна Валентина Варвара Василиса Вера Виола Влада Галина Гера Дима Диана Ева "+
                "Екатерина Елена Зина Ира Ирина Карина Кира Кристина Лариса Лена Лиза Лида Люба Люда Людмила Марина Марта Мила "+
                "Надежда Никита Нина Оксана Полина Рита Света Светлана Слава Тамара Татьяна Ульяна Юра Яна",1,"ы","е","у","ой");
            Nouns("Анастасия Валерия Виктория Дария Евгения Ксения Лидия Мария Наталия София Юлия",1,"и","ю","ей");
            Nouns("Гриша Даша Лёша Маша Миша Наташа Паша",1,"и","е","у","ей");
            Nouns("Вика Ника Ольга",1,"и","е","у","ой");
            Nouns("Павел",2,"ла","лу","лом","ле");
            Nouns("Лев",2,"ьва","ьву","ьвом","ьве");
            Nouns("Пётр",3,"етра","етру","етром","етре");
        }
        public static string Hints(string goal,ISet<string> candidates) {
            var variants=new List<string>();
            var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(Match token in Regex.Matches(goal,@"\b[а-яё]{3,18}\b",RegexOptions.IgnoreCase)) {
                List<string> forms;
                if(!seen.Add(token.Value) || !Index.TryGetValue(token.Value,out forms)) continue;
                foreach(string form in forms) candidates.Add(Mini.Clean(form));
                variants.Add(token.Value+" → "+String.Join(" / ",forms));
                if(variants.Count==4) break;
            }
            return String.Join(", ",variants);
        }
    }
}
