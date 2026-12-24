using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Orbit {
    partial class Island {
        static BitmapSource RenderCenter(Center view,Section section,int scale) {
            view.Page(section,false);
            var visual=view.shell;
            var size=new Size(890,656);
            visual.Measure(size);visual.Arrange(new Rect(size));visual.UpdateLayout();
            var img=new RenderTargetBitmap(890*scale,656*scale,96*scale,96*scale,PixelFormats.Pbgra32);
            img.Render(visual);img.Freeze();return img;
        }
        void CheckRelease() {
            Assert(Release.VersionNumber(ReleaseInfo.Version) && new Version(ReleaseInfo.Version+".0")==typeof(Release).Assembly.GetName().Version,"Assembly version");
            Assert(Release.IsNewer("1.10.0","1.9.9") && !Release.IsNewer("1.1.0-beta","1.0.0") && !Release.IsNewer("1.0.0","1.1.0") &&
                !Release.IsNewer("1.2.3/./test","1.1.0") && !Release.IsNewer("1.01.2","1.0.0") && !Release.IsNewer("1.0.0","1.0.0"),"Stable version ordering");
            var news=News.Installed;
            news.Validate(ReleaseInfo.Version);
            Assert(Transfer.Trusted(new Uri(Release.Latest),false) && !Transfer.Trusted(new Uri("http://github.com/x"),false) &&
                !Transfer.Trusted(new Uri("https://github.com.evil.test/x"),false) && !Transfer.Trusted(new Uri("https://huggingface.co/x"),false),"Update endpoints");
            using(var key=new RSACng(3072)) {
                var j=new JavaScriptSerializer();
                var package=new Package {sha256=new string('a',64),size=2000};
                var data=Encoding.UTF8.GetBytes(j.Serialize(new Release{notes=news,schema=1,repository=Release.Repo,installer=package,portable=package,art=package}));
                var sig=key.SignData(data,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
                var publicKey=key.ToXmlString(false);
                Func<string> wrap=()=>j.Serialize(new {payload=Convert.ToBase64String(data),signature=Convert.ToBase64String(sig)});
                Assert(Release.ReadSigned(wrap(),publicKey).Number==news.version,"Signed notes");
                data[1]^=1;bool rejected=false;
                try {Release.ReadSigned(wrap(),publicKey);} catch(CryptographicException) {rejected=true;}
                Assert(rejected,"Reject changed release");
            }
        }
        void CheckWindowPlan() {
            Assert(checking,"Window tests require offline mode");
            string task=phraseBox.Text;
            var app=new DeskApp {Name="Telegram Desktop"};
            var view=new Scene {App=app,Title="Роман"};
            var button=new ControlView {Enabled=true,Clickable=true,Name="Отправить",Kind="Кнопка",Key="1"};
            view.Controls.Add(button);
            view.Controls.Add(new ControlView {Selected=true,Name="Роман",Kind="Элемент списка",Key="2"});
            view.Controls.Add(new ControlView {Edit=true,Enabled=true,Name="Сообщение",Kind="Поле",Value="Привет, как дела?",Key="3"});
            var agent=new AgentPlan(task,new string[0],new[]{app},view);
            Assert(agent.Decode("OPEN32\n")==null && !agent.Options.Any(a=>a.Op==Operation.Type),"Existing content protected");
            var action=agent.Options.Single(a=>a.Op==Operation.Click);
            Assert(action.Review(task) && agent.Options.Single(a=>a.Op==Operation.Enter).Review(task),"Submission requires approval");
            bool denied=false;
            try {DesktopActions.Act(action,false,task,System.Threading.CancellationToken.None);} catch(InvalidOperationException){denied=true;}
            Assert(denied,"Cannot run without approval");
            var other=new Scene {App=app,Title="Другое окно",Controls=view.Controls};
            denied=false;
            try{DesktopActions.Validate(action,other);}catch(InvalidDataException){denied=true;}
            Assert(denied && DesktopActions.Validate(action,view)==button,"Window identity");
            Review("Шаг 4   ·   "+action.Text,ApprovalBody(action,task,"","Привет, как дела?"),ApprovalNote(action),AuthorizeLabel(action),Orbi.Mood.Review);
            returnButton.Content="Стоп";
        }
        void CheckAgent() {
            var samples=new[]{"засеки 12 минут","посмотри какая загрузка процессора","сколько у нас сейчас времени","следующую песню пожалуйста","давай чуть потише",
                "поставь громкость на двадцать пять процентов","открой полку файлов","покажи мои навыки","хочу поменять нейросеть","что изменилось","поставь пожалуйста музыку на паузу"};
            var expected=new[]{"timer:12","stats","time","next","quieter","volume:25","shelf","skills","models","updates","pause"};
            for(int i=0;i<samples.Length;i++) Assert(Mini.Intent(samples[i])==expected[i],"Mini "+samples[i]);
            foreach(string phrase in new[]{"не выключай звук","таймер на 10 секунд","таймер на 185","таймер на 2 часа","громкость 140",
                "выключить компьютер","открой телеграм","привет","поставь таймер на 10 и 25 минут"}) Assert(Mini.Intent(phrase)==null,"Reject "+phrase);
            Assert(LocalCommands.Compose("таймер","30")=="таймер на 30 минут" && LocalCommands.Compose("запусти команду","test")==""
                && LocalCommands.Compose("напиши","Роману: привет")=="" && LocalCommands.Compose("открой","а\nб")=="","Model output limits");
            Assert(Model.All.Length>=10 && Model.All.All(m=>m.files.Length>0 && m.files.All(f=>Regex.IsMatch(f.digest,"^[0-9a-f]{64}$")
                && f.size>0 && f.Name.EndsWith(".gguf"))),"Pack metadata");
            var small=new Hardware {Ram=4,FreeRam=2,Threads=2};
            small.Recommend();
            Assert(!small.Fits(Model.Find("Qwen3.5-4B")) && small.Fits(Model.All[0]),"Small machine");
            var hw=new Hardware {GPU="NVIDIA GeForce RTX 4060",VRam=8,Ram=32,FreeRam=16,FreeDisk=48,Threads=20,Vulkan=true};
            hw.Recommend();Assert(hw.Recommended=="Qwen3.5-4B" && hw.OnGPU(Model.Find(hw.Recommended)),"GPU fit");
            modelStore=new ModelStore(hw,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"test-models"));
            Assert(!Book.Items.Any() && !prefs.LearnSkills,"Default private");
            Assert(!Skill.Safe("open:shell") && !Skill.Safe("volume:900") && !Skill.Safe("timer:2|open:calc") && !Skill.Safe("Telegram"),"Reject unsafe skills");
            var test=new SkillBook(null);
            test.Observe("volume:20",0);test.Observe("timer:25",130);
            test.Observe("volume:20",160);test.Observe("timer:25",310);
            test.Observe("volume:20",360);test.Observe("timer:25",550);
            Assert(!test.Items.Any(s=>s.Steps.Length>1),"Time limit");
            Skill learned=null;
            for(int i=0;i<3;i++) {
                Book.Observe("volume:20",i*12);
                learned=Book.Observe("timer:25",i*12+4);
                if(i<2) Assert(learned==null,"Wait for three");
            }
            Assert(learned!=null && learned.Code=="volume:20|timer:25","Pair learned");
            Assert(Book.Name(learned,"Время писать",false) && Book.Lookup("Запусти навык время писать")==learned && !Book.Name(learned,"under|pipe",false),"Skill naming");
            learned.Enabled=false;Assert(Book.Lookup("Время писать")==null,"Disabled skill");learned.Enabled=true;
            SkillCreated(learned);Snapshot("new-skill");ClearBanner();
            prefs.LearnSkills=true;
            prefs.Brain="mini";
            var view=new Center(this);
            foreach(var section in new[]{Section.Models,Section.Skills,Section.Updates}) {
                var bmp=RenderCenter(view,section,1);
                var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
                using(var output=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,section.ToString()+".png"))) png.Save(output);
            }
            view.Close();
            Book.Forget(learned);Assert(Book.Lookup("Время писать")==null,"Forgotten");
            Book.Clear();prefs.LearnSkills=false;
            OpenPanel(Page.Agent);EditCommand();
            phraseBox.Text="Засеки 12 минут";Plan(phraseBox.Text,false);
            Assert(description=="Таймер на 12 мин" && localAction!=null && flight==null,"Mini preview");
            Snapshot("mini");ClosePanel();
        }
    }
}
