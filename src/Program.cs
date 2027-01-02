using System;
using System.IO;
using System.Threading;
using System.Windows;
using System.Reflection;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;

[assembly: AssemblyTitle("Atleyra")]
[assembly: AssemblyDescription("Atleyra от Melotte · Чат с Айлби и виджеты для Windows")]
[assembly: AssemblyCompany("fxfd24")]
[assembly: AssemblyCopyright("© 2026 fxfd24 · Melotte")]
// Updaters shipped before 2.3 verify the original product and file names.
#if ORBIT_PACKAGE
[assembly: AssemblyProduct("Orbit")]
#else
[assembly: AssemblyProduct("Atleyra")]
#endif

namespace Orbit {
    static class Program {
        [STAThread] static int Main(string[] args) {
            var check=Array.IndexOf(args,"--check")>=0;
            try {
                var app=new Application {ShutdownMode=ShutdownMode.OnMainWindowClose};
                if (check) {
#if VISION_PREVIEW && ATLEYRA_PREVIEW
                    if(Array.IndexOf(args,"--local-vision")>=0) {VisionPreviewCheck.Run();return 0;}
#endif
                    var test=new Island(true,false);
                    test.Check();
#if GALLERY
                    test.Gallery();
#endif
                    return 0;
                }
                bool created;
                using (var single=new Mutex(true,@"Local\Orbit.Island.App.1"+Distribution.Instance,out created))
                using (var signal=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\Orbit.Island.Reopen.1"+Distribution.Instance)) {
                    bool background=Array.IndexOf(args,"--tray")>=0;
                    if (!created) {if(!background) signal.Set();return 0;}
                    var window=new Island(false,background);
                    var callback=ThreadPool.RegisterWaitForSingleObject(signal,delegate {
                        if (!app.Dispatcher.HasShutdownStarted) app.Dispatcher.BeginInvoke(new Action(window.BringBack));
                    },null,Timeout.Infinite,false);
                    try {return app.Run(window);}
                    finally {callback.Unregister(null);single.ReleaseMutex();}
                }
            } catch (Exception ex) {
                try {
                    string path=check?AppDomain.CurrentDomain.BaseDirectory:Path.GetDirectoryName(Preferences.PathName);
                    Directory.CreateDirectory(path);
                    File.WriteAllText(Path.Combine(path,check?"check.log":"error.log"),
                        check?ex.ToString():ex.GetType().Name+Environment.NewLine+ex.StackTrace);
                } catch (Exception) {}
                if (!check) MessageBox.Show("Не удалось запустить Atleyra. Подробности в %LocalAppData%\\"+Distribution.Folder+"\\error.log","Atleyra");
                return 1;
            }
        }
    }

