using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;
using System.Diagnostics;
using System.Threading;

namespace Orbit {
    sealed class DeskPlace {
        public string kind {get;set;}
        public string value {get;set;}
        public long handle {get;set;}
        public uint pid {get;set;}
        public long started {get;set;}
        internal static bool Link(string text) {
            Uri url;
            return DeskBook.Text(text,1024) && !text.Contains("\\") && text.StartsWith("https://",StringComparison.OrdinalIgnoreCase)
                && Uri.TryCreate(text,UriKind.Absolute,out url) && url.Scheme=="https" && url.IsDefaultPort
                && url.UserInfo=="" && !url.IsLoopback && url.HostNameType==UriHostNameType.Dns && url.IdnHost.Contains(".");
        }
        internal static bool Folder(string value) {
            if(!DeskBook.Text(value,248) || value.Length<3 || value[1]!=':' || value[2]!='\\' ||
                value.IndexOf(':',2)>=0 || value.IndexOfAny(new[]{'"','/','<','>','|','?','*'})>=0) return false;
            try {return Path.GetFullPath(value)==value && new DriveInfo(Path.GetPathRoot(value)).DriveType==DriveType.Fixed;}
            catch(Exception) {return false;}
        }
        internal bool Safe {
            get {
                if(kind=="window") return handle>0 && pid>0 && started>0 && DeskBook.Text(value,105);
                if(kind=="link") return Link(value);
                if(kind=="folder") return Folder(value);
                return false;
            }
        }
        internal string Label {
            get {
                if(kind=="link") return new Uri(value).IdnHost;
                if(kind=="folder") return new DirectoryInfo(value).Name;
                return value;
            }
        }
        internal string Icon {get{return kind=="link"?"arrow":kind=="folder"?"folder":"pc";}}
        internal bool Open() {
            try {
                if(!Safe) return false;
                if(kind=="window") return DesktopActions.ResumeWindow(this);
                if(kind=="folder") {
                    if(!Directory.Exists(value) || (File.GetAttributes(value)&FileAttributes.ReparsePoint)!=0) return false;
                    using(var process=Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),
                        "\""+value+"\""){UseShellExecute=false})) return process!=null;
                }
                using(var process=Process.Start(new ProcessStartInfo(new Uri(value).AbsoluteUri){UseShellExecute=true})) return true;
            } catch(Exception) {return false;}
        }
    }
    sealed class DeskTask {
        public string name {get;set;}
        public List<DeskPlace> places {get;set;}
        public long due {get;set;}
        public bool announced {get;set;}
        public DeskTask() {places=new List<DeskPlace>();}
        internal bool Safe {
            get {return DeskBook.Text(name,58) && places!=null && places.Count<=6 && places.All(p=>p!=null && p.Safe)
                && due>=0 && due<DateTime.MaxValue.AddDays(-2).Ticks;}
        }
        internal bool Due(DateTime utc) {return due>0 && due<=utc.Ticks;}
        internal void Schedule(DateTime utc,int minutes) {
            if(minutes<0 || minutes>10080) throw new ArgumentOutOfRangeException();
            due=minutes==0?0:utc.AddMinutes(minutes).Ticks;announced=false;
        }
        internal string Time(DateTime utc) {
            if(due==0) return "Без напоминания";
            if(Due(utc)) return "Пора вернуться";
            var local=new DateTime(due,DateTimeKind.Utc).ToLocalTime();
            return local.Date==utc.ToLocalTime().Date?local.ToString("HH:mm"):local.ToString("dd.MM  HH:mm");
        }
        internal bool Add(DeskPlace place) {
            if(place==null || !place.Safe || places.Count>=6 ||
                places.Any(p=>p.kind==place.kind && p.value==place.value && p.handle==place.handle)) return false;
            places.Add(place);return true;
        }
    }
    sealed class GardenGoal {
        public string name {get;set;}
        public int target {get;set;}
        public List<long> days {get;set;}
        public GardenGoal() {days=new List<long>();}
        internal bool Safe {
            get {return DeskBook.Text(name,48) && target>=1 && target<=60 && days!=null && days.Count<=target &&
                days.All(x=>x>0 && x<DateTime.MaxValue.Ticks && x%TimeSpan.TicksPerDay==0) && days.Distinct().Count()==days.Count;}
        }
        internal bool Checked(DateTime local) {return days.Contains(local.Date.Ticks);}
        internal bool Toggle(DateTime local) {
            if(Checked(local)) return days.Remove(local.Date.Ticks);
            if(days.Count==target) return false;
            days.Add(local.Date.Ticks);return true;
        }
    }
    sealed class DeskBook {
        public int schema {get;set;}
        public List<DeskTask> tasks {get;set;}
        public List<GardenGoal> goals {get;set;}
        internal bool Broken {get;private set;}
        internal static string PathName {get{return Path.Combine(Path.GetDirectoryName(Preferences.PathName),"desk.dat");}}
        public DeskBook() {schema=1;tasks=new List<DeskTask>();goals=new List<GardenGoal>();}
        internal static bool Text(string s,int max) {
            return !String.IsNullOrWhiteSpace(s) && s.Length<=max && s==s.Trim() && !s.Any(c=>Char.IsControl(c) ||
                Char.GetUnicodeCategory(c)==System.Globalization.UnicodeCategory.Format);
        }
        internal bool Safe {
            get {return schema==1 && tasks!=null && tasks.Count<=6 && tasks.All(t=>t!=null && t.Safe) &&
                goals!=null && goals.Count<=4 && goals.All(g=>g!=null && g.Safe);}
        }
        static JavaScriptSerializer Json() {return new JavaScriptSerializer {MaxJsonLength=131072,RecursionLimit=10};}
        internal static DeskBook Load(string path) {
            try {
                var info=new FileInfo(path);
                if(!info.Exists) return new DeskBook();
                if(info.Length>270000) throw new InvalidDataException();
                byte[] bytes=ProtectedData.Unprotect(File.ReadAllBytes(path),null,DataProtectionScope.CurrentUser);
                var book=Json().Deserialize<DeskBook>(Encoding.UTF8.GetString(bytes));
                if(book==null || !book.Safe) throw new InvalidDataException();
                return book;
            } catch(Exception) {return new DeskBook {Broken=true};}
        }
        internal bool Save(string path) {
            if(Broken || !Safe) return false;
            string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            bool owns=false;
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                var encrypted=ProtectedData.Protect(Encoding.UTF8.GetBytes(Json().Serialize(this)),null,DataProtectionScope.CurrentUser);
                using(var stream=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {
                    owns=true;stream.Write(encrypted,0,encrypted.Length);stream.Flush(true);
                }
                if(File.Exists(path)) File.Replace(tmp,path,null);else File.Move(tmp,path);
                owns=false;return true;
            } catch(Exception) {return false;}
            finally {if(owns) try{File.Delete(tmp);} catch(IOException){}catch(UnauthorizedAccessException){}}
        }
    }
    internal static partial class DesktopActions {
        internal static DeskPlace[] OpenDesks() {
            var items=new List<DeskPlace>();
            EnumWindows(delegate(IntPtr window,IntPtr unused) {
                var info=Inspect(window);
                if(info!=null && Usable(info.App) && !Cloaked(window))
                    items.Add(new DeskPlace{kind="window",value=info.App,handle=window.ToInt64(),pid=info.ProcessId,started=info.Started});
                return items.Count<48;
            },IntPtr.Zero);
            return items.ToArray();
        }
        internal static bool ResumeWindow(DeskPlace place) {
            // Persist identity only, never an executable or a command line.
            if(place==null || place.kind!="window" || !place.Safe) return false;
            var app=new DeskApp {Name=place.value,Process=place.value,Window=new IntPtr(place.handle),Pid=place.pid,Started=place.started};
            return Restore(app,CancellationToken.None);
        }
    }
}
