using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
namespace Orbit {
    class Registry {
        public static Registry CurrentUser = new Registry();
        public Dictionary<string, Key> Keys = new Dictionary<string,Key>();
        public Key OpenSubKey(string path,bool write=false) { return Keys.ContainsKey(path)?Keys[path]:null; }
        public Key CreateSubKey(string path) { return OpenSubKey(path) ?? (Keys[path]=new Key()); }
        public void DeleteSubKey(string path,bool throwOnMissing) { Keys.Remove(path); }
    }
    class Key : IDisposable {
        public Dictionary<string,object> Values = new Dictionary<string,object>();
        public object GetValue(string name) { return Values.ContainsKey(name)? Values[name] : null; }
        public void SetValue(string name,object value){ Values[name]=value; }
        public void DeleteValue(string name,bool must){ Values.Remove(name); }
        public void Dispose(){}
    }
    static class Fixture {
        static readonly string TestRoot = AppDomain.CurrentDomain.BaseDirectory;
        public static string Gate = @"Local\Orbit.Roundtrip." + Guid.NewGuid().ToString("N");
        public static string Root = Path.Combine(TestRoot,"run-" + Guid.NewGuid().ToString("N"));
        public static string Folder(string name) { return Path.Combine(Root,name); }
        public static string Temp = Folder("temp");
        public static string Source = Path.Combine(TestRoot,"Atleyra-Setup.exe");
        public static bool Running;
        public static Assembly Image;
        static void Assert(bool value,string assertion) {if(!value)throw new Exception(assertion);Console.WriteLine("OK "+assertion);}
        [STAThread] static int Main(string[] args) {
            if(args.Length>1) throw new ArgumentException("Expected a single previous release path.");
            try { Execute(args.Length==1?args[0]:null); return 0; } catch(Exception ex) {Console.WriteLine(ex.ToString());return 1;}
        }
        static void Upgrade(string previous) {
            var synthetic=previous=="--legacy";
            bool legacy=synthetic || !File.Exists(Path.Combine(previous,"Atleyra.exe"));
            var product=legacy?"Orbit":"Atleyra";
            var old=synthetic?TestRoot:previous;
            var oldExe=Path.Combine(old,product+".exe");
            var oldSetup=Path.Combine(old,product+"-Setup.exe");
            var before=System.Diagnostics.FileVersionInfo.GetVersionInfo(oldExe).ProductVersion;
            Assert(before==System.Diagnostics.FileVersionInfo.GetVersionInfo(oldSetup).ProductVersion &&
                (synthetic || new Version(before)<new Version(Install.Version)),"previous paired images "+product+" "+before);
            var appFolder=Path.Combine(Folder("LocalApplicationData"),"Programs",legacy?"OrbitIsland":"Atleyra");
            Directory.CreateDirectory(appFolder);
            var target=Path.Combine(appFolder,product+".exe");
            var remover=Path.Combine(appFolder,"Uninstall.exe");
            var prefs=Path.Combine(Folder("LocalApplicationData"),"OrbitIsland","preferences.xml");
            Directory.CreateDirectory(Path.GetDirectoryName(prefs));
            File.WriteAllText(prefs,"<Preferences><ChatZoom>120</ChatZoom><LearnSkills>false</LearnSkills></Preferences>");
            var saved=File.ReadAllBytes(prefs);
            File.Copy(oldExe,target);File.Copy(oldSetup,remover);
            var apps=Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\OrbitIsland");
            apps.SetValue("DisplayName",product);apps.SetValue("DisplayVersion",before);
            apps.SetValue("InstallLocation",appFolder);apps.SetValue("UninstallString","\""+remover+"\" --remove");
            var run=Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
            var start="\""+target+"\" --tray";
            run.SetValue("OrbitIsland",start);
            Assert(Install.Installed && Install.Exe==target && Install.LegacyLocation==legacy,"recognized original location");
            var menu=Path.Combine(Folder("Programs"),"Atleyra.lnk");
            var desktop=Path.Combine(Folder("DesktopDirectory"),"Atleyra.lnk");
            var oldMenu=Path.Combine(Folder("Programs"),product+".lnk");
            var oldDesktop=Path.Combine(Folder("DesktopDirectory"),product+".lnk");
            foreach(var path in new[]{oldMenu,oldDesktop}) {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                Install.Link(path,true);
            }
            Assert(Install.OnDesktop,"previous desktop choice detected");
            if(legacy) {
                File.WriteAllText(desktop,"foreign");
                bool blocked=false;
                try { Install.Apply(false,true); } catch(IOException) { blocked=true; }
                Assert(blocked && File.ReadAllText(desktop)=="foreign" && File.Exists(oldMenu) &&
                    File.Exists(oldDesktop) && !File.Exists(menu) && File.ReadAllBytes(target).SequenceEqual(File.ReadAllBytes(oldExe)),
                    "upgrade conflict rolls back the files and both old links");
                File.Delete(desktop);
                Source=Path.Combine(TestRoot,"Orbit-Setup.exe");
                Image=Assembly.Load(File.ReadAllBytes(Source));
            }
            Install.Apply(false,Install.OnDesktop);
            Assert((string)apps.GetValue("DisplayName")=="Atleyra" && (string)apps.GetValue("DisplayVersion")==Install.Version,"updated Windows registration");
            Assert(Install.OnDesktop && File.Exists(menu) && File.Exists(desktop) &&
                (!legacy || !File.Exists(oldMenu) && !File.Exists(oldDesktop)), "shortcuts migrated once");
            Assert(File.ReadAllBytes(target).SequenceEqual(File.ReadAllBytes(Path.Combine(TestRoot,"Atleyra.exe"))),"canonical payload delivered");
            Assert((string)run.GetValue("OrbitIsland")==start && File.ReadAllBytes(prefs).SequenceEqual(saved),"startup and profile retained");
            Source=Path.Combine(TestRoot,"Atleyra-Setup.exe");
            Image=Assembly.Load(File.ReadAllBytes(Source));
            if(legacy) File.WriteAllText(oldDesktop,"foreign");
            Install.Apply(false,false);
            Assert(!File.Exists(desktop) && (!legacy || File.ReadAllText(oldDesktop)=="foreign"),"next native update retains unrelated links");
            Running=true;
            Install.Apply(true,false);
            Assert(!Install.Installed && !File.Exists(menu) && !File.Exists(target) && !File.Exists(remover)
                && run.GetValue("OrbitIsland")==null && File.ReadAllBytes(prefs).SequenceEqual(saved)
                && (!legacy || File.ReadAllText(oldDesktop)=="foreign"),"uninstall keeps user data and foreign links");
        }
        static void Execute(string previous) {
            if (!TestRoot.EndsWith(@"\.checks\roundtrip\", StringComparison.OrdinalIgnoreCase)) throw new Exception("wrong test path");
            Directory.CreateDirectory(Temp);
            Image=Assembly.Load(File.ReadAllBytes(Source));
            // Run this path in a separate process, before the installer resolves its fixed paths.
            if (previous != null) { Upgrade(previous); return; }
            Assert(!Install.LegacyLocation && Install.Exe==Path.Combine(Folder("LocalApplicationData"),"Programs","Atleyra","Atleyra.exe"), "fresh Atleyra location");
            Assert(Install.Exe.StartsWith(Root+@"\", StringComparison.OrdinalIgnoreCase),"disposable mock profile");
            Console.WriteLine(Root);
            var menu=Path.Combine(Folder("Programs"),"Atleyra.lnk");
            var desktop=Path.Combine(Folder("DesktopDirectory"),"Atleyra.lnk");
            var own=Path.Combine(Install.Folder,"Uninstall.exe");
            var foreign=Path.Combine(Install.Folder,"foreign.txt");
            var run=Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
            var release=File.ReadAllBytes(Path.Combine(TestRoot,"Atleyra.exe"));
            var setup=File.ReadAllBytes(Source);
            using(var gate=new Mutex(false,Gate)){
                bool refused=false;
                try { Install.Apply(false,true); } catch(InvalidOperationException ex) {refused=ex.Message==Install.CloseFirst;}
                Assert(refused && !Install.Installed, "running application gate");
            }
            Install.Apply(false,true);
            Assert(Install.Installed && File.Exists(Install.Exe) && File.Exists(own),"fresh install");
            Assert(release.SequenceEqual(File.ReadAllBytes(Install.Exe)) && setup.SequenceEqual(File.ReadAllBytes(own)),"release images byte-for-byte");
            Assert(File.Exists(menu) && File.Exists(desktop) && Install.OnDesktop,"real shell links in temporary profile");
            Assert(run.GetValue("OrbitIsland")==null,"no startup registration");
            Assert(Install.ReadStartup()==false && Install.SetStartup(true) &&
                (string)run.GetValue("OrbitIsland")=="\""+Install.Exe+"\" --tray","explicit login choice uses installed path");
            Assert(Install.SetStartup(false) && Install.ReadStartup()==false,"login opt-out");
            var directory=Path.Combine(Folder("LocalApplicationData"),"OrbitIsland");
            Directory.CreateDirectory(directory);
            var prefs=Path.Combine(directory,"preferences.xml");
            const string selected="<Preferences><Brain>Qwen3.5-4B</Brain><Scale>0</Scale><ChatZoom>120</ChatZoom><LearnSkills>false</LearnSkills><Floating>true</Floating><FloatY>0.72</FloatY></Preferences>";
            File.WriteAllText(prefs,selected);
            File.WriteAllText(foreign, "preserve");
            run.SetValue("OrbitIsland","foreign-run-string");
            Assert(Install.ReadStartup()==null && !Install.SetStartup(true) && !Install.SetStartup(false),"respect another registration");
            Install.Apply(false,false);
            Assert(Install.Installed && !Install.OnDesktop && !File.Exists(desktop) && File.Exists(menu),"update removing optional shortcut");
            Assert(release.SequenceEqual(File.ReadAllBytes(Install.Exe)) && setup.SequenceEqual(File.ReadAllBytes(own)),"replacement integrity");
            Assert(File.ReadAllText(prefs)==selected && (string)Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Uninstall\OrbitIsland").GetValue("DisplayVersion")==Install.Version,
                "profile preserved and installed version advanced");
            File.WriteAllText(desktop,"preserve");
            bool threw=false;
            try { Install.Apply(false,true); } catch (IOException) {threw=true;}
            Assert(threw && File.ReadAllText(desktop)=="preserve" && Install.Installed && release.SequenceEqual(File.ReadAllBytes(Install.Exe)), "rollback on occupied shortcut");
            Running=true;
            Install.Apply(true,false);
            Running=false;
            Assert(!Install.Installed && !File.Exists(Install.Exe) && !File.Exists(own) && !File.Exists(menu), "uninstall");
            Assert(File.ReadAllText(desktop)=="preserve" && File.ReadAllText(foreign)=="preserve" && (string)run.GetValue("OrbitIsland")=="foreign-run-string", "foreign files and startup preserved");
            File.Delete(desktop);
            File.Delete(foreign);
            Install.Apply(false,false);
            run.SetValue("OrbitIsland","\""+Install.Exe+"\" --tray");
            Install.Apply(true,false);
            Assert(!Install.Installed && !Directory.Exists(Install.Folder) && run.GetValue("OrbitIsland")==null, "empty folder and owned startup removed");
            Assert(File.ReadAllText(prefs)==selected,"preferences survive rollback and removal");
            File.Delete(prefs);
            Assert(!Directory.EnumerateFiles(Root,"*",SearchOption.AllDirectories).Any(), "no remaining temporary profile files");
        }
    }
}
