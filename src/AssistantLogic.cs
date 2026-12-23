using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace Orbit {
    internal sealed class ChatDraft {
        public string Name, Message;
        public bool Instrumental;
        public string Key {get{return Name.Trim().ToLowerInvariant().Replace('ё','е');}}
        static readonly Regex Address=new Regex(@"^(?:@[a-zA-Z][a-zA-Z0-9_]{3,31}|\+[0-9]{7,15})$");
        const string Channel=@"(?:в\s+)?(?:телег(?:рам+|арм)(?:е|у|а)?|telegram|телегу|телеге|тг)";
        const string Who=@"(?<who>@[A-Za-z0-9_]+|\+\d{7,15}|[\p{L}-]+)";
        const string Write=@"(?:напиш[иы]|набери|скажи|отправь(?: сообщение)?)";
        const string Filler=@"(?:\s*(?:ему|ей|им)\b)?(?:\s+(?:такое\s+)?сообщение\b)?";
        static readonly Regex ChatFirst=new Regex(@"^(?:(?:открой|зайди в)\s+)?(?:"+Channel+@"[\s,]+)?(?:переписку|чат|диалог)\s+с[о]?\s+(?<who>[^,:]{1,60}?)(?:\s+"+Channel+@")?[\s,]+(?:и\s+)?"+Write+Filler+@"[\s,:]+(?<message>.+)$",RegexOptions.IgnoreCase);
        static readonly Regex WriteFirst=new Regex(@"^(?:"+Channel+@"[\s,]+)?"+Write+@"\s+(?:"+Channel+@"\s+)?"+Who+@"(?:\s+"+Channel+@")?(?:\s+сообщение\b)?[\s,:]+(?<message>.+)$",RegexOptions.IgnoreCase);
        public static ChatDraft Parse(string text) {
            var phrase=Regex.Replace(text.Trim(),@"\s+"," ");
            var match=ChatFirst.Match(phrase);
            bool instrumental=match.Success;
            if (!match.Success) match=WriteFirst.Match(phrase);
            if (!match.Success) return null;
            var name=match.Groups["who"].Value.Trim();
            var msg=match.Groups["message"].Value.Trim(' ','«','»','"');
            if (msg.Length==0 || name.Length==0) return null;
            if (Regex.IsMatch(msg,@"^при(?:вет|чет)[, ]+как дела[?!.]*$",RegexOptions.IgnoreCase)) msg="Привет, как дела?";
            if (Char.IsLetter(name[0])) name=Char.ToUpperInvariant(name[0])+name.Substring(1);
            return new ChatDraft {Name=name,Message=msg,Instrumental=instrumental};
        }
        public static bool Valid(string address) {return Address.IsMatch(address.Trim());}
        public static string Link(string address,string message) {
            address=address.Trim();
            if (!Valid(address) || String.IsNullOrWhiteSpace(message) || message.Length>1200)
                throw new ArgumentException("Проверь адрес и текст сообщения.");
            return "tg://resolve?"+(address[0]=='@'?"domain=":"phone=")+address.Substring(1)+
                "&text="+Uri.EscapeDataString(message.StartsWith("@")?" "+message:message);
        }
        static readonly string FileName=Path.Combine(Path.GetDirectoryName(Preferences.PathName),"aliases.dat");
        static Dictionary<string,string> Read() {
            if (!File.Exists(FileName)) return new Dictionary<string,string>();
            var bytes=ProtectedData.Unprotect(File.ReadAllBytes(FileName),null,DataProtectionScope.CurrentUser);
            return new JavaScriptSerializer().Deserialize<Dictionary<string,string>>(Encoding.UTF8.GetString(bytes));
        }
        public string Contact() {
            if (Valid(Name)) return Name;
            try {
                string address;
                if (Read().TryGetValue(Key,out address) && Valid(address)) return address;
            } catch (Exception) {}
            return "";
        }
        public bool Remember(string address) {
            if (Valid(Name)) return true;
            try {
                var contacts=Read();
                if (Valid(address)) contacts[Key]=address;
                else if (!contacts.Remove(Key)) return true;
                var bytes=Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(contacts));
                Directory.CreateDirectory(Path.GetDirectoryName(FileName));
                File.WriteAllBytes(FileName,ProtectedData.Protect(bytes,null,DataProtectionScope.CurrentUser));
                return true;
            } catch (Exception) { return false; }
        }
    }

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
        public static async Task<string> Interpret(string phrase,CancellationToken cancel) {
            var serial=new JavaScriptSerializer {MaxJsonLength=65536};
            string instruction=@"Преобразуй запрос в одну короткую русскую команду для Windows.
Ответь JSON с единственным полем command. Допустимые формы: открой НАЗВАНИЕ, переключись на НАЗВАНИЕ,
сверни окно, разверни окно, восстанови окно, новая вкладка, следующая вкладка, предыдущая вкладка,
найди в интернете ЗАПРОС, напечатай ТЕКСТ, таймер на ЧИСЛО минут, тише, громче, пауза, следующий трек,
напиши ИМЯ: ТЕКСТ (для черновика Telegram). Имя и смысл сохрани. Не придумывай адрес или имя.
Никаких путей, скриптов, ввода паролей, удаления, отправки, платежей. Если нельзя, верни command как пустую строку.";
            var data=new {model="qwen3.5:4b",think=false,stream=false,format="json",options=new {temperature=0,num_ctx=4096,num_predict=384},
                messages=new[]{new {role="system",content=instruction},new {role="user",content=phrase}}};
            using (var handler=new HttpClientHandler {AllowAutoRedirect=false,UseProxy=false,UseCookies=false})
            using (var client=new HttpClient(handler){Timeout=TimeSpan.FromSeconds(60),MaxResponseContentBufferSize=65536})
            using (var request=new StringContent(serial.Serialize(data),Encoding.UTF8,"application/json"))
            using (var response=await client.PostAsync("http://127.0.0.1:11434/api/chat",request,cancel)) {
                if (!response.IsSuccessStatusCode) return null;
                var result=serial.Deserialize<Answer>(await response.Content.ReadAsStringAsync());
                var cmd=serial.Deserialize<Parsed>(result.message.content).command;
                if (String.IsNullOrEmpty(cmd) || cmd.Length>900 || Regex.IsMatch(cmd,@"[\p{C}]")) return "";
                return cmd.Trim();
            }
        }
        public class Answer {public Content message {get;set;}}
        public class Content {public string content {get;set;}}
        public class Parsed {public string command {get;set;}}
    }
}
