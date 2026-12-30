using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Input;
using System.Windows.Controls;

namespace Orbit {
    partial class Island {
        void ToolInput(string value) {VisibleParts<TextBox>(center.shell).Single().Text=value;}
        void CheckDeskStorage() {
            var now=new DateTime(2026,3,12,15,0,0,DateTimeKind.Utc);
            var book=new DeskBook();
            var work=new DeskTask {name="Progress-Synthetic-274"};
            book.tasks.Add(work);
            var link=new DeskPlace {kind="link",value="https://example.org/month"};
            Assert(work.Add(link) && !work.Add(link) && !work.Add(new DeskPlace {kind="file",value="test.exe"}) &&
                !DeskPlace.Folder(@"\\host\folder") && !DeskPlace.Folder(@"C:\test\..\other") &&
                !DeskPlace.Link("https://user@example.org") && !DeskPlace.Link("file:///C:/a.exe") &&
                !DeskPlace.Link("https://127.0.0.1/") && !DeskPlace.Link("https://example.org:4343/"),"Only chosen safe targets");
            work.Schedule(now,15);
            Assert(!work.Due(now.AddSeconds(899)) && work.Due(now.AddMinutes(15)) && !work.announced,"15 minute reminder");
            work.announced=true;work.Schedule(now,0);
            Assert(!work.Due(now.AddDays(3)) && !work.announced,"No reminder means no reminder");
            var plant=new GardenGoal {name="Test",target=3};
            book.goals.Add(plant);
            Assert(plant.Toggle(now) && plant.Toggle(now.AddDays(4)) && plant.days.Count==2 &&
                plant.Toggle(now.AddDays(8)) && !plant.Toggle(now.AddDays(9)) && plant.Toggle(now.AddDays(8)) &&
                plant.days.Count==2 && plant.Checked(now),"Goal survives gaps, stops at target and allows undo");
            string tmp=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"test-book-"+Guid.NewGuid().ToString("N")+".dat");
            try {
                Assert(book.Save(tmp) && book.Save(tmp) && !Encoding.UTF8.GetString(File.ReadAllBytes(tmp)).Contains(work.name),"Protected local workspace");
                var back=DeskBook.Load(tmp);
                Assert(!back.Broken && back.tasks.Single().places.Single().value==link.value && back.goals.Single().days.Count==2,"DPAPI workspace roundtrip");
                File.WriteAllText(tmp,"broken");
                var broken=DeskBook.Load(tmp);
                Assert(broken.Broken && !broken.Save(tmp) && File.ReadAllText(tmp)=="broken","Do not replace an unreadable task list");
            } finally {if(File.Exists(tmp)) File.Delete(tmp);}
        }
        void CheckStyleFlow() {
            var example=new Preferences{WeatherCity="Личный город",Brain="private",Notices=false,AutoDownload=false};
            int count=0;
            for(int i=0;i<=632232;i++) {
                if(i%10>2 || i/10%10>3 || i/100%10>2 || i/1000%10>2 || i/10000%10>3 || i/100000>6) continue;
                string token=IslandLook.Prefix+i.ToString("000000",System.Globalization.CultureInfo.InvariantCulture);
                var look=IslandLook.Read(token);
                Assert(look!=null && look.Link==token,"Exact six-digit style link");
                example.Appearance=0;
                look.Apply(example);
                Assert(example.Appearance!=1 && !example.Notices && !example.AutoDownload &&
                    example.WeatherCity=="Личный город" && example.Brain=="private","Style cannot enable a connection or permissions");
                count++;
            }
            Assert(count==3024 && IslandLook.Read(IslandLook.Prefix+"640000")==null &&
                IslandLook.Read(IslandLook.Prefix+"000000&cmd=close")==null &&
                IslandLook.Read("https://example.org/style/#v1-000000")==null,"Reject invalid links");
            var initial=IslandLook.From(prefs);
            ClickSetting("Внешний вид");ClickSetting("Оформление");CheckSettingsPage(Section.Studio);
            ClickSetting("Фон · Сияние");ClickSetting("Золото");Snapshot("style");
            ClickSetting("Поделиться оформлением");CheckSettingsPage(Section.Studio);Snapshot("style-share");
            string url=VisibleParts<TextBox>(center.shell).Single().Text;
            Assert(IslandLook.Read(url).Palette==4 && IslandLook.Read(url).Wall==1 && initial.Link==IslandLook.From(prefs).Link,"Share without changing own appearance");
            center.HandleKey(Key.Escape);ClickSetting("Вставить ссылку");ToolInput(url+"?unsafe");ClickSetting("Посмотреть");
            Assert(initial.Link==IslandLook.From(prefs).Link,"Invalid link has no effects");
            ToolInput(url);ClickSetting("Посмотреть");CheckSettingsPage(Section.Studio);Snapshot("style-review");ClickSetting("Отмена");
            Assert(initial.Link==IslandLook.From(prefs).Link,"Preview can be dismissed");
            ClickSetting("Вставить ссылку");ToolInput(url);ClickSetting("Посмотреть");ClickSetting("Применить");
            CheckSettingsPage(Section.Studio);Snapshot("style-aurora");
            Assert(IslandLook.From(prefs).Link==url && scenery.Visibility==System.Windows.Visibility.Visible,"Apply the reviewed appearance");
            ClickSetting("Вернуть прошлый вид");
            Assert(initial.Link==IslandLook.From(prefs).Link,"Undo style");
            foreach(string sky in new[]{"Дождь","Лава"}) {
                ClickSetting("Фон · "+sky);ClickSetting("Применить");CheckSettingsPage(Section.Studio);
                Snapshot(sky=="Дождь"?"style-rain":"style-lava");ClickSetting("Вернуть прошлый вид");
            }
            CheckStyleEditor(initial);
            center.HandleKey(Key.Escape);center.HandleKey(Key.Escape);CheckSettingsPage(Section.Home);
        }
        void CheckStyleEditor(IslandLook initial) {
            foreach(var bad in new[]{"00000-0000-0123-012-012","00000-5678-0123-012-012","00000-0123-0123-567-012",
                "10001-0123-0123-012-013","10001-0123-0123-012-012#","20001-0123-0123-012-012","00000-0123-0123-012-01/"})
                Assert(IslandLook.Read(IslandLook.Custom+"640000-"+bad)==null,"Reject duplicate, missing, hidden or malformed layout IDs");
            foreach(var theme in IslandTheme.All) {
                var look=IslandLook.From(prefs);
                theme.Style(look);
                Assert(IslandLayout.Decode(theme.Layout)!=null && theme.Matches(IslandLook.Read(look.Link)),"Theme roundtrip "+theme.Name);
                Assert(PhoneCode.Render(look.Link)!=null,"Theme link fits the QR");
            }
            ClickSetting("Темы");ArrangeTestSurface();Snapshot("themes");
            var gallery=VisibleParts<ScrollViewer>(center.shell).Single();
            CheckSettingsPage(Section.Studio);
            Assert(gallery.ScrollableHeight>200 && gallery.VerticalOffset>0,"Reach the bottom row with keyboard navigation");
            gallery.ScrollToEnd();ArrangeTestSurface();Snapshot("themes-bottom");
            ClickSetting("Тема · Космос");CheckSettingsPage(Section.Studio);Snapshot("style-orbit");
            ClickSetting("Кнопки");CheckSettingsPage(Section.Studio);ClickSetting("Поднять · Время");ClickSetting("Скрыть · Система");
            ClickSetting("Скрыть · Время");ClickSetting("Скрыть · Файлы");CheckSettingsPage(Section.Studio);
            Assert(!VisibleButtons(center.shell).Any(b=>System.Windows.Automation.AutomationProperties.GetName(b)=="Скрыть · Плеер"),"Can still select one tab");
            ClickSetting("Показать · Время");Snapshot("style-keys");
            ClickSetting("Группа · Шапка");ClickSetting("Скрыть · Часы");CheckSettingsPage(Section.Studio);
            ClickSetting("Группа · Чат");ClickSetting("Скрыть · История");ClickSetting("Скрыть · Новый чат");ClickSetting("Скрыть · Закрепить");
            ClickSetting("Группа · Плеер");ClickSetting("Скрыть · Назад");ClickSetting("Скрыть · Вперёд");CheckSettingsPage(Section.Studio);
            ClickSetting("К примерке");ClickSetting("Раскладка");ClickSetting("Вкладки · Сверху");ClickSetting("Подписи · Текст");
            ClickSetting("Панель · Плитки");CheckSettingsPage(Section.Studio);Snapshot("style-layout");
            ClickSetting("К примерке");ClickSetting("Поделиться оформлением");
            var link=VisibleParts<TextBox>(center.shell).Single().Text;
            var read=IslandLook.Read(link);
            Assert(read!=null && read.Link==link && read.Layout.AtTop && read.Layout.Visible(IslandLayout.Player).Single()==1 &&
                read.Layout.Visible(IslandLayout.Chat).Length==0 && !read.Layout.Visible(IslandLayout.Header).Contains(0),"Share the actual draft buttons");
            center.HandleKey(Key.Escape);ClickSetting("Темы");ClickSetting("Мои стили");ClickSetting("Сохранить сюда");CheckSettingsPage(Section.Studio);
            Assert(prefs.SavedLooks[0]==link && initial.Link==IslandLook.From(prefs).Link,"Save only the draft");
            ClickSetting("Заменить");ClickSetting("Отмена");ClickSetting("Удалить");ClickSetting("Отмена");ClickSetting("Примерить");
            ClickSetting("Применить");CheckSettingsPage(Section.Studio);
            Assert(placement.Code==read.Layout.Code && prefs.PreviousLook==initial.Link && QuickWidth==274 &&
                clock.Visibility==System.Windows.Visibility.Collapsed && play.Visibility==System.Windows.Visibility.Visible && playerControls[0].Visibility==System.Windows.Visibility.Collapsed &&
                Canvas.GetTop(navBar)<Canvas.GetTop(work) && Canvas.GetLeft(quickInfo)<Canvas.GetLeft(quickKeys),"Change actual controls and transport together");
            ClickSetting("Вернуть прошлый вид");
            Assert(initial.Link==IslandLook.From(prefs).Link && QuickWidth==366,"Restore layout and sizing");
            ClickSetting("Темы");ClickSetting("Мои стили");ClickSetting("Удалить");ClickSetting("Удалить");
            Assert(prefs.SavedLooks[0]==null,"Delete a saved style only");
            ClickSetting("К оформлению");ClickSetting("Вставить ссылку");ToolInput(link);ClickSetting("Посмотреть");
            CheckSettingsPage(Section.Studio);ClickSetting("Отмена");
            Assert(initial.Link==IslandLook.From(prefs).Link,"Cancel imported v2 layout");
            CheckArtStudio(initial);
            foreach(string sky in new[]{"Оникс","Киберпанк","Майами","Светлая","Танки","Сакура"}) {
                ClickSetting("Темы");ClickSetting("Тема · "+sky);CheckSettingsPage(Section.Studio);
                ClickSetting("Применить");CheckSettingsPage(Section.Studio);
                Assert(IslandTheme.Label(IslandLook.From(prefs))==sky,"Designer theme selects interface and backdrop "+sky);
                ClickSetting("Вернуть прошлый вид");
            }
        }
        void CheckLiveThemes() {
            var original=IslandLook.From(prefs);
            try {
                int n=0;
                foreach(var t in IslandTheme.All) {
                    var look=IslandLook.From(prefs);t.Style(look);look.Apply(prefs);
                    Rebuild();OpenPanel(Page.Music);ArrangeTestSurface();
                    Assert(placement.Code==t.Layout && navBar.Visibility==System.Windows.Visibility.Visible,"Live layout "+t.Name);
                    foreach(int id in placement.Visible(IslandLayout.Dock)) CheckControlHit(tabs[id]);
                    foreach(int id in placement.Visible(IslandLayout.Player)) CheckControlHit(playerControls[id]);
                    track.Text="Дорога к перевалу";artist.Text="Полевая запись";album.Source=IslandScene.ImageFor(1,true).ImageSource;
                    timeline.IsEnabled=volume.IsEnabled=mute.IsEnabled=true;timeline.Opacity=volume.Opacity=1;
                    timeline.Value=.42;elapsed.Text="01:37";remaining.Text="03:52";volume.Value=.38;volumeNumber.Text="38%";
                    Snapshot("theme-"+t.Wall);
                    if(t.Wall==9) {Switch(Page.Stats);Snapshot("light-system");}
                    n++;
                    OpenPanel(Page.Agent);ArrangeTestSurface();
                    Assert(chatHandleEnd>=106 && Canvas.GetLeft(chatFace)<chatHandleEnd && Canvas.GetLeft(chatOptions)<Canvas.GetLeft(chatFold),
                        "Chat header and menu keep a safe drag area");
                    CheckControlHit(chatOptions);CheckControlHit(chatFold);
                    if(t.Wall==0 || t.Wall==9) WelcomeProof();
                    if(t.Wall==0) Snapshot("dark-chat");
                    if(t.Wall==9) {Snapshot("light-chat");OpenCenter(Section.Home);CheckSettingsPage(Section.Home);Snapshot("light-settings");}
                    ClosePanel();
                }
                Assert(n==15,"Live scene count");
            } finally {original.Apply(prefs);Rebuild();}
        }
        void CheckToolFlow() {
            CheckStyleFlow();
            CheckDeskStorage();
            var player=new object();
            var fade=new SleepMusic(player,0,15);
            Assert(fade.Fade(800,72,"one",false)<0 && fade.Fade(870,72,"one",false)==18 &&
                fade.KeepVolume(18,"one",false) && fade.Fade(875,19,"one",false)<0 && fade.Released &&
                !fade.KeepVolume(18,"one",false),"Never reverse manual volume changes");
            fade=new SleepMusic(player,0,15);
            Assert(fade.Fade(870,56,"one",false)==14 && fade.Fade(880,14,"two",false)<0 && fade.Released &&
                !new SleepMusic(player,0,15).KeepVolume(70,"one",true),"Respect device changes and mute");
            var round=new Constellation(new Random(192));
            for(int i=1;i<=40;i++) {
                round.Round=i;round.Shuffle();
                var before=round.Nodes.ToArray();
                Assert(round.Crossings()>=2 && before.Distinct().Count()==before.Length,"Start with a puzzle");
                round.Tap(0);round.Tap(1);round.Undo();
                Assert(round.Moves==0 && before.SequenceEqual(round.Nodes),"Undo a move");
                for(int n=0;n<before.Length && round.Crossings()>0;n++) {
                    int dest=Array.IndexOf(round.Nodes,n);
                    if(n!=dest) {round.Tap(n);round.Tap(dest);}
                }
                Assert(round.Crossings()==0,"A solvable puzzle");
            }
            var old=agenda;agenda=new DeskBook();
            ClickSetting("Виджеты");CheckForecastPage();ClickSetting("Продолжить позже");CheckSettingsPage(Section.Desk);
            ClickSetting("Сохранить задачу");ToolInput("Дописать проект");
            ClickSetting("Окно");CheckSettingsPage(Section.Desk);ClickSetting("Блокнот");ClickSetting("Ссылка");
            ToolInput("file:///C:/test.exe");ClickSetting("Добавить");CheckSettingsPage(Section.Desk);
            ToolInput("https://example.org/project");ClickSetting("Добавить");Snapshot("desk-create");
            ClickSetting("Продолжить позже");CheckSettingsPage(Section.Desk);Snapshot("desk-reminder");
            ClickSetting("Выбрать время");ToolInput("27:82");ClickSetting("Напомнить");
            Assert(agenda.tasks.Count==0,"Reject invalid time");
            center.HandleKey(Key.Escape);ClickSetting("Через 15 минут");
            var item=agenda.tasks.Single();
            Assert(item.places.Count==2 && item.due>DateTime.UtcNow.AddMinutes(14).Ticks,"Explicit targets and time");
            item.due=DateTime.UtcNow.AddMinutes(-1).Ticks;
            Assert(DueDesk(DateTime.UtcNow,true)==item,"Overdue after sleep");
            item.announced=true;Assert(DueDesk(DateTime.UtcNow,true)==null,"Do not nag");
            ClickSetting("Дописать проект");CheckSettingsPage(Section.Desk);Snapshot("desk-return");
            ClickSetting("Напомнить позже");ClickSetting("Через час");
            Assert(item.due>DateTime.UtcNow.AddMinutes(59).Ticks && !item.announced,"Reschedule");
            ClickSetting("Дописать проект");ClickSetting("Напомнить позже");ClickSetting("Без напоминания");
            Assert(item.due==0,"Disable timer without deleting task");
            ClickSetting("Дописать проект");ClickSetting("Завершить");ClickSetting("Отмена");
            Assert(agenda.tasks.Count==1,"Cancel removal");
            ClickSetting("Завершить");ClickSetting("Удалить задачу");
            Assert(agenda.tasks.Count==0,"Forget workspace");
            center.HandleKey(Key.Escape);CheckSettingsPage(Section.Tools);
            ClickSetting("Сад целей");CheckSettingsPage(Section.Goals);ToolInput("Читать 10 минут");
            ClickSetting("Дни · 3");ClickSetting("Посадить росток");ClickSetting("Отметить сегодня");
            var goal=agenda.goals.Single();
            Assert(goal.target==3 && goal.days.Count==1,"One step per day");
            ClickSetting("Отменить отметку");Assert(goal.days.Count==0,"Undo today's step");
            goal.Toggle(DateTime.Today.AddDays(-4));goal.Toggle(DateTime.Today.AddDays(-2));
            ClickSetting("Отметить сегодня");CheckSettingsPage(Section.Goals);Snapshot("garden");
            ClickSetting("Убрать цель");ClickSetting("Отмена");ClickSetting("Убрать цель");ClickSetting("Удалить цель");
            Assert(agenda.goals.Count==0,"Remove a goal");
            center.HandleKey(Key.Escape);CheckSettingsPage(Section.Tools);
            ClickSetting("Созвездие");CheckSettingsPage(Section.Game);ClickSetting("Звезда 1");Snapshot("constellation");
            ClickSetting("Звезда 2");ClickSetting("Отменить");CheckSettingsPage(Section.Game);
            center.HandleKey(Key.Escape);ClickSetting("Таймер сна");ClickSetting("Минуты · 15 мин");
            CheckSettingsPage(Section.Sleep);Snapshot("sleep-music");ClickSetting("Запустить");
            Assert(sleepMusic==null && sleepResult!=null,"No player means no timer");
            sleepMusic=new SleepMusic(player,Now,15);
            center.SleepChanged();ClickSetting("Отменить таймер сна");Assert(sleepMusic==null,"Cancel sleep timer");
            center.HandleKey(Key.Escape);ClickSetting("Быстрые клавиши");CheckSettingsPage(Section.Shortcuts);
            Assert(ValidKeys("L--B-") && !ValidKeys("LL---") && !ValidKeys("H----") && !ValidKeys("O----"),"No hotkey collisions");
            ClickSetting("Телефон");CheckSettingsPage(Section.Shortcuts);ClickSetting("B");
            Assert(prefs.ToolKeys=="B----" && !ChangeToolKey(1,'B'),"Assign without overriding existing keys");
            ClickSetting("Телефон");ClickSetting("Убрать");Assert(prefs.ToolKeys==DefaultKeys,"Unassign shortcut");
            center.HandleKey(Key.Escape);center.HandleKey(Key.Escape);CheckSettingsPage(Section.Home);
            agenda=old;
        }
    }
}
