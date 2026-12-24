using System;
using System.IO;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Linq;

namespace Orbit {
    internal sealed class Skill {
        public string Name {get;set;}
        public string Code {get;set;}
        public bool Enabled {get;set;}
        public bool Named {get;set;}
        public bool ByModel {get;set;}
        [ScriptIgnore] public string[] Steps {get{return Code.Split('|');}}
        [ScriptIgnore] public string Detail {get{return String.Join("   ·   ",Steps.Select(Label));}}
        [ScriptIgnore] public bool PC {get{return Code.Contains("open:");}}
        // A table preset can hold only two named enum values. It cannot address a file, sheet or cell.
        public static string TableCode(SheetJob task,Plot plot) {
            if(task==SheetJob.Fill || task==SheetJob.Number) plot=Plot.None;
            return "sheet:"+task+":"+plot;
        }
        public static bool TableStep(string code,out SheetJob task,out Plot plot) {
            task=SheetJob.Grades;plot=Plot.Auto;
            if(code==null || !code.StartsWith("sheet:",StringComparison.Ordinal) || code.Length>40) return false;
            var parts=code.Split(':');
            return parts.Length==3 && Enum.TryParse(parts[1],out task) && Enum.TryParse(parts[2],out plot) &&
                Enum.IsDefined(typeof(SheetJob),task) && Enum.IsDefined(typeof(Plot),plot) && TableCode(task,plot)==code;
        }
        public static string Label(string code) {
            switch(code) {
                case "open:notepad": return "Открыть Блокнот";
                case "open:calc": return "Открыть Калькулятор";
                case "open:explorer": return "Открыть Проводник";
                case "mute": return "Выключить звук";
                case "unmute": return "Включить звук";
            }
            if (code==null) return null;
            SheetJob task;Plot plot;
            if(TableStep(code,out task,out plot)) return "Таблицы   ·   "+SheetTeam.Names[(int)task]+
                (task==SheetJob.Number || task==SheetJob.Fill?"":"   ·   "+SheetTeam.ChartNames[(int)plot]);
            var m=Regex.Match(code,@"\A(timer|volume):(0|[1-9][0-9]{0,2})\z");
            if (!m.Success) return null;
            int value=Int32.Parse(m.Groups[2].Value);
            if(m.Groups[1].Value=="volume" && value<=100) return "Громкость "+value+"%";
            if(m.Groups[1].Value=="timer" && value<=180 && value>0) return "Таймер на "+value+" мин";
            return null;
        }
        public static string AppCommand(string id) {
            switch(id) {
                case "open:notepad": return "открой блокнот";
                case "open:calc": return "открой калькулятор";
                case "open:explorer": return "открой проводник";
                default: return null;
            }
        }
        public static string OpenedApp(string phrase) {
            switch(Mini.Clean(phrase)) {
                case "открой блокнот": case "запусти блокнот":return "open:notepad";
                case "открой калькулятор":case "запусти калькулятор":return "open:calc";
                case "открой проводник":case "запусти проводник":return "open:explorer";
                default:return null;
            }
        }
        public static bool Safe(string code) {
            if(String.IsNullOrEmpty(code) || code.Length>40) return false;
            var steps=code.Split('|');
            if(steps.Length>2 || steps.Any(step=>Label(step)==null)) return false;
            if(steps.Length==1) return true;
            if(steps.Any(step=>step.StartsWith("sheet:",StringComparison.Ordinal))) return false;
            return !steps[0].StartsWith("timer:") && !steps[1].StartsWith("open:") &&
                (steps[0].StartsWith("open:") || steps[1].StartsWith("timer:"));
        }
        public static string Title(string code) {
            SheetJob task;Plot plot;
            if(TableStep(code,out task,out plot)) {
                if(task==SheetJob.Number) return "Нумерация строк";
                if(task==SheetJob.Fill) return "Заполнение пропусков";
                string label=task==SheetJob.Percent?"Доля в процентах":SheetTeam.Names[(int)task];
                return label+new[]{" по строкам"," с диаграммой"," с линиями"," в объёме"," без графика"}[(int)plot];
            }
            var steps=code.Split('|');
            var last=steps.Last();
            string time=last.StartsWith("timer:")?" на "+last.Substring(6)+" минут":"";
            if (time.Length!=0 && steps[0].StartsWith("volume:")) return "Фокус"+time;
            switch(steps[0]) {
                case "open:notepad":return "Заметки"+time;
                case "open:explorer":return "Разбор файлов"+time;
                case "open:calc":return "Расчёты"+time;
                case "mute":return "Тишина"+time;
                case "unmute":return "Со звуком"+time;
            }
            return time.Length==0?Label(code):"Работа"+time;
        }
    }

