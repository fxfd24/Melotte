using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Box=System.Drawing.Rectangle;

namespace Orbit {
    partial class Island {
        void CheckOrbit2() {
            CheckChats();
            CheckMasking();
            CheckMusicModes();
            CheckDiscStyles();
            CheckOnboarding();
            CheckAnswers();
            CheckNewLayout();
        }
        void CheckChats() {
            var a=new Dialogue();
            a.Add(new Message(true,"Слово"));a.Add(new Message(false,"Кедр","Qwen","model"));
            a.Add(new Message(true,"Вопрос"));a.Add(new Message(false,"прервано","Qwen","interrupted"));
            var context=a.Context("Последнее");
            Assert(context.Count==4 && context[0]["role"]=="system" && context[2]["content"]=="Кедр" &&
                context.Last()["role"]=="user" && context.Last()["content"]=="Последнее","Model context keeps complete pairs");
            var newer=new Dialogue();
            Assert(newer.Context("Ещё").Count==2,"Fresh chat has no access to the prior thread");
            for(int i=0;i<80;i++) {
                newer.Add(new Message(true,"Тест "+i));newer.Add(new Message(false,"Готово"));
            }
            Assert(newer.Messages.Count==80 && newer.Messages[0].User && newer.Context("Тест").Count<=26,"Bounded history");
            var stream=new LocalBrain.ChatStream(false);
            Assert(stream.Read("{ignored}")==false && stream.Read("data: {\"choices\":[{\"delta\":{\"content\":\"При\"}}]}") &&
                stream.Read("data: {\"choices\":[{\"delta\":{\"content\":\"вет\"},\"finish_reason\":\"stop\"}]}") &&
                stream.Finished && !stream.Truncated && stream.Text=="Привет","Completion stream");
            var ollama=new LocalBrain.ChatStream(true);
            Assert(ollama.Read("{\"message\":{\"content\":\"ввод\"},\"done\":true,\"done_reason\":\"length\"}") &&
                ollama.Truncated && ollama.Text=="ввод","Ollama stream");
            var root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"dialogue-"+Guid.NewGuid().ToString("N"));
            var file=Path.Combine(root,"test.dat");
            try {
                var store=new Dialogues(file,false);
                store.Touch(a);store.Touch(newer);
                Assert(!File.Exists(file) && store.Items.Count==2,"No implicit storage");
                Assert(store.Save() && File.Exists(file) && !Encoding.UTF8.GetString(File.ReadAllBytes(file)).Contains("Кедр"),"Protected history");
                var again=new Dialogues(file,true);
                Assert(!again.Broken && again.Items.Count==2 && again.Items[1].Messages[1].Text=="Кедр" &&
                    again.Current.Messages.Count==0,"History restore with an empty current thread");
                Assert(new Dialogues(file,false).Items.Count==0,"Saving opt-out");
                for(int i=0;i<32;i++) again.Touch(new Dialogue());
                Assert(again.Items.Count==24 && again.EraseSaved() && !File.Exists(file),"Bounded conversations and erase");
                File.WriteAllBytes(file,new byte[]{1,2,3,4});
                var bad=new Dialogues(file,true);
                Assert(bad.Broken && !bad.Save() && File.ReadAllBytes(file).Length==4 && bad.EraseSaved(),"Do not overwrite unreadable history");
            } finally {
                if(File.Exists(file)) File.Delete(file);
                if(Directory.Exists(root)) Directory.Delete(root,false);
            }
            Assert(Model.All.Length>=100 && Model.All.Select(m=>m.key).Distinct(StringComparer.OrdinalIgnoreCase).Count()==Model.All.Length &&
                Model.All.All(m=>Regex.IsMatch(m.sha,"^[a-f0-9]{40}$") && !String.IsNullOrEmpty(m.license) &&
                    m.files.All(f=>!f.rfilename.Contains("..") && m.Url(f).StartsWith("https://huggingface.co/"))), "Pinned catalog");
            var q=Model.Find("Qwen3.5-4B");
            Assert(Center.FilterModels(Models,"mini","Qwen 3.5 4B",0).Contains(q) &&
                Center.FilterModels(Models,"mini","",1).All(m=>Models.Machine.Fits(m)) &&
                Center.FilterModels(Models,"mini","",3).Length>=5 &&
                Center.FilterModels(Models,"mini","ImpossibleName139",0).Length==0,"Catalog search and fit");
            Assert(Center.LicenseLabel("qwen-research")!="Apache 2.0" && Center.LicenseLabel("llama3.2")=="Llama 3.2","License identity");
            var low=new Hardware {Ram=4,FreeRam=1,Threads=2};
            low.Recommend();Assert(low.Recommended=="","Do not suggest a model without working memory");
            Assert(City.ValidQuery("Ростов-на-Дону") && !City.ValidQuery("http://x.ru") && !City.ValidQuery("x") &&
                City.Coordinates(-12.4,22) && !City.Coordinates(Double.NaN,22) && !City.Coordinates(99,0),"Weather validation");
        }
        void CheckMasking() {
            var area=new Box(120,72,80,20);
            var fixedMask=new Box(40,40,42,20);
            var rows=new[]{new Masker.TextArea("Пароль",area),new Masker.TextArea("Новости",new Box(70,1,44,13))};
            var redacted=Masker.Regions(rows,true,new[]{fixedMask},300,200);
            Assert(redacted.Length==3 && redacted[0].Contains(area) && redacted.Last()==fixedMask &&
                redacted.All(x=>new Box(0,0,300,200).Contains(x)),"All text and fixed masks");
            Assert(Masker.Regions(rows,false,new Box[0],300,200).Length==1 &&
                new[]{"roman@example.com","1234 5678 9012 3456","Address","Улица","UserName","Password","почта","+1 (202) 555-0146","••••••"}
                .All(Masker.PrivateText) && !Masker.PrivateText("Сейчас играет"),"Selective masking");
            bool closed=false;
            try {Masker.Regions(new Masker.TextArea[0],false,new Box[0],100,100);}
            catch(InvalidDataException) {closed=true;}
            Assert(closed,"Empty OCR closes output");
            var source=new CaptureSource();
            var token=new CancellationToken(true);
            bool cancelled=false;
            try {Masker.Snapshot(source,true,new Box[0],token);}
            catch(OperationCanceledException) {cancelled=true;}
            Assert(cancelled && shield==null && !shieldTimer.IsEnabled,"No background capture");
            var preview=shield=new Shield {Source=source,Frame=new ShieldImage(null,1,1),Work=new CancellationTokenSource()};
            CoverShield();
            Assert(preview.Paused && !preview.SourceLost && preview.Frame==null && preview.Work.IsCancellationRequested &&
                !shieldTimer.IsEnabled,"Cover clears visible data and cancels in-flight OCR");
            preview.Work.Dispose();preview.Work=null;
            ResumeShield(preview);
            Assert(!preview.Paused && shieldTimer.IsEnabled && preview.Frame==null,"Resume waits for another verified frame");
            CoverShield(true);
            ResumeShield(preview);CoverShield();
            Assert(preview.SourceLost && preview.Paused && !shieldTimer.IsEnabled && preview.Status==CaptureSource.Stale,
                "A lost source cannot resume automatically or through the pause action");
            StopShield();
            // Hosted images don't necessarily have any Windows OCR language.
            if(Masker.Engine()!=null) {
                var frame=Masker.Snapshot(source,true,new[]{fixedMask},CancellationToken.None);
                byte[] sample=new byte[4];
                frame.Masked.CopyPixels(new Int32Rect(50,47,1,1),sample,4,0);
                Assert(frame.Count>1 && sample[2]==12 && sample[1]==17 && sample[0]==26 && frame.Masked.IsFrozen,"Opaque redaction on Windows OCR frame");
                var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(frame.Masked));
                using(var output=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"protected.png"))) png.Save(output);
            }
        }
        void CheckMusicModes() {
            int rejected=0;
            using(var silent=new MediaBridge()) {
                silent.RequestPlayback(true,reason=>rejected++)();
                silent.RequestPlayback(false,reason=>rejected++)();
            }
            Assert(rejected==2,"No player means no global key from a text command");
            ClosePanel();
            Assert(!expanded && !quick && prefs.QuickMusic && prefs.MusicLook==0,"Quick player defaults");
            SyncQuick(true,true,CoverDemo,"Пример трека","Полевая запись");
            Assert(recordVisible && compact.Width==52 && trackBanner && bannerTitle.Text=="Пример трека","First song intro");
            ClearBanner();DrawProgress(.67);Snapshot("disc");
            Assert(!hasBanner && recordBadge.Visibility==Visibility.Visible && briefTitle.Visibility!=Visibility.Visible &&
                recordArc.Data!=null && width.Target==52 && height.Target==52,"Compact disc without name");
            QuickEnter();
            Assert(quick && !expanded && width.Target==QuickWidth && quickTitle.Text!="Пример трека","Hover transport");
            MusicHighlight(.66);Snapshot("hover-player");
            SyncQuick(true,true,CoverDemo,"Другой трек","Автор");
            Assert(quick && !expanded && !hasBanner && lastTrack.StartsWith("Другой трек"),"Skipping keeps controls stable");
            Assert(quickTitle.Text=="Другой трек" && quickIntroUntil>0,"New track briefly appears inside the strip");
            ExpireQuickIntro(quickIntroUntil+1);
            Assert(quick && quickTitle.Text!="Другой трек","Controls stay after brief title");
            SyncQuick(true,false,CoverDemo,"Другой трек","Автор");
            Assert(quick && !expanded && !recordVisible,"Pause keeps transport until mouse leave");
            SyncQuick(true,true,CoverDemo,"Другой трек","Автор");
            Assert(!hasBanner,"No repeat intro on resume");
            dwellStart=1;MusicDwellAt(5,false,false);
            Assert(!expanded && quickProgress.Width==0 && !dwellTimer.IsEnabled,"Dwell cancelled when crossing to controls");
            prefs.PlayerDwell=3;dwellStart=1;MusicDwellAt(5,true,false);
            Assert(!expanded && quick,"Click-only mode");
            prefs.PlayerDwell=1;dwellStart=1;MusicDwellAt(1.7,true,false);
            Assert(!expanded,"Dwell threshold");
            MusicDwellAt(2,true,false);
            Assert(expanded && page==Page.Music && hoverOpened && !quick,"Dwell opens music only");
            ClosePanel();
            prefs.MusicLook=1;RefreshClock();Snapshot("wave");Assert(width.Target==148 && Canvas.GetLeft(smallPlanet)>Canvas.GetLeft(coverWave)+coverWave.Width,"Artwork and waveform");
            prefs.MusicLook=2;RefreshClock();Snapshot("line");Assert(width.Target==304 && Canvas.GetLeft(smallPlanet)>Canvas.GetLeft(coverWave)+coverWave.Width && briefTitle.Text=="Другой трек","Always show title");
            prefs.MusicLook=3;RefreshClock();Assert(width.Target==68 && !recordVisible,"Keep the planet");
            QuickEnter();Assert(quick && quickTitle.Text!="Другой трек","Privacy mode hides the name");
            QuickExit(true);prefs.QuickMusic=false;QuickEnter();Assert(!quick,"Disable quick control");
            prefs.QuickMusic=true;QuickEnter();SyncQuick(false,false,null,"","");
            Assert(!quick && !recordVisible,"Media session ended");
            prefs.MusicLook=0;
        }
        void CheckDiscStyles() {
            ClosePanel();
            var art=CoverDemo;
            prefs.MusicLook=0;prefs.KeepPaused=true;
            SyncQuick(true,true,art,"Полюс","Автор");
            ClearBanner();
            foreach(int style in new[]{0,1,2}) {
                prefs.CoverStyle=style;Rebuild();DrawProgress(.67);
                Assert(recordVisible && width.Target==52 && (roundCover!=null)==(style==0),"Selected face");
                Assert(recordDot.Visibility!=Visibility.Visible,"No pause glyph over playing track");
                Snapshot(new[]{"disc-clean","vinyl","planet-player"}[style]);
                CheckFaceTransition();
                SyncQuick(true,false,art,"Полюс","Автор",true);
                Assert(recordVisible && recordDot.Visibility==Visibility.Visible,"Paused indicator");
                if(style==0) Snapshot("disc-paused");
                SyncQuick(true,true,art,"Полюс","Автор");
                Assert(!trackBanner && recordDot.Visibility!=Visibility.Visible,"Resuming the same track");
            }
            prefs.CoverStyle=0;Rebuild();
            foreach(double x in new[]{0,.5,1}) {
                prefs.Anchor=x;prefs.Bottom=x>0;
                RefreshClock();Settle();
                QuickEnter();Settle();
                Assert(Canvas.GetLeft(quickKeys)>=0 &&
                    Canvas.GetLeft(quickKeys)+quickKeys.Width<=Canvas.GetLeft(quickInfo) &&
                    Canvas.GetLeft(quickInfo)+quickInfo.Width<=Canvas.GetLeft(quickFace) &&
                    Canvas.GetLeft(quickFace)+quickFace.Width==QuickWidth-4,"Transport, track, then Aylbi on the right");
                Snapshot(x==0?"transport-left":x==1?"transport-right":"transport-center");
                QuickExit(true);Settle();
            }
            QuickEnter();Settle();
            enteredAt=new Point(24,18);
            TrackQuickMotion(enteredAt+new Vector(2,1));
            Assert(!QuickIntent(),"Stationary tap cannot skip a track as the pill expands");
            TrackQuickMotion(enteredAt+new Vector(0,4));
            Assert(QuickIntent(),"Moving to a control after expansion enables it");
            QuickExit(true);Settle();
            prefs.Bottom=false;prefs.Anchor=.5;
            SyncQuick(true,false,art,"Полюс","Автор",false);
            Assert(!HasSession && !recordVisible,"A stopped player cannot leave a permanent badge");
            SyncQuick(false,false,null,"","");prefs.KeepPaused=false;Rebuild();
        }
        void CheckAnswers() {
            prefs.Brain="Qwen3.5-4B";prefs.Bottom=false;prefs.Anchor=.5;prefs.Hover=false;
            NewChat();OpenPanel(Page.Agent);EditCommand();
            Request("Настрой всё под меня");Request("Я учусь");Request("Нет");
            Assert(!prefs.Bottom && !prefs.Hover && choices.Count==0,"Decline suggested settings");
            Request("Настрой всё под меня");Request("Первый вариант");
            Assert(!prefs.Bottom && choices.Count==2,"Spoken selection shows profile first");
            Request("Да");
            Assert(prefs.Bottom && prefs.Hover && prefs.Anchor==1,"Confirm an explicit profile");
            Request("Включи при наведении");
            Assert(prefs.Hover && !choices.Any(b=>b.AcceptYes),"Already enabled does not propose disabling");
            Request("Включи короткий режим музыки");Request("Шесть секунд");
            Assert(prefs.TrackIntro==2 && prefs.ShowTrack,"Spoken music duration");
            Request("Включи короткий режим музыки");Request("2");
            Assert(prefs.TrackIntro==0,"Seconds take precedence over choice number");
            Request("Включи короткий режим музыки");Request("Второй вариант");
            Assert(prefs.TrackIntro==1,"Second option means four seconds");
            Request("Разворачивай плеер при наведении");Request("По клику");
            Assert(prefs.PlayerDwell==3 && prefs.QuickMusic,"Click only by voice");
            Request("Отключи кнопки при наведении");Request("Да");
            Assert(!prefs.QuickMusic,"Turn off quick controls");
            Request("Включи кнопки при наведении");Request("Да");
            Assert(prefs.QuickMusic,"Restore quick controls");
            Request("Включи название при наведении");Request("Включи");
            Assert(prefs.HoverTitle,"Hover caption");
            NewChat();Request("Хочу винил вместо обложки");Request("Пластинка");
            Assert(prefs.MusicLook==0 && prefs.CoverStyle==1,"Disc style in chat");
            Request("Оставь плеер на паузе");Request("Оставь плеер");
            Assert(prefs.KeepPaused,"Keep on pause by voice");
            prefs.KeepPaused=false;prefs.CoverStyle=0;
            NewChat();Request("Настрой защиту эфира");Request("Да");
            Assert(shield==null && !shieldTimer.IsEnabled && choices.Count==0,"Yes never grants a screen capture");
            NewChat();Request("Погода");Request("Указать город");Request("Казань");
            Request("Да");Request("Найти город");Request("Первый вариант");
            Assert(cityQuery==null && !CityReady && choices.Count==2,"City search needs a button");
            bool ran=false;
            NewChat();Say("Проверка",Pick("Скачать и выбрать",delegate{ran=true;}));
            Request("Да");Request("Первый вариант");Request("Скачать и выбрать");
            Assert(!ran && choices.Count==1,"Button-only choices cannot be spoken into execution");
            Assert(ChoiceSlot("пятница")==-1 && ChoiceSlot("вторник")==-1,"Weekdays are not numbered choices");
            Assert(!RelevantToOrbit("games","как сделать игру") && !RelevantToOrbit("colour","мой любимый цвет синий") &&
                !RelevantToOrbit("design","сколько планет в солнечной системе") && !RelevantToOrbit("history","история рима") &&
                RelevantToOrbit("music","включи короткий режим музыки"),"General questions stay in chat");
            NewChat();ClosePanel();
            prefs.PlayerDwell=1;prefs.HoverTitle=false;prefs.Bottom=false;prefs.Anchor=.5;prefs.Hover=false;Rebuild();
        }
        void CheckOnboarding() {
            prefs.Brain="Qwen3.5-4B";
            NewChat();OpenPanel(Page.Agent);EditCommand();
            Assert(prefs.Scale==0 && prefs.Appearance==0 && prefs.SaveChats && !prefs.LearnSkills,"New defaults");
            Snapshot("chat");StartTour(false);TourFrame(1.25);
            Assert(touring && tourStep==0 && !shieldTimer.IsEnabled && flight==null,"Tutorial is local");
            Snapshot("welcome");TourFrame(3*StepSeconds+1.2);Snapshot("tour");
            phraseBox.Text="Привет";
            Assert(!touring && !tourTimer.IsEnabled,"Typing interrupts tutorial");
            phraseBox.Clear();
            Request("Настрой всё под меня");Snapshot("setup");
            Assert(choices.Count==3 && !prefs.Bottom,"Profile offered before changes");
            var stale=choices.First();Choose(stale);
            Assert(!prefs.Bottom && choices.Count==2,"Profile preview");
            Choose(choices.First());Assert(prefs.Bottom && prefs.Anchor==1 && prefs.Scale==0 && prefs.Private,"Apply profile");
            int count=ChatBook.Current.Messages.Count;
            Choose(stale);Assert(ChatBook.Current.Messages.Count==count,"Reject a stale button");
            prefs.Bottom=false;prefs.Anchor=.5;prefs.Hover=false;Rebuild();
            NewChat();Request("Хочу сделать 3D-модель");Snapshot("creative");
            Assert(ChatBook.Current.Messages.Last().Text.Contains("Baku") && choices.Count==2 && flight==null,"3D guidance");
            NewChat();Request("Почему компьютер тормозит?");Snapshot("pc-check");
            Assert(ChatBook.Current.Messages.Last().Text.Contains("Mem Reduct") && choices.Count>=2,"Memory guidance");
            NewChat();Request("Хочу погоду");Choose(choices.First());
            Assert(pendingCity && !CityReady && weatherFetch==null && cityQuery==null,"No location inference");
            Request("Казань");Assert(!pendingCity && cityQuery==null && choices.Count==2,"City search needs approval");
            NewChat();Request("Настрой защиту эфира");Snapshot("stream-guide");
            Assert(shield==null && !shieldTimer.IsEnabled && choices.Count==0 && ChatBook.Current.Messages.Last().Text.Contains("разработке"),"No capture in response to chat");
            NewChat();Request("Включи короткий режим музыки");
            Assert(choices.Count==4 && prefs.TrackIntro==1,"Brief title control");
            Choose(choices[0]);Assert(prefs.TrackIntro==0 && prefs.QuickMusic && !prefs.HoverTitle,"Short mode duration");
            NewChat();Request("Хочу настроить навык");Assert(choices.Count==0 && !prefs.LearnSkills && ChatBook.Current.Messages.Last().Text.Contains("разработке"),"Skills unavailable");
            phraseBox.Text="Черновик";ClosePanel();OpenPanel(Page.Agent);
            Assert(phraseBox.Text=="Черновик" && ChatBook.Current.Draft==phraseBox.Text,"Draft survives closing");
            ShowHistory(true);Snapshot("history");ShowHistory(false);
            var old=ChatBook.Current;
            NewChat();Assert(ChatBook.Current!=old && phraseBox.Text=="" && choices.Count==0,"New chat isolation");
            StartDialogue(old);Assert(phraseBox.Text=="Черновик","Draft belongs to original thread");
            NewChat();Request("В чём смысл жизни?");Snapshot("recommended");
            Assert(choices.Count==0 && modelDownload==null && chatGeneration==null && ai==null,"No implicit GGUF install");
            NewChat();ClosePanel();
            prefs.TrackIntro=1;
        }
    }
}
