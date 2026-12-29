using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Security.Cryptography;

namespace Orbit {
    // Only messages typed into the chat belong here. The desktop agent's goal,
    // window observations, action log and permission prompts stay separate.
    sealed class Message {
        public bool User {get;set;}
        public string Text {get;set;}
        public string Source {get;set;}
        public string Card {get;set;}
        public bool Complete {get;set;}
        public Message() {}
        public Message(bool user,string text,string source="",string card="") {
            User=user;Text=text;Source=source;Card=card;Complete=true;
        }
    }

    sealed class Dialogue {
        public List<Message> Messages {get;set;}
        [ScriptIgnore] public string Draft="";
        [ScriptIgnore] public bool HasDraft {get{return !String.IsNullOrWhiteSpace(Draft);}}
        public Dialogue() {Messages=new List<Message>();}
        [ScriptIgnore] public string Title {
            get {
                var m=Messages.FirstOrDefault(x=>x.User);
                var title=m==null?(HasDraft?Draft:"Новый чат"):m.Text;
                return (HasDraft?"Черновик · ":"")+Regex.Replace(title,@"\s+"," ").Trim();
            }
        }
        public void Add(Message message) {
            Messages.Add(message);
            while(Messages.Count>80) {
                Messages.RemoveAt(0);
                if(Messages.Count>0 && !Messages[0].User) Messages.RemoveAt(0);
            }
        }
        // A payload is made solely of pairs from the current thread. Neither the
        // text of a model response nor card metadata can inject a system role.
        public List<Dictionary<string,string>> Context(string prompt) {
            string instruction="Ты Айлби (Aylbi), локальный помощник в Atleyra для Windows. Atleyra входит в экосистему Melotte. Отвечай кратко на языке последнего вопроса. По умолчанию по-русски и на «ты». "+
                "Отвечай на текущий вопрос, даже если тема сменилась. Сначала предложи полезный вариант, затем при необходимости задай один уточняющий вопрос. "+
                "Сейчас открыт обычный чат без доступа к экрану, файлам и интернету. Помогай с планами, текстом и расчётами. "+
                "Если спрашивают, можешь ли ты сделать что-то в другой программе, обязательно укажи на кнопку «Действия» под полем ввода. "+
                "Это отдельный экспериментальный режим для работы в окне с разрешения пользователя. Доступность зависит от интерфейса программы. "+
                "Не выдумывай выполненных действий. Для обычных вопросов режимы не упоминай.";
            var result=new List<Dictionary<string,string>>();
            int budget=2850-Units(instruction)-Units(prompt);
            for(int i=Messages.Count-1;i>=1 && result.Count<24;i--) {
                var reply=Messages[i];var question=Messages[i-1];
                if(reply.User || !question.User || !reply.Complete || !question.Complete || reply.Card=="interrupted" || reply.Card=="guide") continue;
                budget-=Units(question.Text)+Units(reply.Text);
                if(budget<0) break;
                result.Insert(0,Line("assistant",reply.Text));
                result.Insert(0,Line("user",question.Text));
                i--;
            }
            result.Insert(0,Line("system",instruction));
            result.Add(Line("user",prompt));
            return result;
        }
        static int Units(string value) {
            // Reserve room for chat templates and generation in a 4096 token context.
            return 20+(int)Math.Ceiling(Encoding.UTF8.GetByteCount(value)*.55);
        }
        static Dictionary<string,string> Line(string role,string content) {
            return new Dictionary<string,string>{{"role",role},{"content",content}};
        }
    }

    sealed class Dialogues {
        readonly string file;
        public const int Limit=24;
        const int Bytes=4194304;
        public List<Dialogue> Items=new List<Dialogue>();
        public Dialogue Current=new Dialogue();
        public bool Broken {get;private set;}
        // Keep unsent conversations in RAM only. They never enter Items, so a
        // new draft cannot evict saved messages or add empty entries on disk.
        readonly List<Dialogue> drafts=new List<Dialogue>();
        public IEnumerable<Dialogue> History {
            get {
                if(Current.HasDraft && !Items.Contains(Current)) yield return Current;
                foreach(var d in drafts) yield return d;
                foreach(var d in Items) yield return d;
            }
        }
        public void SwitchTo(Dialogue next) {
            if(next==Current) return;
            drafts.Remove(next);
            if(Current.HasDraft && !Items.Contains(Current)) {
                drafts.Insert(0,Current);
                if(drafts.Count>Limit) drafts.RemoveAt(Limit);
            }
            Current=next;
        }
        static JavaScriptSerializer Serializer() {return new JavaScriptSerializer {MaxJsonLength=Bytes,RecursionLimit=10};}
        public Dialogues(string path,bool restore) {
            file=path;
            if(!restore || path==null || !File.Exists(path)) return;
            try {
                if(new FileInfo(path).Length>Bytes) throw new InvalidDataException();
                var plain=ProtectedData.Unprotect(File.ReadAllBytes(path),null,DataProtectionScope.CurrentUser);
                var items=Serializer().Deserialize<List<Dialogue>>(new UTF8Encoding(false,true).GetString(plain));
                if(items==null || items.Count>Limit || items.Any(d=>d==null || d.Messages==null ||
                    d.Messages.Count>80 || d.Messages.Any(m=>m==null || String.IsNullOrWhiteSpace(m.Text) ||
                    m.Text.Length>16384 || (m.Card??"").Length>24 || (m.Source??"").Length>100))) throw new InvalidDataException();
                Items=items;
                // Start with a blank chat so the previous user's messages aren't visible on launch.
            } catch(Exception) {Broken=true;}
        }
        public void Touch(Dialogue d) {
            drafts.Remove(d);Items.Remove(d);Items.Insert(0,d);Current=d;
            if(Items.Count>Limit) Items.RemoveAt(Items.Count-1);
        }
        public bool Save() {
            if(file==null) return true;
            if(Broken) return false;
            string temp=file+".tmp";
            try {
                var data=Encoding.UTF8.GetBytes(Serializer().Serialize(Items));
                if(data.Length>Bytes-4096) return false;
                var cipher=ProtectedData.Protect(data,null,DataProtectionScope.CurrentUser);
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllBytes(temp,cipher);
                if(File.Exists(file)) File.Replace(temp,file,null);
                else File.Move(temp,file);
                return true;
            } catch(Exception) {return false;}
        }
        public bool EraseSaved() {
            try {
                if(file!=null) {
                    if(File.Exists(file)) File.Delete(file);
                    if(File.Exists(file+".tmp")) File.Delete(file+".tmp");
                }
                Broken=false;return true;
            } catch(Exception) {return false;}
        }
        public void Forget(Dialogue d) {
            drafts.Remove(d);Items.Remove(d);d.Draft="";
            if(Current==d) Current=new Dialogue();
        }
    }
}
