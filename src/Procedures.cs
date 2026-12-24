using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Threading;
using System.Threading.Tasks;

namespace Orbit {
    partial class Island {
        SkillBook book;
        SkillBook Book {get{return book??(book=new SkillBook(checking?null:
            Path.Combine(Path.GetDirectoryName(Preferences.PathName),"skills.dat")));}}
        CancellationTokenSource writing;
        bool playingSkill;
        Button toast;
        double toastUntil;
        Section? bannerLink;
        void Learn(string action) {
            if (checking || !prefs.LearnSkills || playingSkill) return;
            var skill=Book.Observe(action,Now);
            if(Book.Error) {prefs.LearnSkills=false;Save();Balloon("Навыки","Ошибка записи памяти. Обучение приостановлено.");return;}
            if(skill==null) return;
            AssistantStatus(null);
            SkillCreated(skill);
            if(center!=null) center.RefreshSkills();
            if(Model.Neural(BrainKey)) Author(skill);
        }
        async void Author(Skill skill) {
            if (writing!=null) writing.Cancel();
            var cts=writing=new CancellationTokenSource(TimeSpan.FromMinutes(3));
            string selected=BrainKey;
            try {
                string name=await Brain.Name(selected,skill.Detail,new Progress<string>(),cts.Token);
                if(!cts.IsCancellationRequested && prefs.LearnSkills && BrainKey==selected && Book.Name(skill,name,true)) {
                    if(center!=null) center.RefreshSkills();
                    if(hasBanner && bannerLink==Section.Skills) bannerBody.Text=skill.Name;
                }
            } catch(Exception) { /* The locally built recipe already works without a generated title. */ }
            finally {if(writing==cts) writing=null;cts.Dispose();}
        }
        void SkillCreated(Skill skill) {
            if (alarm || hidden || fullScreen) {Balloon("Добавлен навык",skill.Name);return;}
            if (!expanded) {
                Banner("spark","Добавлен навык",skill.Name,5);
                bannerLink=Section.Skills;
                Pop(bannerIcon);return;
            }
            if(toast!=null) surface.Children.Remove(toast);
            var contents=UI.Box(null,0,0,344,60);
            UI.Panel(contents,0,0,344,60,18,Artwork.Ink("#163239"));
            UI.Put(contents,UI.Icon("spark",25,Accent),16,17);
            UI.Text(contents,"Добавлен навык",55,8,236,14,Accent,true);
            UI.Text(contents,skill.Name,55,28,277,15,UI.White,true);
            toast=UI.Button(surface,25,56,344,60,contents,"Посмотреть навык «"+skill.Name+"»",delegate {OpenCenter(Section.Skills);});
            toastUntil=Now+4.5;
            Pop(toast);
        }
        void Pop(FrameworkElement element) {
            if(!Motion || checking) return;
            var scale=new ScaleTransform();
            element.RenderTransformOrigin=new Point(.5,.5);
            element.RenderTransform=scale;
            var animation=new DoubleAnimation(.72,1,TimeSpan.FromMilliseconds(520)) {
                EasingFunction=new BackEase {EasingMode=EasingMode.EaseOut,Amplitude=.66}
            };
            scale.BeginAnimation(ScaleTransform.ScaleXProperty,animation);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty,animation);
            element.BeginAnimation(OpacityProperty,new DoubleAnimation(.2,1,TimeSpan.FromMilliseconds(250)));
        }
        void HideToast() {
            if(toast==null) return;
            surface.Children.Remove(toast);toast=null;
        }
        void ChangeMute(bool muted) {
            if(devices.Muted!=muted) devices.ToggleMute();
            if(devices.HasAudio && devices.Muted==muted) Learn(muted?"mute":"unmute");
        }
        void VolumeTo(int target) {
            if(!devices.HasAudio) throw new InvalidOperationException();
            devices.SetVolume(target);
            if(Math.Abs(devices.Volume-target)<=1) Learn("volume:"+target);
        }
        void StartMinutes(int minutes) {
            watch=false;SetMinutes(minutes,true);TimeMode();ToggleTime();Switch(Page.Time);
        }
        bool PrepareSkill(Skill skill) {
            if(!skill.Enabled || !Skill.Safe(skill.Code) || skill.PC && !Model.PC(BrainKey)) return false;
            string command=Skill.AppCommand(skill.Steps[0]);
            if (command!=null && DesktopActions.Describe(command,commandTarget)==null) return false;
            description="Навык «"+skill.Name+"»\n"+String.Join("\n",skill.Steps.Select((s,i)=>(i+1)+". "+Skill.Label(s)));
            SheetJob task;Plot chart;
            if(Skill.TableStep(skill.Code,out task,out chart))
                description+="\n\nВыберу задачу и вид графика. Проверь книгу и диапазон перед расчётом.";
            if(skill.Code.Contains("timer:") && countdown.Active) description+="\nТекущий таймер сбросится.";
            localAction=delegate {
                if(!skill.Enabled || !Book.Items.Contains(skill) || skill.PC && !Model.PC(BrainKey)) return;
                if(skill.Steps.Any(s=>s=="mute" || s=="unmute" || s.StartsWith("volume:")) && !devices.HasAudio)
                    throw new InvalidOperationException();
                playingSkill=true;
                try {
                    foreach(var step in skill.Steps) {
                        if(Skill.TableStep(step,out task,out chart)) OpenTables(task,chart);
                        else if(step.StartsWith("open:")) {
                            if(DesktopActions.Execute(command,commandTarget)!="Запускаю приложение.") throw new InvalidOperationException();
                        } else if(step.StartsWith("timer:")) StartMinutes(Int32.Parse(step.Substring(6)));
                        else if(step.StartsWith("volume:")) VolumeTo(Int32.Parse(step.Substring(7)));
                        else ChangeMute(step=="mute");
                    }
                } finally {playingSkill=false;Book.BreakChain();}
            };
            return true;
        }
        void PrepareIsland(string intent) {
            description=Skill.Label(intent);
            if (intent.StartsWith("timer:")) {
                int duration=Int32.Parse(intent.Substring(6));
                if(countdown.Active) description+=". Текущий таймер сбросится.";
                localAction=delegate{StartMinutes(duration);};return;
            }
            if(intent.StartsWith("volume:")) {
                int level=Int32.Parse(intent.Substring(7));
                localAction=delegate{VolumeTo(level);};return;
            }
            switch(intent) {
                case "timer_page":description="Показать таймер";localAction=delegate{watch=false;TimeMode();Switch(Page.Time);};break;
                case "timer_pause":description="Приостановить таймер";localAction=delegate{watch=false;if(countdown.Running) ToggleTime();TimeMode();Switch(Page.Time);};break;
                case "timer_resume":description="Продолжить отсчёт";localAction=delegate{watch=false;if(!countdown.Running) ToggleTime();TimeMode();Switch(Page.Time);};break;
                case "timer_reset":description="Сбросить таймер";localAction=delegate{watch=false;ResetTime();TimeMode();Switch(Page.Time);};break;
                case "watch":description="Показать секундомер";localAction=delegate{watch=true;TimeMode();Switch(Page.Time);};break;
                case "player":description="Открыть плеер";localAction=delegate{Switch(Page.Music);};break;
                case "stats":description="Показать загрузку процессора и памяти";localAction=delegate{Switch(Page.Stats);};break;
                case "shelf":description="Показать полку файлов";localAction=delegate{Switch(Page.Files);};break;
                case "options":description="Настройки островка";localAction=delegate{Switch(Page.Options);};break;
                case "quieter":case "louder":
                    int diff=intent=="quieter"?-5:5;
                    description=diff<0?"Уменьшить громкость на 5%":"Увеличить громкость на 5%";
                    localAction=delegate{if(!devices.HasAudio) throw new InvalidOperationException();devices.SetVolume(devices.Volume+diff);};break;
                case "mute":case "unmute":localAction=delegate{if(!devices.HasAudio) throw new InvalidOperationException();ChangeMute(intent=="mute");};break;
                case "next":description="Следующий трек";localAction=media.Next;break;
                case "previous":description="Предыдущий трек";localAction=media.Previous;break;
                case "pause":description="Приостановить воспроизведение";localAction=delegate{if(media.Playing) media.Toggle();};break;
                case "play":description="Продолжить воспроизведение";localAction=delegate{if(!media.Playing) media.Toggle();};break;
                case "time":description=DateTime.Now.ToString("HH:mm  ·  d MMMM, dddd",Russian);localAction=delegate{};break;
                case "skills":description="Открыть список навыков";localAction=delegate{OpenCenter(Section.Skills);};break;
                case "models":description="Выбрать локальную модель";localAction=delegate{OpenCenter(Section.Models);};break;
                case "updates":description="Открыть обновления Orbit";localAction=delegate{OpenCenter(Section.Updates);};break;
                case "tables":description="Открыть таблицы и выбрать книгу .xlsx";localAction=delegate{OpenTables(null);};break;
                case "grades":description="Таблицы   ·   Суммы и средние баллы";localAction=delegate{OpenTables(SheetJob.Grades);};break;
                case "invoice":description="Таблицы   ·   Стоимость по количеству и цене";localAction=delegate{OpenTables(SheetJob.Invoice);};break;
                case "readings":description="Таблицы   ·   Обработка замеров с графиком";localAction=delegate{OpenTables(SheetJob.Readings);};break;
            }
        }
    }
}
