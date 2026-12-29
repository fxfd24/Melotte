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
        void ClickSetting(string name) {
            ArrangeTestSurface();
            var b=VisibleButtons(center.shell).FirstOrDefault(x=>AutomationProperties.GetName(x).StartsWith(name+" ·",StringComparison.Ordinal) || AutomationProperties.GetName(x)==name);
            Assert(b!=null && b.IsEnabled,"Missing or disabled settings button "+name+" on "+center.Current);
            var position=b.TranslatePoint(new Point(b.ActualWidth/2,b.ActualHeight/2),surface);
            var hit=VisualTreeHelper.HitTest(surface,position);
            Assert(hit!=null && (hit.VisualHit==b || b.IsAncestorOf(hit.VisualHit)),"Unreachable settings button "+name);
            b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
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
                var pos=b.TranslatePoint(new Point(b.ActualWidth/2,b.ActualHeight/2),surface);
                Assert(clip.FillContains(pos),"Settings control outside surface: "+section+" / "+AutomationProperties.GetName(b));
            }
        }
        void CheckProfileRecovery() {
            string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"profile-"+Guid.NewGuid().ToString("N"));
            string file=Path.Combine(root,"preferences.xml");
            try {
                var fresh=Preferences.Load(file);
                Assert(fresh.Scale==0 && fresh.LearnSkills && !fresh.SaveChats,"Fresh installation defaults");
                fresh.LearnSkills=false;fresh.AutoUpdates=false;fresh.MetOrbi=true;
                fresh.Appearance=2;fresh.Scale=1;fresh.ChatZoom=130;fresh.Floating=true;fresh.FloatX=.8;fresh.FloatY=.7;
                Assert(fresh.Save(file),"Create a profile at first launch");
                fresh.Accent=2;
                Assert(fresh.Save(file),"Update a profile atomically");
                var again=Preferences.Load(file);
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
                Assert(Preferences.Load(file).Save(file),"A clean restart recovers an unlocked profile");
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
        void CheckSettingsFlow() {
            OpenPanel(Page.Agent);EditCommand();NewChat();
            SetChatDimensions(510,668);
            const string text="Проверь этот черновик";
            phraseBox.Text=text;phraseBox.Select(8,4);
            var thread=ChatBook.Current;
            ToggleChatMenu();toolsSettings.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            CheckSettingsPage(Section.Home);CheckFaceTransition();
            Snapshot("settings-home");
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
            var others=new Dictionary<string,Section>{{"Защита эфира",Section.Shield},{"Обновления",Section.Updates},
                {"Навыки",Section.Skills},{"Об Атлейре",Section.About},{"Режим работы",Section.Performance}};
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
            ClickSetting("Команды Windows");
            Assert(center==null && IsChat && BrainKey=="rules" && !actionMode && phraseBox.Text==text,"Picking a model never starts a task or drops a draft");
            modeButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));ClickSetting("Aylbi Mini");
            Assert(IsChat && BrainKey=="mini" && phraseBox.Text==text,"Mini recovery");
            modeButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));CheckSettingsPage(Section.Models);
            ClickSetting("Вернуться в чат");
            Assert(IsChat && center==null && phraseBox.Text==text,"Direct model picker returns to chat");
            OpenPanel(Page.Music);
            SkillCreated(new Skill {Name="Пример",Code="timer:10|timer:15"});
            Assert(toast!=null,"Test skill toast visible before opening preferences");
            OpenCenter(Section.Player);
            Assert(toast==null,"A skill toast must not cover the settings");
            SkillCreated(new Skill {Name="Пример",Code="timer:10|timer:15"});
            Assert(InSettings && toast==null,"No new overlay over settings");
            center.HandleKey(Key.Escape);
            Assert(expanded && page==Page.Music && center==null,"Direct player settings return to player");
            ClosePanel();OpenCenter(Section.Appearance);CheckSettingsPage(Section.Appearance);
            ClickSetting("Свернуть островок");Assert(!expanded && center==null,"Exit via fold");
            OpenCenter(Section.Performance);CheckSettingsPage(Section.Performance);
            if(!forcedLite) {
                int old=prefs.Performance;
                ClickSetting("Lite");CheckSettingsPage(Section.Performance);
                Assert(Lite && !Motion && prefs.Performance==1,"Lite applies without leaving the settings panel");
                ChoosePerformance(old);
            }
            ClosePanel();
            prefs.Accent=oldAccent;prefs.Scale=oldScale;prefs.ChatWidth=394;prefs.ChatHeight=604;
            phraseBox.Clear();Rebuild();
        }
    }
}
