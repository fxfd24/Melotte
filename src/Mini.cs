using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Orbit {
    // Command grammar only. Never rewrite a person's prompt, recipient or message.
    internal static class Brand {
        internal const string Agent = @"(?:айлби|aylbi|орби|orbi)";
        internal const string App = @"(?:atleyra|атлейра|melotte|мелотт|orbit)";
        internal const string Either = "(?:" + Agent + "|" + App + ")";
        internal static string ModelLabel(string source) {
            return source=="Orbit Mini" ? "Aylbi Mini" : source;
        }
    }

    internal static class Embedded {
        public static Stream Open(string name) {
            var stream=typeof(Embedded).Assembly.GetManifestResourceStream("Orbit."+name);
            if (stream==null) throw new InvalidDataException(name);
            return stream;
        }
        public static T Json<T>(string name) {
            using (var input=new StreamReader(Open(name),Encoding.UTF8))
                return new JavaScriptSerializer().Deserialize<T>(input.ReadToEnd());
        }
    }

    // One small quantized hidden layer. No native runtime, network or background thread.
    sealed class Mini {
        public static readonly Mini Instance=new Mini();
        readonly Dictionary<string,int> vocabulary=new Dictionary<string,int>(StringComparer.Ordinal);
        readonly string[] labels;
        readonly int hidden;
        readonly float[] w,b,u,c;

        Mini() {
            using (var file=new BinaryReader(Embedded.Open("Mini"))) {
                if (Encoding.ASCII.GetString(file.ReadBytes(4))!="OM01") throw new InvalidDataException();
                int count=file.ReadUInt16();
                hidden=file.ReadUInt16();
                labels=new string[file.ReadUInt16()];
                for(int i=0;i<count;i++) vocabulary.Add(file.ReadString(),i);
                for(int i=0;i<labels.Length;i++) labels[i]=file.ReadString();
                w=Weights(file,count*hidden);
                b=Weights(file,hidden);
                u=Weights(file,hidden*labels.Length);
                c=Weights(file,labels.Length);
            }
        }
        static float[] Weights(BinaryReader file,int size) {
            float scale=file.ReadSingle();
            var data=new float[size];
            for(int i=0;i<size;i++) data[i]=file.ReadSByte()*scale;
            return data;
        }
        static readonly Regex Words=new Regex(@"[а-яa-z0-9]+");
        static readonly Regex Stop=new Regex(@"\b(не|нет|никогда|запрещаю|нельзя|кроме|потом|или|а затем|и)\b");
        public static string Clean(string text) {
            return Regex.Replace(text.ToLowerInvariant().Replace('ё','е'),@"[^а-яa-z0-9]+"," ").Trim();
        }
        public static bool Ambiguous(string text) {
            return Stop.IsMatch(Clean(text)) || text.Length>160 || Regex.IsMatch(text,@"[-−]\s*\d|\d[.,:]\d");
        }
        public string Predict(string text,out double confidence) {
            confidence=0;
            if (Ambiguous(text)) return "other";
            // The shipped classifier was trained with the original name. Normalize only its copy.
            string tokens=Regex.Replace(Clean(text),@"\b(?:айлби|aylbi|orbi)\b","орби");
            string phrase=Regex.Replace(tokens,@"[0-9]+","0");
            var x=new Dictionary<int,int>();
            int all=0,known=0;
            foreach (Match m in Words.Matches(phrase)) {
                string word=m.Value;
                int index;
                if (vocabulary.TryGetValue(word,out index)) x[index]=2;
                word="^"+word+"$";
                for (int n=3;n<=4;n++)
                    for(int i=0;i+n<=word.Length;i++) {
                        all++;
                        if (!vocabulary.TryGetValue("."+word.Substring(i,n),out index)) continue;
                        x[index]=1;known++;
                    }
            }
            if (x.Count==0 || known<all*.45) return "other";
            var h=(float[])b.Clone();
            var y=(float[])c.Clone();
            double norm=Math.Sqrt(x.Values.Sum(value=>value*value));
            foreach(var pair in x)
                for(int j=0;j<h.Length;j++) h[j]+=w[pair.Key*hidden+j]*(float)(pair.Value/norm);
            for (int j=0;j<h.Length;j++)
                if (h[j]>0) for(int k=0;k<y.Length;k++) y[k]+=h[j]*u[j*y.Length+k];
            float peak=y.Max();
            confidence=1.0/y.Sum(s=>Math.Exp(s-peak));
            return confidence>=.7?labels[Array.IndexOf(y,peak)]:"other";
        }

        // Slot values are parsed independently of the model. Never invent a number.
        static readonly string[] Small="ноль один два три четыре пять шесть семь восемь девять десять одиннадцать двенадцать тринадцать четырнадцать пятнадцать шестнадцать семнадцать восемнадцать девятнадцать".Split(' ');
        static readonly string[] Tens="X X двадцать тридцать сорок пятьдесят шестьдесят семьдесят восемьдесят девяносто".Split(' ');
        public static int Number(string text) {
            string s=Clean(text);
            if (Regex.IsMatch(s,@"\b(час\w*|секунд\w*|дн\w*|половин\w*|раз\w*|плюс|минус|тысяч\w*|миллион\w*|\w+сот|двести|триста|четыреста)\b")) return -1;
            var parts=s.Split(' ');
            int value=-1;
            for(int i=0;i<parts.Length;i++) {
                int n;
                string piece=parts[i]=="одну"||parts[i]=="одна"?"один":parts[i]=="две"?"два":parts[i];
                if (piece.Length==0) continue;
                if (Char.IsDigit(piece[0])) {
                    if (!Int32.TryParse(piece,out n)) return -1;
                } else {
                    n=Array.IndexOf(Small,piece);
                    int tens=Array.IndexOf(Tens,piece);
                    if (piece=="сто") n=100;
                    else if (tens>=2) {
                        n=tens*10;
                        if(i+1<parts.Length) {
                            int unit=Array.IndexOf(Small,parts[i+1].Replace("две","два").Replace("одну","один").Replace("одна","один"));
                            if (unit>0 && unit<10) { n+=unit;i++; }
                        }
                    }
                    if(n<0) continue;
                }
                if(value!=-1) return -1;
                value=n;
            }
            return value;
        }
        // Presenting a tour interrupts the whole conversation. It requires a
        // standalone request from the user, never a statistical label alone.
        static readonly Regex TourRequest=new Regex(
            @"^(?:" + Brand.Agent + @" )?(?:пожалуйста )?(?:"+
            @"(?:покажи|расскажи) (?:мне )?(?:что (?:ты )?умеешь|возможности(?: " + Brand.Agent + @"| " + Brand.App + @"| приложения)?)|"+
            @"(?:(?:включи|покажи|запусти|открой|начни|повтори|проведи|хочу посмотреть) (?:мне )?)?"+
            @"(?:обзор|демо|экскурсию|знакомство)(?: приложения| " + Brand.Agent + @"| " + Brand.App + @"| по (?:чату|приложению|" + Brand.Either + @")| с " + Brand.Agent + @")?|"+
            @"(?:покажи|открой|запусти|повтори) (?:обучение|подсказки " + Brand.Either + @")"+
            @")(?: пожалуйста)?$");
        public static bool WantsTour(string clean) {return clean.Length<=100 && TourRequest.IsMatch(clean);}
        public static string Intent(string phrase) {
            if (Ambiguous(phrase)) return null;
            string clean=Clean(phrase);
            if (Regex.IsMatch(clean,@"\b(выключ\w*|выруб\w*|отключ\w*|перезагру\w*|удал\w*|остан\w*)\b.*\b(компьютер\w*|систем\w*|ноутбук\w*|пк|винд\w*|windows)\b")) return null;
            if (Regex.IsMatch(clean,@"^(?:поставь |запусти |включи )?(?:таймер |фокус )?на полчаса$")) return "timer:30";
            int minutes=LocalCommands.Minutes(phrase);
            if (minutes>0) return "timer:"+minutes;
            double probability;
            string label=Instance.Predict(phrase,out probability);
            if(label=="tour" && !WantsTour(clean)) return null;
            if (label=="volume" || label=="timer") {
                int value=Number(phrase);
                if (label=="timer" && value>=1 && value<=180 && Regex.IsMatch(clean,@"\b(мин\w*|таймер\w*|отсчет\w*|фокус\w*)\b")) return "timer:"+value;
                if (label=="volume" && value>=0 && value<=100 && Regex.IsMatch(clean,@"\b(громк\w*|звук\w*|процент\w*)\b")) return "volume:"+value;
                return null;
            }
            if (label=="other" || Regex.IsMatch(clean,@"[0-9]") || Number(phrase)>=0 && label!="previous") return null;
            if (label.StartsWith("timer_") && label!="timer_page" && !Regex.IsMatch(clean,@"\b(таймер\w*|отсчет\w*|фокус\w*)\b")) return null;
            if ((label=="mute" || label=="unmute") && !Regex.IsMatch(clean,@"\b(\w*звук\w*|динамик\w*|громк\w*|мьют|тишин\w*)\b")) return null;
            return label;
        }
    }
}
