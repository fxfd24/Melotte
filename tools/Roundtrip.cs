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
        public static string Source = Path.Combine(TestRoot,"Orbit-Setup.exe");
        public static bool Running;
        public static Assembly Image;
        static void Assert(bool value,string assertion) {if(!value)throw new Exception(assertion);Console.WriteLine("OK "+assertion);}
        [STAThread] static int Main() {
            try { Execute(); return 0; } catch(Exception ex) {Console.WriteLine(ex.ToString());return 1;}
        }
        static void Execute() {
            if (!TestRoot.EndsWith(@"\.checks\roundtrip\", StringComparison.OrdinalIgnoreCase)) throw new Exception("wrong test path");
            Directory.CreateDirectory(Temp);
            Image=Assembly.Load(File.ReadAllBytes(Source));
            Assert(Install.Exe.StartsWith(Root+@"\", StringComparison.OrdinalIgnoreCase),"disposable mock profile");
            Console.WriteLine(Root);
            var menu=Path.Combine(Folder("Programs"),"Orbit.lnk");
            var desktop=Path.Combine(Folder("DesktopDirectory"),"Orbit.lnk");
            var own=Path.Combine(Install.Folder,"Uninstall.exe");
            var foreign=Path.Combine(Install.Folder,"foreign.txt");
            var run=Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
            var release=File.ReadAllBytes(Path.Combine(TestRoot,"Orbit.exe"));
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
            File.WriteAllText(foreign, "preserve");
            run.SetValue("OrbitIsland","foreign-run-string");
            Install.Apply(false,false);
            Assert(Install.Installed && !Install.OnDesktop && !File.Exists(desktop) && File.Exists(menu),"update removing optional shortcut");
            Assert(release.SequenceEqual(File.ReadAllBytes(Install.Exe)) && setup.SequenceEqual(File.ReadAllBytes(own)),"replacement integrity");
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
            Assert(!Directory.EnumerateFiles(Root,"*",SearchOption.AllDirectories).Any(), "no remaining temporary profile files");
        }
    }
}
