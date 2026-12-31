using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Orbit {
    partial class Island {
        static IEnumerable<Button> VisibleButtons(DependencyObject node) {
            return VisibleParts<Button>(node);
        }
        static IEnumerable<T> VisibleParts<T>(DependencyObject node) where T:FrameworkElement {
            var part=node as UIElement;
            if(part!=null && part.Visibility!=Visibility.Visible) yield break;
            var match=node as T;
            if(match!=null) yield return match;
            foreach(object item in LogicalTreeHelper.GetChildren(node)) {
                var child=item as DependencyObject;
                if(child!=null) foreach(var b in VisibleParts<T>(child)) yield return b;
            }
        }
        void ArrangeTestSurface() {
            Settle();
            var size=new Size(stage.Width,stage.Height);
            root.Measure(size);root.Arrange(new Rect(size));root.UpdateLayout();
        }
        void CheckHeaderText(TextBlock field,string text) {
            var measure=new TextBlock {Text=text,FontSize=field.FontSize,FontFamily=field.FontFamily,FontWeight=field.FontWeight};
            System.Windows.Documents.Typography.SetNumeralAlignment(measure,FontNumeralAlignment.Tabular);
            measure.Measure(new Size(Double.PositiveInfinity,Double.PositiveInfinity));
            Assert(measure.DesiredSize.Width<=field.Width,"Header would truncate "+text);
        }
        void CheckHeaderLayout() {
            CheckHeaderText(clock,"23:59");
            CheckHeaderText(power,PowerText(true,100));
            CheckHeaderText(volumeNumber,"100%");
            for(int month=1;month<=12;month++) for(int day=10;day<=16;day++)
                CheckHeaderText(date,new DateTime(2026,month,day).ToString("ddd, d MMM",Russian).TrimEnd('.'));
            var old=placement;
            var original=new[]{clock.Text,date.Text,power.Text};
            var fields=new FrameworkElement[]{clock,date,power,pin};
            try {
                clock.Text="23:59";date.Text="пн, 10 июн";power.Text=PowerText(true,100);
                ArrangeHeader();ArrangeTestSurface();Snapshot("player-battery");
                foreach(var a in "0123") foreach(var b in "0123") foreach(var c in "0123") foreach(var d in "0123") {
                    string order=new string(new[]{a,b,c,d});
                    if(order.Distinct().Count()!=4) continue;
                    placement=IslandLayout.Decode(IslandLayout.Standard.Substring(0,11)+order+IslandLayout.Standard.Substring(15));
                    ArrangeHeader();
                    double edge=Canvas.GetLeft(panelFold)+panelFold.Width;
                    foreach(char n in order) {
                        var field=fields[n-'0'];
                        Assert(field.Visibility==Visibility.Visible && Canvas.GetLeft(field)>=edge,"Header order "+order);
                        edge=Canvas.GetLeft(field)+field.Width;
                    }
                    Assert(edge<=Canvas.GetLeft(soundButton),"Sound stays clear of the header "+order);
                }
            } finally {
                placement=old;clock.Text=original[0];date.Text=original[1];power.Text=original[2];
                ArrangeHeader();ArrangeTestSurface();
            }
        }
        void CheckSoundHeader() {
            CheckHeaderLayout();
            Assert(VisibleButtons(dashboard).Count(b=>AutomationProperties.GetName(b)=="Настройки")==1 &&
                !VisibleButtons(musicPage).Any(b=>AutomationProperties.GetName(b).Contains("свёрнутом")),"One settings entry in the dashboard");
            CheckControlHit(soundButton);
            soundButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            ArrangeTestSurface();
            Assert(soundOpen && soundStrip.Visibility==Visibility.Visible && clock.Visibility!=Visibility.Visible &&
                volume.Parent==soundStrip && page==Page.Music,"Sound occupies the header, keeping the player available");
            CheckControlHit(mute);CheckControlHit(soundButton);
            Snapshot("player-volume");
            soundButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(!soundOpen && soundStrip.Visibility!=Visibility.Visible && clock.Visibility==Visibility.Visible,"Restore header");
            ShowSound(true);Switch(Page.Time);
            Assert(!soundOpen && page==Page.Time,"Changing tab closes volume");
            Switch(Page.Music);
        }
        void ClickSetting(string name) {
            ArrangeTestSurface();
            var b=VisibleButtons(center.shell).FirstOrDefault(x=>AutomationProperties.GetName(x).StartsWith(name+" ·",StringComparison.Ordinal) || AutomationProperties.GetName(x)==name);
            Assert(b!=null && b.IsEnabled,"Missing or disabled settings button "+name+" on "+center.Current);
            if(center.Current==Section.Studio && !CanReachButton(b)) {b.BringIntoView();ArrangeTestSurface();}
            CheckControlHit(b);
            b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        bool CanReachButton(Button button) {
            var point=button.TranslatePoint(new Point(button.ActualWidth/2,button.ActualHeight/2),surface);
            DependencyObject hit=null;
            // A raw visual hit test includes the stale geometry of collapsed siblings.
            // Apply WPF input visibility without requiring a live desktop window.
            VisualTreeHelper.HitTest(surface,delegate(DependencyObject node) {
                var item=node as UIElement;
                return item!=null && (item.Visibility!=Visibility.Visible || !item.IsHitTestVisible)?
                    HitTestFilterBehavior.ContinueSkipSelfAndChildren:HitTestFilterBehavior.Continue;
            },delegate(HitTestResult result) {
                hit=result.VisualHit;return HitTestResultBehavior.Stop;
            },new PointHitTestParameters(point));
            return hit!=null && (hit==button || button.IsAncestorOf(hit));
        }
        void CheckControlHit(Button button) {
            Assert(CanReachButton(button),
                "Unreachable button on "+(InSettings?center.Current.ToString():page.ToString())+" / "+AutomationProperties.GetName(button));
        }
        void CheckSettingsPage(Section section) {
            ArrangeTestSurface();
            Assert(InSettings && center.Current==section && center.shell.Parent==dashboard &&
                Window.GetWindow(center.shell)==this && !typeof(Window).IsAssignableFrom(typeof(Center)),
                "Settings must stay inside the island: "+section);
            Assert(ChatFaces(surface,true)==1 &&
                assistant.Visibility!=Visibility.Visible,"Single settings avatar: "+section);
            Assert(stage.Width>=width.Value && stage.Height>=height.Value &&
                width.Value*map.Scale<=map.Area.Width+1 && height.Value*map.Scale<=map.Area.Height+1,"Fit settings: "+section);
            foreach(var b in VisibleButtons(center.shell)) {
                if(section==Section.Studio && !CanReachButton(b)) {b.BringIntoView();ArrangeTestSurface();}
                var pos=b.TranslatePoint(new Point(b.ActualWidth/2,b.ActualHeight/2),surface);
                if(b.IsEnabled) CheckControlHit(b);
                Assert(clip.FillContains(pos),"Settings control outside surface: "+section+" / "+AutomationProperties.GetName(b));
            }
        }
        void CheckProfileRecovery() {
            int attempts=0;
            Assert(Preferences.ProfileFile(delegate {
                if(attempts++==0) throw new IOException("Synthetic sharing violation",unchecked((int)0x80070020));
                return true;
            }) && attempts==2,"Transient file lock can clear without changing the profile");
            string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"profile-"+Guid.NewGuid().ToString("N"));
            string file=Path.Combine(root,"preferences.xml");
            try {
                var fresh=Preferences.Load(file);
                Assert(fresh.Scale==0 && !fresh.LearnSkills && fresh.SaveChats && fresh.Greeting && fresh.LastTrayUtc==0,"Fresh installation defaults");
                fresh.Greeting=false;fresh.LastTrayUtc=12345;
                fresh.LearnSkills=false;fresh.AutoUpdates=false;fresh.MetOrbi=true;
                fresh.Appearance=2;fresh.Scale=1;fresh.ChatWidth=529;fresh.ChatHeight=733;fresh.ChatZoom=130;fresh.Floating=true;fresh.FloatX=.8;fresh.FloatY=.7;
                Assert(fresh.Save(file),"Create a profile at first launch");
                fresh.Accent=2;fresh.Controls=IslandTheme.All[2].Layout;fresh.Wall=4;
                fresh.SavedLooks[2]=IslandLook.From(fresh).Link;
                fresh.PreviousLook=IslandLook.Prefix+"620120";
                Assert(fresh.Save(file),"Update a profile atomically");
                var again=Preferences.Load(file);
                Assert(again.ChatWidth==529 && again.ChatHeight==733 && again.SaveChats && again.Brain=="",
                    "Custom chat dimensions and default history survive a restart without a selected model");
                Assert(!again.Greeting && again.LastTrayUtc==12345,"Greeting opt-out and last background start survive update");
                Assert(again.Controls==fresh.Controls && again.Wall==4 && again.SavedLooks[2]==fresh.SavedLooks[2] &&
                    again.PreviousLook==fresh.PreviousLook,"Custom theme and rollback survive restart");
                Assert(again.Scale==1 && again.Accent==2 && !again.LearnSkills && !again.AutoUpdates && again.MetOrbi &&
                    again.Floating && again.FloatX==.8 && again.FloatY==.7 && again.Appearance==2 && again.ChatZoom==130,
                    "Appearance, location and opt-outs survive a restart");
                Preferences locked;
                byte[] original=File.ReadAllBytes(file);
                using(File.Open(file,FileMode.Open,FileAccess.ReadWrite,FileShare.None)) {
                    locked=Preferences.Load(file);
                    Assert(!fresh.Save(file),"Write fails while another process owns the file");
                }
                Assert(locked.ReadFailed && !locked.Save(file) && File.ReadAllBytes(file).SequenceEqual(original),"A transient read failure must never reset a profile");
                var recovered=Preferences.Load(file);
                Assert(!recovered.ReadFailed && recovered.Controls==fresh.Controls,"Unlocked file still contains the original layout");
                Assert(recovered.Save(file),"A clean restart recovers an unlocked profile");
                foreach(var retired in new[]{"mini","rules"}) {
                    File.WriteAllText(file,"<Preferences><Brain>"+retired+"</Brain><LearnSkills>true</LearnSkills>"+
                        "<Performance>1</Performance><SaveChats>false</SaveChats><ChatWidth>511</ChatWidth><ChatHeight>644</ChatHeight></Preferences>");
                    var migrated=Preferences.Load(file);
                    Assert(!migrated.ReadFailed && !migrated.SaveChats && !migrated.LearnSkills && migrated.Brain=="" &&
                        migrated.ChatWidth==511 && migrated.ChatHeight==644 && migrated.Save(file),"Legacy choices migrate without enabling learning or chat storage");
                    var xml=File.ReadAllText(file);
                    Assert(!xml.Contains("<Performance>") && !xml.Contains("<LearnSkills>"),"Retired settings are not persisted");
                }
                File.WriteAllText(file,"<Preferences><Brain>Qwen3.5-4B</Brain><Performance>1</Performance><SaveChats>true</SaveChats></Preferences>");
                var chosen=Preferences.Load(file);
                Assert(!chosen.ReadFailed && chosen.Brain=="Qwen3.5-4B" && chosen.SaveChats,"Keep a real model selected in a previous build");
                const string broken="<Preferences><LearnSkills>false</LearnSkills>";
                File.WriteAllText(file,broken);
                var malformed=Preferences.Load(file);
                Assert(malformed.ReadFailed && !malformed.Save(file) && File.ReadAllText(file)==broken,"Never overwrite a truncated profile with defaults");
                Assert(!malformed.LearnSkills && !malformed.AutoUpdates && !malformed.SaveChats &&
                    !malformed.Notices && !locked.LearnSkills && !locked.AutoUpdates,"No guessing consent from an unreadable profile");
                Assert(Directory.GetFiles(root).Length==1,"Failed writes leave no orphaned files");
            } finally {
                if(File.Exists(file)) File.Delete(file);
                if(File.Exists(file+".tmp")) File.Delete(file+".tmp");
                if(Directory.Exists(root)) Directory.Delete(root,false);
            }
        }
        void CheckSettingsInterruption() {
            var field=VisibleParts<TextBox>(center.shell).Single(t=>AutomationProperties.GetName(t)=="Город для погоды");
            field.Text="Пробный город";field.Select(8,5);
            var active=center;
            double deadline=nextWindowCheck;
            nextWindowCheck=Double.MaxValue; // No OS, foreground, weather or update polling.
            try {
                countdown.Reset(60);countdown.Toggle(Now-61);
                Tick();
                Assert(countdown.Finished && InSettings && center==active && center.Current==Section.Weather &&
                    field.SelectedText=="город" && field.Text=="Пробный город" && !CityReady && weatherFetch==null,
                    "An expired timer must not discard settings or send a city search");
                Assert(!alarm && !hasBanner,"No alarm overlay on a settings input");
            } finally {
                nextWindowCheck=deadline;
                countdown.Reset(prefs.Minutes*60);TimeMode();
            }
            field.Clear();
        }
        void CheckReleaseButton() {
            var before=release;var prior=prepared;bool known=checkedCurrent;
            Func<string,bool> label=word=>VisibleButtons(center.shell).Count(b=>AutomationProperties.GetName(b).StartsWith("Обновления · "+word))==1;
            try {
                release=null;prepared=null;checkedCurrent=false;center.RefreshUpdate();
                Assert(label(Distribution.Store?"Microsoft Store":"Проверить"),"No claim of freshness before a verified check");
                checkedCurrent=true;center.RefreshUpdate();
                Assert(label("Установлена"),"Current version is marked");
                release=new Release {notes=new News {version="60100.0.1"}};center.RefreshUpdate();
                Assert(label("Доступна"),"New version is offered");
                Snapshot("settings-new-update");
                prepared=release.Number;center.RefreshUpdate();
                Assert(label("Готово"),"Downloaded update still needs confirmation");
            } finally {release=before;prepared=prior;checkedCurrent=known;center.RefreshUpdate();}
        }
        void CheckChatSettings() {
            var book=chats;
            bool remember=prefs.SaveChats;
            int w=prefs.ChatWidth,h=prefs.ChatHeight,zoom=prefs.ChatZoom;
            string file=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"settings-"+Guid.NewGuid().ToString("N")+".dat");
            try {
                chats=new Dialogues(file,false);prefs.SaveChats=false;
                ClickSetting("Чат и история");CheckSettingsPage(Section.Chat);
                Assert(map.ChatW==w && map.ChatH==h && !VisibleButtons(center.shell).Any(b=>AutomationProperties.GetName(b).StartsWith("Размер чата ·")),
                    "Chat settings preserve the free size and offer no presets");
                ClickSetting("Вернуть размер текста 100%");ClickSetting("Увеличить текст");
                Assert(prefs.ChatZoom==110 && (string)textReset.Content=="110%","Quick menu and settings share chat zoom");
                for(int i=0;i<5;i++) ClickSetting("Увеличить текст");
                CheckSettingsPage(Section.Chat);Snapshot("settings-chat-large");
                Assert(prefs.ChatZoom==160 && !textMore.IsEnabled,"Same upper limit in both views");
                ClickSetting("Уменьшить текст");ClickSetting("Вернуть размер текста 100%");
                Snapshot("settings-chat");Assert(prefs.ChatZoom==100,"Reset text from settings");
                ClickSetting("Сохранять чаты на ПК");CheckSettingsPage(Section.Chat);
                Snapshot("settings-chat-question");
                Assert(!prefs.SaveChats && !File.Exists(file),"No storage before consent");
                center.HandleKey(Key.Escape);CheckSettingsPage(Section.Chat);
                Assert(!prefs.SaveChats && !File.Exists(file),"Esc declines storage first");
                ClickSetting("Сохранять чаты на ПК");ClickSetting("Да, сохранять");
                Assert(prefs.SaveChats && File.Exists(file),"Explicitly enable history");
                ClickSetting("Отключить и удалить с ПК");ClickSetting("Отмена");
                Assert(prefs.SaveChats && File.Exists(file),"Declining deletion keeps the saved data");
                ClickSetting("Отключить и удалить с ПК");ClickSetting("Удалить с ПК");
                Assert(!prefs.SaveChats && !File.Exists(file),"Delete only after confirmation");
                center.HandleKey(Key.Escape);CheckSettingsPage(Section.Home);
            } finally {
                chats=book;prefs.SaveChats=remember;
                SetChatDimensions(w,h);ZoomChat(zoom);
                if(File.Exists(file)) File.Delete(file);
                if(File.Exists(file+".tmp")) File.Delete(file+".tmp");
            }
        }
        void CheckSettingsFlow() {
            OpenPanel(Page.Agent);EditCommand();NewChat();
            SetChatDimensions(510,668);
            const string text="Проверь этот черновик";
            phraseBox.Text=text;phraseBox.Select(8,4);
            var thread=ChatBook.Current;
            ArrangeTestSurface();CheckControlHit(chatOptions);ToggleChatMenu();ArrangeTestSurface();
            CheckControlHit(toolsSettings);toolsSettings.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            CheckSettingsPage(Section.Home);CheckFaceTransition();
            Snapshot("settings-home");
            Assert(VisibleButtons(center.shell).Count(b=>AutomationProperties.GetName(b).StartsWith("Музыка ·"))==1 &&
                !VisibleButtons(center.shell).Any(b=>AutomationProperties.GetName(b).StartsWith("Режим работы")),"One music section, no work mode");
            ClickSetting("Основные");CheckSettingsPage(Section.General);
            Assert(!VisibleParts<TextBlock>(center.shell).Any(t=>t.Text.Contains("Автозапуск") || t.Text.Contains("Новый трек")),
                "No duplicate login or player switches in general settings");
            Snapshot("settings-general");ClickSetting("Назад");CheckSettingsPage(Section.Home);
            CheckReleaseButton();CheckChatSettings();CheckPhoneFlow();CheckUpdateFlow();CheckToolFlow();
            ClickSetting("При запуске");CheckSettingsPage(Section.Startup);
            Snapshot("settings-startup");
            ClickSetting("Выключить приветствие");Assert(!prefs.Greeting,"Independent greeting opt-out");
            ClickSetting("Включить приветствие");Assert(prefs.Greeting,"Restore welcome");
            ClickSetting("Назад");CheckSettingsPage(Section.Home);
            ClickSetting("Внешний вид");CheckSettingsPage(Section.Appearance);CheckFaceTransition();
            var oldAccent=prefs.Accent;var oldScale=prefs.Scale;
            ClickSetting("Цвет · Сирень");ClickSetting("Масштаб · 115%");ClickSetting("Вид островка · Часы");
            CheckSettingsPage(Section.Appearance);
            Assert(prefs.Scale==2 && map.Scale==1.15 && prefs.Accent==1 && prefs.Appearance==2,"Live settings survive a content rebuild");
            Snapshot("settings-clock");
            ClickSetting("Вид островка · Погода");CheckSettingsPage(Section.Weather);
            Assert(!CityReady && weatherFetch==null && prefs.Appearance==2,"No weather access before selecting a city");
            ClickSetting("Найти");
            Assert(!CityReady && weatherFetch==null,"No lookup for an empty city");
            CheckSettingsInterruption();
            center.HandleKey(Key.Escape);CheckSettingsPage(Section.Appearance);
            ClickSetting("Вид островка · Айлби");ClickSetting("Масштаб · 85%");
            CheckSettingsPage(Section.Appearance);Snapshot("settings-appearance");
            ClickSetting("Назад");CheckSettingsPage(Section.Home);
            ClickSetting("Основные");CheckSettingsPage(Section.General);
            bool originalHover=prefs.Hover;
            ClickSetting("Открывать при наведении мыши");
            Assert(prefs.Hover!=originalHover,"Change hover inside the island");
            ClickSetting("Открывать при наведении мыши");
            Assert(prefs.Hover==originalHover,"Restore hover");
            center.HandleKey(Key.Escape);
            ClickSetting("Музыка");CheckSettingsPage(Section.Player);Snapshot("settings-music");
            var mode=prefs.MusicLook;
            int cover=prefs.CoverStyle;
            ClickSetting("Во время воспроизведения · Круг");
            foreach(string skin in CoverNames) {ClickSetting("Внутри круга · "+skin);CheckSettingsPage(Section.Player);}
            ClickSetting("Во время воспроизведения · Волна");CheckSettingsPage(Section.Player);
            ClickSetting("Во время воспроизведения · Обычный");CheckSettingsPage(Section.Player);
            ClickSetting("Во время воспроизведения · Строка");CheckSettingsPage(Section.Player);Snapshot("settings-track");
            Assert(prefs.MusicLook==2,"Music setting applies to the actual preference");
            prefs.MusicLook=mode;prefs.CoverStyle=cover;Rebuild();center.HandleKey(Key.Escape);
            ClickSetting("Модели");CheckSettingsPage(Section.Models);Snapshot("settings-models");
            var area=workArea;
            try {
                foreach(var test in new[]{new Rect(-800,0,800,540),new Rect(0,-600,510,600),new Rect(0,0,1024,728)}) {
                    workArea=test;Relocate(true);CheckSettingsPage(Section.Models);
                }
            } finally {workArea=area;Relocate(true);}
            center.HandleKey(Key.Escape);CheckSettingsPage(Section.Home);
            Assert(VisibleParts<TextBlock>(center.shell).Count(t=>t.Text=="В разработке")==2,"Development status on both tiles");
            OpenCenter(Section.Shield);OpenCenter(Section.Skills);
            Assert(center.Current==Section.Home && shield==null && !prefs.LearnSkills,"Disabled sections refuse direct navigation");
            var others=new Dictionary<string,Section>{{"Обновления",Section.Updates},{"Об Атлейре",Section.About}};
            foreach(var other in others) {
                ClickSetting(other.Key);CheckSettingsPage(other.Value);
                Assert(shield==null && flight==null,"Opening settings cannot start capture or actions");
                center.HandleKey(Key.Escape);CheckSettingsPage(Section.Home);
            }
            center.HandleKey(Key.Escape);ArrangeTestSurface();
            Assert(IsChat && center==null && ChatBook.Current==thread && phraseBox.Text==text &&
                phraseBox.SelectedText=="этот" && map.ChatW==510 && map.ChatH==668 && !actionMode,
                "Back returns to the same draft, selection and chat dimensions without consent");
            modeButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));CheckSettingsPage(Section.Models);
            Assert(!VisibleButtons(center.shell).Any(b=>new[]{"Команды Windows","Aylbi Mini"}.Contains(AutomationProperties.GetName(b))),
                "Only actual models in the picker");
            ClickSetting("Вернуться в чат");
            Assert(IsChat && center==null && phraseBox.Text==text,"Direct model picker returns to chat");
            OpenCenter(Section.Home);ClickSetting("Чат и история");ClickSetting("Открыть историю чатов");
            Assert(IsChat && historyOpen && center==null && phraseBox.Text==text,"History is in the same island");
            ToggleChatMenu();toolsSettings.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            center.HandleKey(Key.Escape);
            Assert(IsChat && historyOpen && phraseBox.Text==text,"Back returns to history when it was the source");
            ShowHistory(false);OpenPanel(Page.Music);
            OpenCenter(Section.Player);CheckSettingsPage(Section.Player);
            center.HandleKey(Key.Escape);
            Assert(expanded && page==Page.Music && center==null,"Direct player settings return to player");
            ClosePanel();OpenCenter(Section.Appearance);CheckSettingsPage(Section.Appearance);
            Assert(VisibleButtons(center.shell).Count(b=>AutomationProperties.GetName(b)=="Свернуть островок")==1,
                "No duplicated collapse action from the compact island");
            ClickSetting("Все настройки");CheckSettingsPage(Section.Home);
            ClickSetting("Внешний вид");ClickSetting("Назад");CheckSettingsPage(Section.Home);
            ClickSetting("Свернуть островок");Assert(!expanded && center==null,"Exit via fold");
            ClosePanel();
            prefs.Accent=oldAccent;prefs.Scale=oldScale;prefs.ChatWidth=394;prefs.ChatHeight=604;
            phraseBox.Clear();Rebuild();CheckLiveThemes();
        }
    }
}
