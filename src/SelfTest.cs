using System;
using System.Collections.Generic;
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
            CheckDataChoices();
            Review("Шаг 4   ·   "+action.Text,ApprovalBody(action,task,"","Привет, как дела?"),ApprovalNote(action),AuthorizeLabel(action),Orbi.Mood.Review);
            returnButton.Content="Стоп";
        }
        void CheckDataChoices() {
            var app=new DeskApp {Name="Практикум"};
            const string goal="Открой карточку Романа и введи «Готово»";
            var list=new Scene {App=app,Title=app.Name};
            var search=new ControlView{Key="1",Kind="Поле",Edit=true,Enabled=true,Name="Поиск"};
            var row=new ControlView{Key="2",Kind="Список",DataRow=true,Enabled=true,Clickable=true,Selectable=true,Name="Елена"};
            list.Controls.Add(search);list.Controls.Add(row);
            Func<string,AgentPlan> plan=text=>new AgentPlan(text,new string[0],new[]{app},list);
            var first=plan(goal);
            Assert(!first.Options.Any(a=>a.Op==Operation.Click),"Do not pick an unrelated record");
            row.Name="Старая карточка";
            Assert(!plan("Выбери карточку Романа").Options.Any(a=>a.Op==Operation.Click),"Shared category does not identify a record");
            var enter=first.Options.Single(a=>a.Op==Operation.Type);
            Assert(first.Decode(enter.Id+"\nЕлена")==null && first.Decode(enter.Id+"\nРоман")!=null,"Search the requested name only");
            Assert(!enter.Review(goal) && enter.Review("Найди карточку Романовского"),"No automatic search by a fragment of another name");
            Assert(first.Decode(enter.Id+"\nкарточку Романа").Review(goal),"Review longer search phrases before exposing text");
            var spoken=plan("открой карточку льва");
            var field=spoken.Options.Single(a=>a.Op==Operation.Type);
            Assert(spoken.Prompt.Contains("Лев") && !spoken.Prompt.Contains("Старая карточка") &&
                spoken.Decode(field.Id+"\nЛев")!=null && field.Review("открой карточку льва"),"Inflections are suggestions, not approval");
            var hints=new HashSet<string>();
            RussianForms.Hints("к заявке Марины для Никиты и Петра, с Катей и Полиной",hints);
            Assert(hints.SetEquals(new[]{"марина","никита","петр","катя"}),"Limited inflection candidates for spoken requests");
            row.Name="Роман";search.Value="Роман";
            var match=plan(goal);
            Assert(match.Options.Single(a=>a.Op==Operation.Click).Item==row && !match.Options.Any(a=>a.Op==Operation.Enter),"Matching row, no blind Enter");
            row.Name="Роман Морозов";
            list.Controls.Add(new ControlView{Key="3",Kind="Список",DataRow=true,Enabled=true,Clickable=true,Selectable=true,Name="Роман Мельников"});
            var duplicate=plan(goal);
            Assert(!duplicate.Options.Any(a=>a.Op==Operation.Click || a.Op==Operation.Enter) && duplicate.Options.Any(a=>a.Op==Operation.Ask),"Ambiguous names");
            Assert(plan(goal+"\nУточнение: Морозов").Options.Single(a=>a.Op==Operation.Click).Item==row,"Narrow with user clarification");
            row.Selected=true;
            var editor=new ControlView{Key="5",Kind="Поле",Edit=true,Enabled=true,Name="Текст",Value=""};
            list.Controls.Add(editor);
            Assert(!plan(goal).Options.Any(a=>a.Op==Operation.Click || a.Op==Operation.Type || a.Op==Operation.Enter),"A selection cannot disambiguate two records");
            row.Name="Пётр";search.Value="";
            var wrong=plan(goal);
            Assert(wrong.Options.Single(a=>a.Op==Operation.Type).Item==search &&
                wrong.Options.Single(a=>a.Op==Operation.Click).Item.Name=="Роман Мельников","Do not write to the previous selection");
            Assert(plan("Введи «Готово» в текущей карточке").Options.Any(a=>a.Op==Operation.Type && a.Item==editor),"Explicit current selection");
            list.Controls.Clear();search.Value="";
            list.Controls.Add(search);
            var original=new ControlView{Key="4",Kind="Поле",Edit=true,Enabled=true,Name="Содержание",Value="Чужой черновик"};
            list.Controls.Add(original);
            Assert(!plan(goal).Options.Any(a=>a.Op==Operation.Enter),"Unrelated draft stays intact");
            original.Value="Готово";
            var drafted=plan(goal);
            Assert(drafted.Decode(drafted.Options.Single(a=>a.Op==Operation.Type).Id+"\nГотово")==null,"Never put completed text in a search field");
            list.Controls.Remove(search);
            Assert(!plan("Напечатай Готово").Options.Any(a=>a.Op==Operation.Enter) &&
                plan("Напечатай Готово и нажми Enter").Options.Single(a=>a.Op==Operation.Enter).Review(goal),"No implicit Enter for an editor");
        }
        void CheckAgent() {
            var samples=new[]{"засеки 12 минут","посмотри какая загрузка процессора","сколько у нас сейчас времени","следующую песню пожалуйста","давай чуть потише",
                "поставь громкость на двадцать пять процентов","открой полку файлов","покажи мои навыки","хочу поменять нейросеть","что изменилось","поставь пожалуйста музыку на паузу"};
            var expected=new[]{"timer:12","stats","time","next","quieter","volume:25","shelf","skills","models","updates","pause"};
            for(int i=0;i<samples.Length;i++) Assert(Mini.Intent(samples[i])==expected[i],"Mini "+samples[i]);
            Assert(Mini.Intent("открой таблицы")=="tables" && Mini.Intent("заполни ведомость")=="grades" &&
                Mini.Intent("рассчитай счёт")=="invoice" && Mini.Intent("обработай замеры")=="readings","Mini tables");
            Assert(Hardware.PreferLight(4,8) && Hardware.PreferLight(12,2) && !Hardware.PreferLight(8,4),"Light selection");
            Assert(!Release.LightEdition || Lite && BrainKey=="mini" && !Motion && Release.Portable==Release.Light,"Lite limits");
            Assert(!Release.LightEdition || night.PixelWidth==360,"Reduced background memory");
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
            foreach(SheetJob job in Enum.GetValues(typeof(SheetJob))) foreach(Plot chart in Enum.GetValues(typeof(Plot))) {
                string code=Skill.TableCode(job,chart);
                Assert(Skill.Safe(code) && SkillBook.ValidName(Skill.Title(code)) && !Skill.Safe(code+"|timer:5"),"Safe table preset "+code);
            }
            Assert(!Skill.Safe("sheet:Fill:Surface") && !Skill.Safe("sheet:0:1") && !Skill.Safe("sheet:Sum:Bars:A5") &&
                !Skill.Safe("sheet:Sum:10") && !Skill.Safe("sheet:Fill:None:literal"),"Only task and chart may be persisted");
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
            Book.BreakChain();
            string preset=Skill.TableCode(SheetJob.Readings,Plot.Lines);
            Assert(Book.Observe(preset,140)==null && Book.Observe(preset,141)==null,"Wait for three manual calculations");
            var measurement=Book.Observe(preset,142);
            Assert(measurement!=null && !measurement.PC && measurement.Code==preset &&
                Book.Lookup("Запусти навык "+measurement.Name)==measurement && Book.Observe(preset,143)==null,"Learn a table preset once");
            Assert(Book.Name(measurement,"Мои замеры",false) && PrepareSkill(measurement) &&
                description.Contains("Замеры") && description.Contains("Линия"),"Review the table skill");
            prefs.LearnSkills=true;
            prefs.Brain="mini";
            var view=new Center(this);
            foreach(var section in new[]{Section.Models,Section.Skills,Section.Updates,Section.Performance,Section.Tables}) {
                var bmp=RenderCenter(view,section,1);
                var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
                using(var output=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,section.ToString()+".png"))) png.Save(output);
            }
            view.CheckTables();
            view.Close();
            Book.Forget(learned);Assert(Book.Lookup("Время писать")==null,"Forgotten");
            Book.Clear();prefs.LearnSkills=false;
            OpenPanel(Page.Agent);EditCommand();
            phraseBox.Text="Засеки 12 минут";Plan(phraseBox.Text,false);
            Assert(description=="Таймер на 12 мин" && localAction!=null && flight==null,"Mini preview");
            Snapshot("mini");ClosePanel();
        }
        sealed partial class Center {
            internal void CheckTables() {
                host.Assert(host.checking && active==Section.Tables && results!=null && results.Valid==12 && results.Total=="8,58","Default example");
                host.Assert(!host.Lite || results.Workers==1,"Single Lite worker");
                var token=System.Threading.CancellationToken.None;
                var group=SheetBatch.Calculate(sheetBook,token);
                SelectReport(group,1);
                host.Assert(!jobPicker.IsEnabled && sheetPicker.IsEnabled && results.Job==SheetJob.Invoice && results.CellCount==12 && export.IsEnabled,
                    "Read-only batch review");
                SelectReport(group,2);
                ShowTable(true);
                host.Assert(sheetView.Plotting && results.Chart==Plot.Lines,"Readings chart");
                RenderCenter(this,Section.Tables,1);
                SelectTemplate(SheetJob.Grades);
                host.Assert(batch==null && job==SheetJob.Grades && jobPicker.IsEnabled,"Switch out of batch review");
                addressBox.Text="B2:D8";
                host.Assert(!export.IsEnabled && results==null,"An edited range invalidates the previous result");
                addressBox.Text=sheetData.Range;
                plot=Plot.Surface;InvalidateSheet();
                ShowReport(SheetTeam.Calculate(sheetBook,sheetData,job,sheetData.Range,"","",plot,token),false);
                ShowTable(true);
                var bmp=RenderCenter(this,Section.Tables,1);
                var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
                using(var output=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Surface.png"))) png.Save(output);
                ShowTable(false);
                sheetView.Scroll(8);
                host.Assert(sheetView.Back && !sheetView.More && sheetView.End==13,"Table paging");
                SelectJob(SheetJob.Fill);
                host.Assert(!export.IsEnabled && fillBack.Visibility==System.Windows.Visibility.Visible && outputBack.Visibility!=System.Windows.Visibility.Visible,
                    "Show literal input before saving");
                fillBox.Text="не запоминать";
                SelectTemplate(SheetJob.Readings,Plot.Lines);
                host.Assert(job==SheetJob.Readings && plot==Plot.Lines && fillBox.Text=="" && nextTableTemplate=="sheet:Readings:Lines" &&
                    !export.IsEnabled && results==null,"Table preset prepares task without a file or result");
                LoadedSheet(sheetBook,sheetBook.Load(0,token),"B2:D4");
                host.Assert(nextTableTemplate==null && job==SheetJob.Readings && plot==Plot.Lines && results==null &&
                    addressBox.Text=="B2:D4","Apply preset to selected range in next workbook");
                LoadedSheet(sheetBook,sheetBook.Load(1,token),null);
                host.Assert(job==SheetJob.Invoice && plot==Plot.Auto,"Preset cannot silently carry to another workbook");
                SelectTemplate(SheetJob.Fill,Plot.None);
                host.Assert(fillBox.Text=="" && addressBox.Text=="E2:E13" && results==null,"Never retain a fill value");
                SelectJob(SheetJob.Sum);
                host.Assert(nextTableTemplate==null,"Manual choice cancels preset");
#if !GALLERY
                Page(Section.Updates,false);
                zoomStory=true;
                for(int n=0;n<News.Installed.highlights.Length;n++) {
                    RenderCenter(this,Section.Updates,1);
                    host.Assert(artImage!=null && frames!=null && frames.Length>0 && (!host.Lite || frames.Length==1),"Release illustration "+n);
                    ChangeStory(1);
                }
                host.Assert(story==0 && NewsKey(System.Windows.Input.Key.Escape) && !zoomStory,"Return from release gallery");
#endif
            }
        }
    }
}