    // Only the operation IDs above may enter this data structure. No raw phrases, addresses or paths.
    internal sealed class SkillBook {
        public sealed class Data {
            public List<Skill> Items {get;set;}
            public Dictionary<string,int> Counts {get;set;}
            public Data(){Items=new List<Skill>();Counts=new Dictionary<string,int>();}
        }
        readonly string file;
        Data data=new Data();
        string previous;
        double last;
        public bool Error {get;private set;}
        public SkillBook(string file) {
            this.file=file;
            if(file==null || !File.Exists(file)) return;
            try {
                if(new FileInfo(file).Length>262144) throw new InvalidDataException();
                var plain=ProtectedData.Unprotect(File.ReadAllBytes(file),null,DataProtectionScope.CurrentUser);
                var loaded=new JavaScriptSerializer().Deserialize<Data>(Encoding.UTF8.GetString(plain));
                if (loaded.Items.Count>40 || loaded.Counts.Count>256 || loaded.Items.Any(s=>!ValidName(s.Name) || !Skill.Safe(s.Code))
                    || loaded.Counts.Any(c=>!Skill.Safe(c.Key) || c.Value < -1 || c.Value>3)) throw new InvalidDataException();
                data=loaded;
            } catch(Exception) {Error=true;}
        }
        public List<Skill> Items {get{return data.Items;}}
        public int Patterns {get{return data.Counts.Count(p=>p.Value>0 && p.Value<3);}}
        public bool Save() {
            if(file==null) return true;
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                var plain=Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(data));
                File.WriteAllBytes(file+".tmp",ProtectedData.Protect(plain,null,DataProtectionScope.CurrentUser));
                if(File.Exists(file)) File.Replace(file+".tmp",file,null);
                else File.Move(file+".tmp",file);
                Error=false;
                return true;
            } catch(Exception) {Error=true;return false;}
        }
        public void BreakChain() {previous=null;}
        public void Clear() {
            data=new Data();BreakChain();
            if(file==null) return;
            try {File.Delete(file);File.Delete(file+".tmp");Error=false;} catch(Exception) {Save();}
        }
        public void Forget(Skill skill) {
            if(!Items.Remove(skill)) return;
            // Do not immediately relearn a deleted pattern.
            data.Counts[skill.Code]=-1;
            BreakChain();Save();
        }
        public Skill Lookup(string phrase) {
            string key=Regex.Replace(Mini.Clean(phrase),@"^(?:запусти |включи )?(?:навык |сценарий )","").Trim();
            return Items.FirstOrDefault(x=>x.Enabled && Mini.Clean(x.Name)==key);
        }
        public static bool ValidName(string name) {
            return name!=null && Regex.IsMatch(name,@"\A[а-яА-ЯёЁa-zA-Z0-9][а-яА-ЯёЁa-zA-Z0-9 %\-]{1,39}\z");
        }
        public bool Name(Skill skill,string title,bool generated) {
            if (title==null || !Items.Contains(skill) || generated && skill.Named) return false;
            title=Regex.Replace(title.Trim(),@" +"," ");
            if(!ValidName(title) || generated && (!title.Contains(" ") || !Regex.IsMatch(title,@"[А-Яа-яЁё]"))
                || Items.Any(s=>s!=skill && Mini.Clean(s.Name)==Mini.Clean(title))) return false;
            skill.Name=title;skill.Named=!generated;skill.ByModel=generated;
            return Save();
        }
        bool Count(string code) {
            if(!Skill.Safe(code) || Items.Any(s=>s.Code==code)) return false;
            int seen;
            if(!data.Counts.TryGetValue(code,out seen) && data.Counts.Count>=256) {
                string drop=data.Counts.FirstOrDefault(p=>p.Value==1 || p.Value==2).Key;
                if(drop==null) return false;
                data.Counts.Remove(drop);
            }
            if(seen<0) return false;
            data.Counts[code]=Math.Min(3,seen+1);
            return seen>=2;
        }
        public Skill Observe(string step,double now) {
            if (Error || Skill.Label(step)==null) {BreakChain();return null;}
            string pair=previous!=null && now>=last && now-last<=120?previous+"|"+step:null;
            previous=step;last=now;
            bool sequence=Count(pair);
            bool single=Count(step);
            // Give an already repeated pair priority over the first action in that pair.
            if(single && data.Counts.Any(p=>p.Value>=2 && p.Key.StartsWith(step+"|",StringComparison.Ordinal))) single=false;
            if(single && data.Items.Any(s=>s.Code.EndsWith("|"+step,StringComparison.Ordinal))) single=false;
            if((!sequence && !single) || Items.Count>=40) {Save();return null;}
            string code=sequence?pair:step;
            string name=Skill.Title(code);
            string unique=name;
            int n=2;
            while (Items.Any(s=>Mini.Clean(s.Name)==Mini.Clean(unique))) unique=name+" "+n++;
            var created=new Skill {Name=unique,Code=code,Enabled=true};
            Items.Insert(0,created);
            if(!Save()) {Items.Remove(created);return null;}
            return created;
        }
    }
}