    partial class Island {
        void Assert(bool ok,string message) {
            if (!ok) throw new InvalidOperationException(message);
        }
        void Snapshot(string name) {
            Settle();
            var size=new Size(stage.Width,stage.Height);
            root.Measure(size);
            root.Arrange(new Rect(size));
            root.UpdateLayout();
            var bmp=new RenderTargetBitmap((int)stage.Width*2,(int)stage.Height*2,192,192,PixelFormats.Pbgra32);
            bmp.Render(root);
            int w=(int)width.Value,h=(int)height.Value;
            var region=new Int32Rect((int)Math.Round(Canvas.GetLeft(surface)*2),(int)Math.Round(Canvas.GetTop(surface)*2),w*2,h*2);
            var enc=new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(new CroppedBitmap(bmp,region)));
            using (var file=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,name+".png"))) enc.Save(file);
        }
        public void Check() {
            testModelFiles=delegate(Model m) {return m.key=="Qwen3.5-4B" || m.key=="Qwen3.5-2B";};
            var test=new Counter(60);
            test.Toggle(2);test.Toggle(13);test.Toggle(16);
            Assert(test.Read(17)==48 && !test.FinishIfDue(64) && test.FinishIfDue(65) && !test.FinishIfDue(66),"Countdown");
            test.Toggle(99);Assert(test.Read(99)==60,"Restart");
            test.Adjust(-60);Assert(test.Length==60,"Minimum");
            Assert(Counter.Format(3599.8,true)=="1:00:00","Rounding");
            var spring=new Spring(42);spring.Target=330;spring.Step(.04,true);spring.Target=42;
            for (int i=0;i<80;i++) spring.Step(.016,true);
            Assert(spring.Value==42,"Spring reversal");
            Snapshot("compact");
            Assert(!clip.FillContains(new Point(0,0)) && clip.FillContains(new Point(30,20)),"Pill hit area");
            OpenPanel(Page.Time);
            volume.Value=.62;volume.Opacity=1;volume.IsEnabled=mute.IsEnabled=true;volumeNumber.Text="62%";
            Snapshot("timer");
            ToggleTime();SetMinutes(26,false);
            Assert(countdown.Running && countdown.Read(Now)>1558,"Extend");
            ResetTime();watch=true;TimeMode();ToggleTime();RecordLap();
            Assert(laps==1 && stopwatch.Running,"Lap");Snapshot("watch");
            ResetTime();watch=false;TimeMode();
            Switch(Page.Music);
            Snapshot("silent");
            track.Text="Дорога к перевалу";artist.Text="Полевая запись";album.Source=night;
            timeline.IsEnabled=true;timeline.Opacity=1;timeline.Value=.42;elapsed.Text="01:37";remaining.Text="03:52";
            Snapshot("player");
            CheckSoundHeader();
            Switch(Page.Files);Snapshot("shelf");
            AddFiles(new[]{@"C:\Фото\Горы.jpg",@"C:\Фото\горы.JPG",@"C:\Работа\Статья.docx"});
            Assert(shelf.Items.Count==2,"File duplicates");Snapshot("files");
            Switch(Page.Stats);
            Assert(ramValue.Text.Contains("%"),"Memory usage");
            Snapshot("stats");
            hotKey=true;MakeOptions();Switch(Page.Options);Snapshot("options");
            voiceKey=true;ShowVoiceKey();Switch(Page.Agent);
            Assert(LocalCommands.Minutes("поставь таймер на двадцать пять минут")==25,"Spoken timer");
            Assert(LocalCommands.Minutes("таймер на 20 минут")==20,"Numeric timer");
            Assert(LocalCommands.Minutes("таймер на 500 минут")==0,"Timer range");
            phraseBox.Text="Открой Telegram и отправь Роману «Привет, как дела?»";
            Plan(phraseBox.Text,false);
            Assert(!AgentReady && reviewPage.Visibility!=Visibility.Visible && flight==null && ai==null,"A missing model blocks a plan");
            prefs.Brain="Qwen3.5-4B";AssistantStatus(null);
            Snapshot("agent");CheckWindowPlan();
            Snapshot("draft");EditCommand();
            Assert(DesktopActions.Describe("запусти cmd.exe /c",IntPtr.Zero)==null,"No shell");
            ClosePanel();
            Banner("volume","","",1);Snapshot("volume");
            NoticeReceived("Пример","Личное сообщение","Текст",false);
            Assert(bannerBody.Text=="Новое уведомление" && bannerTitle.Text=="Пример","Privacy");
            Snapshot("notice");
            alarm=true;Banner("timer","Время вышло","Нажми, чтобы закрыть",0);
            DeviceChanged();Assert(bannerTitle.Text=="Время вышло","Alarm precedence");ClearAlarm();
            CheckRelease();CheckAgent();CheckOrbit2();
            File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"check.log"),
                "OK "+VersionLabel+" | timer, spring, shelf, privacy, alarm, commands, scoped window actions, model onboarding, disabled skills, signed releases, local chat, model search, weather, rotating hints, agent tour, adaptive player, masked preview, free placement, chat sizing, mascot gaze, embedded settings, WPF renders");
        }
    }
}
