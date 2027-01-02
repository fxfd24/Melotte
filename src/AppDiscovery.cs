using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Orbit {
    internal static partial class DesktopActions {
        static readonly Regex Restricted=new Regex(@"(?:^|[\s._\\!-])(?:cmd|conhost|powershell\w*|pwsh|terminal|windowsterminal|bash|sh|wsl|python\w*|node|wt|regedit|mmc|mstsc|runas|explorer|rundll32|taskmgr|mshta|cscript|wscript|msiexec|regsvr32|credential|password|keepass\w*|1password|bitwarden|терминал|пароли|удал[а-я]*|unins\w*|install\w*|setup|cleanup|repair|update\w*|orbit\w*|atleyra\w*|melotte\w*|aylbi\w*)(?:$|[\s._\\!-])",RegexOptions.IgnoreCase);
        static bool Usable(string label) {
            return !String.IsNullOrWhiteSpace(label) && label.Length<=105 && !Restricted.IsMatch(label)
                && !Regex.IsMatch(label,@"[\p{Cf}\p{Cc}]");
        }
        // Search ranking is language-based. No app is selected by a keyword or a rules table.
        static string Latin(string value) {
            const string letters="абвгдежзийклмнопрстуфхцчшщъыьэюя";
            string[] roman={"a","b","v","g","d","e","zh","z","i","i","k","l","m","n","o","p","r","s","t","u","f","h","ts","ch","sh","sh","","y","","e","yu","ya"};
            var s=new StringBuilder();
            foreach(char c in Mini.Clean(value)) {
                int i=letters.IndexOf(c);
                s.Append(i<0?c.ToString():roman[i]);
            }
            return s.ToString();
        }
        // A spelling correction can rank an installed application for review.
        // Never use a fuzzy match for a contact, title, payload or permission.
        static bool OneTypo(string a,string b) {
            if(Math.Min(a.Length,b.Length)<6 || Math.Abs(a.Length-b.Length)>1) return false;
            if(a.Length>b.Length) return OneTypo(b,a);
            int k=0;
            while(k<a.Length && a[k]==b[k]) k++;
            if(k==a.Length) return true;
            if(a.Length!=b.Length) return a.Substring(k)==b.Substring(k+1);
            if(a.Substring(k+1)==b.Substring(k+1)) return true;
            return k+1<a.Length && a[k]==b[k+1] && a[k+1]==b[k] && a.Substring(k+2)==b.Substring(k+2);
        }
        // Short names can be initials or a contraction of the first word.
        // Tied expansions stay tied. This never selects a process or a chat.
        static int Abbreviation(string app,string query) {
            if(query.Length<2 || query.Length>4 || query.Any(c=>c<'a' || c>'z') || app[0]!=query[0]) return 0;
            string[] words=app.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
            if(words.Length>=query.Length && String.Concat(words.Take(query.Length).Select(w=>w[0]))==query) return 80;
            string word=words[0];
            if(word==query) return 90;
            if(word.Length<query.Length || word.Length>36) return 0;
            int k=1;
            for(int i=1;i<word.Length && k<query.Length;i++)
                if(word[i]==query[k]) k++;
            return k==query.Length?40:0;
        }
        internal static int AppScore(string label,string instruction) {
            string app=Latin(label),query=Latin(instruction);
            if(app.Length<2 || query.Length==0) return 0;
            if(app==query) return 10000;
            var exact=AgentPlan.Score(app,query);
            if(exact>0) return 1000+exact;
            int abbreviation=Abbreviation(app,query);
            if(abbreviation!=0) return abbreviation;
            foreach(string word in app.Split(' ').Where(s=>s.Length>=6))
                foreach(string token in query.Split(' ').Where(s=>s.Length>=6)) {
                    if(OneTypo(word,token)) return word.Length;
                    // In "в приложении …е", the ending belongs to the surrounding sentence.
                    if(token.Length>=7 && "eau".IndexOf(token[token.Length-1])>=0 &&
                        OneTypo(word,token.Substring(0,token.Length-1))) return word.Length;
                }
            return 0;
        }
        static DeskApp Bound(Plan p,IntPtr current) {
            return new DeskApp {Name=p.App,Window=p.Window,Pid=p.ProcessId,Started=p.Started,Process=p.App,Current=p.Window==current};
        }
        static void ReadPackages(List<DeskApp> apps,CancellationToken cancel) {
            object shell=null,root=null,items=null;
            try {
                shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
                root=((dynamic)shell).NameSpace("shell:AppsFolder");
                items=((dynamic)root).Items();
                int count=Math.Min((int)((dynamic)items).Count,800);
                for(int i=0;i<count;i++) {
                    cancel.ThrowIfCancellationRequested();
                    object item=null;
                    try {
                        item=((dynamic)items).Item(i);
                        string id=((dynamic)item).Path;
                        if(String.IsNullOrWhiteSpace(id) || id.Length>210 || Restricted.IsMatch(id) ||
                            !Regex.IsMatch(id,@"\A[\w.-]+_[a-z0-9]{13}![\w.-]+\z",RegexOptions.IgnoreCase)) continue;
                        string name=((dynamic)item).Name;
                        if(Usable(name)) apps.Add(new DeskApp {Name=name,Package=id});
                    } catch(COMException) {} finally {ReleaseObject(item);}
                }
            } catch(OperationCanceledException){throw;} catch(Exception) {}
            finally {ReleaseObject(items);ReleaseObject(root);ReleaseObject(shell);}
        }
        static void ReleaseObject(object item) {
            if(item!=null && Marshal.IsComObject(item)) Marshal.ReleaseComObject(item);
        }
        public static DeskApp[] Discover(string goal,IntPtr current,CancellationToken cancel) {
            cancel.ThrowIfCancellationRequested();
            var playback=PlaybackGoal.Read(goal);
            var intent=new TaskText(goal);
            bool foreground=playback!=null && playback.UseForeground || PictureRequest.UseFront(intent);
            // Deictic requests must not be sent to a different application.
            if(intent.Fields!=null || intent.RequestedTab!="" || foreground && !PictureRequest.NamedHost(intent)) {
                var focus=Inspect(current,true);
                return focus!=null && Usable(focus.App) && !Cloaked(current)?
                    new[]{Bound(focus,current)}:new DeskApp[0];
            }
            var apps=RunningWindows(current,cancel);
            bool ambiguous;
            var named=NamedWindow(intent,apps,out ambiguous);
            if(named!=null || ambiguous) return apps.ToArray();
            ReadPackages(apps,cancel);
            foreach(var folder in new[]{Environment.SpecialFolder.Programs,Environment.SpecialFolder.CommonPrograms}) {
                string root=Environment.GetFolderPath(folder);
                if(String.IsNullOrEmpty(root) || root.StartsWith(@"\\")) continue;
                foreach(string link in Links(root,null,5).Take(350)) {
                    cancel.ThrowIfCancellationRequested();
                    string label=Path.GetFileNameWithoutExtension(link);
                    if(!Usable(label)) continue;
                    string path=LinkTarget(link);
                    if(path==null || !Usable(Path.GetFileNameWithoutExtension(path)) || Restricted.IsMatch(path)) continue;
                    apps.Add(new DeskApp {Name=label,Path=path});
                }
            }
            foreach(string program in new[]{"notepad","calc"}) {
                string file=KnownApp(program);
                if(File.Exists(file)) apps.Add(new DeskApp {Name=program,Path=file});
            }
            // Resolve a package/shortcut to the running window by OS identity,
            // not by a possibly duplicated caption or a model-supplied path.
            PreferRunning(apps,cancel);
            string query=intent.ApplicationHint.Length==0?intent.Instruction:intent.ApplicationHint;
            return apps.OrderByDescending(a=>AppScore(a.Name,query)).ThenByDescending(a=>a.Current)
                .ThenByDescending(a=>a.Window!=IntPtr.Zero).ThenBy(a=>a.Name)
                .GroupBy(a=>a.Window==IntPtr.Zero?"launch:"+a.Name:"window:"+a.Window,StringComparer.OrdinalIgnoreCase)
                .Select(g=>g.First()).ToArray();
        }
        static void PreferRunning(List<DeskApp> apps,CancellationToken cancel) {
            var byPackage=new Dictionary<string,List<DeskApp>>(StringComparer.OrdinalIgnoreCase);
            var byFile=new Dictionary<string,List<DeskApp>>(StringComparer.OrdinalIgnoreCase);
            foreach(var item in apps.Where(a=>a.Window!=IntPtr.Zero)) {
                cancel.ThrowIfCancellationRequested();
                try {
                    using(var proc=Process.GetProcessById((int)item.Pid)) {
                        if(proc.StartTime.Ticks!=item.Started) continue;
                        var name=new StringBuilder(512);uint length=512;
                        if(GetApplicationUserModelId(proc.Handle,ref length,name)==0 && name.Length>0)
                            IndexApp(byPackage,name.ToString(),item);
                        var file=proc.MainModule.FileName;
                        if(!String.IsNullOrEmpty(file)) IndexApp(byFile,file,item);
                    }
                } catch(ArgumentException) {} catch(InvalidOperationException) {}
                catch(System.ComponentModel.Win32Exception) {} catch(NotSupportedException) {}
            }
            foreach(var launch in apps.Where(a=>a.Window==IntPtr.Zero)) {
                List<DeskApp> open;
                if(!(launch.Package!=null?byPackage:byFile).TryGetValue(launch.Package??launch.Path??"",out open)
                    || open.Count!=1) continue;
                var match=open[0];
                launch.Process=match.Process;launch.Started=match.Started;launch.Pid=match.Pid;
                launch.Window=match.Window;launch.Current=match.Current;
            }
        }
        static void IndexApp(Dictionary<string,List<DeskApp>> index,string name,DeskApp item) {
            List<DeskApp> list;
            if(!index.TryGetValue(name,out list)) index[name]=list=new List<DeskApp>();
            list.Add(item);
        }
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr window,int attribute,out int value,int size);
        static bool Cloaked(IntPtr window) {
            int value;
            return DwmGetWindowAttribute(window,14,out value,4)==0 && value!=0;
        }
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern int GetApplicationUserModelId(IntPtr handle,ref uint length,StringBuilder id);
        static bool Matches(DeskApp app,Plan p,uint opened) {
            if(p==null || !Usable(p.App) || Cloaked(p.Window)) return false;
            if(app.Window!=IntPtr.Zero) return p.Window==app.Window && p.ProcessId==app.Pid && p.Started==app.Started && p.App==app.Process;
            try {
                using(var process=Process.GetProcessById((int)p.ProcessId)) {
                    if(app.Package!=null) {
                        var id=new StringBuilder(512);uint length=512;
                        return GetApplicationUserModelId(process.Handle,ref length,id)==0 && id.ToString()==app.Package;
                    }
                    return String.Equals(process.MainModule.FileName,app.Path,StringComparison.OrdinalIgnoreCase);
                }
            } catch(Exception){return false;}
        }
        public static bool OurWindow(IntPtr window) {
            uint id;
            return GetWindowThreadProcessId(window,out id)!=0 && id==ownId;
        }
        static bool ApprovedFront(DeskApp app) {
            return GetForegroundWindow()==app.Window && !IsIconic(app.Window) && Matches(app,Inspect(app.Window,true),0);
        }
        public static bool Restore(DeskApp app,CancellationToken cancel) {
            cancel.ThrowIfCancellationRequested();
            if(ApprovedFront(app)) return true;
            if(!OurWindow(GetForegroundWindow()) || !Matches(app,Inspect(app.Window,true),0)) return false;
            if(IsIconic(app.Window)) ShowWindowAsync(app.Window,9);
            SetForegroundWindow(app.Window);
            for(int i=0;i<16;i++) {
                if(cancel.WaitHandle.WaitOne(35)) cancel.ThrowIfCancellationRequested();
                if(ApprovedFront(app)) return true;
            }
            return false;
        }
        public static void StartSelected(DeskApp app,CancellationToken cancel) {
            cancel.ThrowIfCancellationRequested();
            if(!Usable(app.Name)) throw new InvalidOperationException();
            if(app.Window!=IntPtr.Zero) {
                if(!Restore(app,cancel)) throw new InvalidDataException("Проверь, что выбрано нужное окно, и попробуй ещё раз.");
                return;
            }
            if(!OurWindow(GetForegroundWindow())) throw new InvalidDataException("Активное окно изменилось. Повтори команду.");
            uint pid=0;
            if(app.Package!=null) {
                var manager=(IAppActivation)new AppActivation();
                try {
                    cancel.ThrowIfCancellationRequested();
                    if(manager.ActivateApplication(app.Package,null,2,out pid)<0) throw new InvalidDataException("Windows не открыла приложение.");
                } finally {ReleaseObject(manager);}
            } else {
                if(app.Path==null || !File.Exists(app.Path) || Restricted.IsMatch(app.Path)) throw new InvalidDataException("Приложение недоступно.");
                cancel.ThrowIfCancellationRequested();
                using(var process=Process.Start(new ProcessStartInfo(app.Path) {UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(app.Path)}))
                    if(process!=null) pid=(uint)process.Id;
            }
            for(int i=0;i<100;i++) {
                if(cancel.WaitHandle.WaitOne(120)) cancel.ThrowIfCancellationRequested();
                var candidate=Inspect(GetForegroundWindow(),true);
                if(Matches(app,candidate,pid)) {
                    app.Window=candidate.Window;app.Started=candidate.Started;app.Pid=candidate.ProcessId;app.Process=candidate.App;
                    return;
                }
            }
            throw new InvalidDataException("Не получилось проверить открытое окно. Открой программу и повтори просьбу.");
        }
    }
}
