using System;
using System.IO;
using System.Xml.Serialization;
using System.Collections.Generic;
using Microsoft.Win32;

namespace Orbit {
    public sealed class Preferences {
        public int Minutes = 25;
        public int Accent;
        public int Tone,Wall;
        public string SceneCode;
        public string Controls=IslandLayout.Standard;
        public string PreviousLook;
        public string[] SavedLooks=new string[3];
        public int Scale;
        public int Monitor;
        public double Anchor = .5;
        public bool Bottom;
        // Coordinates in the remaining travel of the visible panel, not of its transparent HWND.
        // Old profiles keep their original dock until the user drags the island.
        public bool Floating;
        public double FloatX=.5,FloatY;
        public int ChatWidth=394,ChatHeight=604,ChatZoom=100;
        public void ValidateLayout() {
            if(!(FloatX>=0 && FloatX<=1 && FloatY>=0 && FloatY<=1)) {
                Floating=false;FloatX=.5;FloatY=0;
            }
            if(Floating) Bottom=FloatY>.5;
            if(ChatWidth<WindowMap.MinWidth || ChatWidth>WindowMap.MaxWidth) ChatWidth=394;
            if(ChatHeight<WindowMap.MinHeight || ChatHeight>WindowMap.MaxHeight) ChatHeight=604;
            if(ChatZoom<80 || ChatZoom>160 || ChatZoom%10!=0) ChatZoom=100;
        }
        public bool Hover;
        public bool Animate = true,AnimateOrbi = true;
        public bool FullScreen = true;
        public bool Greeting = true;
        public long LastTrayUtc;
        public bool Notices;
        public bool ShowVolume = true;
        public bool ShowTrack = true;
        public bool QuickMusic = true;
        public bool HoverTitle;
        public int MusicLook;
        public int CoverStyle;
        public bool KeepPaused;
        public int PlayerDwell = 1;
        public int TrackIntro = 1;
        public bool Private = true;
        public string Brain = "";
        // Retired preference. Older profiles can contain true. Never restore it.
        [XmlIgnore] public bool LearnSkills;
        public int Appearance;
        public bool SaveChats=true;
        public bool MetOrbi;
        public string WeatherCity="";
        public double Latitude,Longitude;
        public bool AutoUpdates = true;
        public bool AutoDownload;
        public string HoldDownload="";
        public string ToolKeys="-----";
        public string SkipVersion = "";
        public string LastNotice = "";
        public static string PathName {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),Distribution.Folder,"preferences.xml"); }
        }

        // Missing on the first run and unreadable on an existing installation
        // are different states. Never persist defaults over an unseen profile.
        internal bool ReadFailed {get;private set;}
        public static Preferences Load() {return Load(PathName);}
        public bool Save() {return Save(PathName);}

        // A scanner can briefly hold a share lock immediately after a rename.
        // Retry only Windows sharing/locking errors, never an invalid profile.
        internal static T ProfileFile<T>(Func<T> operation) {
            for(int attempt=0;;attempt++) {
                try {return operation();}
                catch(IOException ex) {
                    int error=ex.HResult&65535;
                    if((error!=32 && error!=33) || attempt>=2) throw;
                    System.Threading.Thread.Sleep(attempt==0?8:16);
                }
            }
        }
        internal static Preferences Load(string path) {
            try {
                using (var stream = ProfileFile(()=>File.OpenRead(path))) {
                    var p=(Preferences)new XmlSerializer(typeof(Preferences)).Deserialize(stream);
                    p.Minutes=Math.Max(1,Math.Min(180,p.Minutes));
                    if (p.Anchor<0 || p.Anchor>1 || double.IsNaN(p.Anchor)) p.Anchor=.5;
                    if (p.Scale<0 || p.Scale>=3) p.Scale=0;
                    p.ValidateLayout();
                    if(!Model.Neural(p.Brain)) p.Brain="";
                    if(!p.AutoUpdates) p.AutoDownload=false;
                    if(!Release.VersionNumber(p.HoldDownload)) p.HoldDownload="";
                    if(!Island.ValidKeys(p.ToolKeys)) p.ToolKeys="-----";
                    if (p.Appearance<0 || p.Appearance>2) p.Appearance=0;
                    if (p.MusicLook<0 || p.MusicLook>3) p.MusicLook=0;
                    if (p.CoverStyle<0 || p.CoverStyle>=3) p.CoverStyle=0;
                    if (p.PlayerDwell<0 || p.PlayerDwell>3) p.PlayerDwell=1;
                    if (p.TrackIntro<0 || p.TrackIntro>2) p.TrackIntro=1;
                    if(p.WeatherCity==null || p.WeatherCity.Length>116 || String.IsNullOrWhiteSpace(p.WeatherCity) ||
                        !(p.Latitude>=-90 && p.Latitude<=90 && p.Longitude>=-180 && p.Longitude<=180)) {
                        p.WeatherCity="";p.Latitude=p.Longitude=0;
                        if(p.Appearance==1) p.Appearance=0;
                    }
                    if (p.Accent<0 || p.Accent>=4) p.Accent=0;
                    if(p.Tone<0 || p.Tone>IslandLook.Palettes.Length-4) p.Tone=0;
                    if(p.Wall<0 || p.Wall>=IslandLook.Skies.Length) p.Wall=0;
                    if(ThemeRecipe.Parse(p.SceneCode)==null) p.SceneCode=null;
                    p.Controls=IslandLayout.Load(p.Controls).Code;
                    if(IslandLook.Read(p.PreviousLook)==null) p.PreviousLook=null;
                    if(p.SavedLooks==null || p.SavedLooks.Length!=3) p.SavedLooks=new string[3];
                    for(int i=0;i<p.SavedLooks.Length;i++) if(IslandLook.Read(p.SavedLooks[i])==null) p.SavedLooks[i]=null;
                    return p;
                }
            } catch(FileNotFoundException) {return new Preferences();}
              catch(DirectoryNotFoundException) {return new Preferences();}
              catch(Exception) {
                return new Preferences {ReadFailed=true,SaveChats=false,AutoUpdates=false,MetOrbi=true};
            }
        }

        internal bool Save(string path) {
            if(ReadFailed) return false;
            string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            bool created=false;
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                using (var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {
                    created=true;
                    new XmlSerializer(typeof(Preferences)).Serialize(stream,this);
                    stream.Flush(true);
                }
                bool replacing=File.Exists(path);
                ProfileFile(delegate {
                    if(replacing) File.Replace(temp,path,null);
                    else File.Move(temp,path);
                    return true;
                });
                created=false;
                return true;
            } catch(Exception) {return false;}
              finally {
                if(created) try {File.Delete(temp);} catch(IOException) {} catch(UnauthorizedAccessException) {}
            }
        }

        const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
        static string Launch { get { return "\""+System.Windows.Forms.Application.ExecutablePath+"\" --tray"; } }
        // null means this registration is unavailable or belongs to another copy.
        internal static bool? StartupState(object value,string expected) {
            if(value==null) return false;
            return String.Equals(value as string,expected,StringComparison.OrdinalIgnoreCase)?(bool?)true:null;
        }
        internal static bool? StartupRegistration {
            get {
                if(Distribution.Store || Distribution.Preview) return null;
                try {
                    using(var key=Registry.CurrentUser.OpenSubKey(RunKey))
                        return StartupState(key==null?null:key.GetValue("OrbitIsland",null,RegistryValueOptions.DoNotExpandEnvironmentNames),Launch);
                } catch(Exception) {return null;}
            }
        }
        public static bool SetAutoStart(bool on) {
            if(Distribution.Store || Distribution.Preview || on && Launch.Length>260) return false;
            try {
                using(var key=Registry.CurrentUser.CreateSubKey(RunKey)) {
                    var registered=StartupState(key.GetValue("OrbitIsland",null,RegistryValueOptions.DoNotExpandEnvironmentNames),Launch);
                    if(!registered.HasValue) return false;
                    if(registered==on) return true;
                    if(on) key.SetValue("OrbitIsland",Launch);
                    else key.DeleteValue("OrbitIsland",false);
                }
                return StartupRegistration==on;
            } catch(Exception) {return false;}
        }
    }

    // 'now' comes from a monotonic clock. Missed UI ticks never accumulate drift.
    sealed class Counter {
        public bool Running {get; private set;}
        public bool Finished {get; private set;}
        public double Length {get;private set;}
        public double Elapsed(double now) {return Math.Max(0, saved+(Running ? now-start : 0));}
        public double Read(double now) {return Length>0 ? Math.Max(0,Length-Elapsed(now)) : Elapsed(now);}
        public bool Active {get {return Running || saved>0 || Finished;}}
        double start, saved;

        public Counter(double length) {Reset(length);}
        public void Reset(double length) {
            start=saved=0; Length=length;
            Running=Finished=false;
        }
        public void Toggle(double now) {
            if (Running) {
                if (!FinishIfDue(now)) { saved=Elapsed(now); Running=false; }
            } else {
                if (Finished) Reset(Length);
                start=now; Running=true;
            }
        }
        public bool FinishIfDue(double now) {
            if (!Running || Length<=0 || Elapsed(now)<Length) return false;
            Running=false; saved=Length; Finished=true;
            return true;
        }
        public void Adjust(double delta) {
            Length=Math.Max(60,Math.Min(10800,Length+delta));
            if (Finished || (!Running && saved>=Length)) Reset(Length);
        }
        public static string Format(double value,bool roundUp) {
            int sec=(int)Math.Min(int.MaxValue,Math.Max(0,roundUp?Math.Ceiling(value):Math.Floor(value)));
            return (sec>=3600 ? (sec/3600).ToString()+":" : "")+((sec/60)%60).ToString("00")+":"+(sec%60).ToString("00");
        }
    }

    sealed class Spring {
        public double Value, Target, Velocity;
        public Spring(double value) {Value=Target=value;}
        public bool Step(double dt,bool animate) {
            // Closed form of a critically damped spring, preserving velocity on reversal.
            double err=Value-Target;
            if (!animate || (Math.Abs(err)<.05 && Math.Abs(Velocity)<1.0)) {
                Value=Target;Velocity=0;return false;
            }
            const double frequency=26;
            double f=Math.Exp(-frequency*dt), q=Velocity+frequency*err;
            Value=Target+(err+q*dt)*f;
            Velocity=(Velocity-frequency*q*dt)*f;
            return true;
        }
    }

    sealed class Shelf {
        public readonly List<string> Items = new List<string>();
        public int Add(string[] paths) {
            int added=0;
            foreach (string path in paths) {
                if (String.IsNullOrWhiteSpace(path) || Items.Exists(p=>String.Equals(p,path,StringComparison.OrdinalIgnoreCase))) continue;
                if (Items.Count>=30) break;
                Items.Insert(0,path); added++;
            }
            return added;
        }
    }
}
