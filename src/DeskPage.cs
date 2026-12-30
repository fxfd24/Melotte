using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Orbit {
    partial class Island {
        DeskBook agenda;
        bool deskBalloon;
        DeskBook Agenda {get{return agenda??(agenda=checking?new DeskBook():DeskBook.Load(DeskBook.PathName));}}
        bool PersistDesk() {return checking || Agenda.Save(DeskBook.PathName);}
        DeskTask DueDesk(DateTime utc,bool unseen) {
            return Agenda.tasks.Where(t=>t.Due(utc) && (!unseen || !t.announced)).OrderBy(t=>t.due).FirstOrDefault();
        }
        double nextReminder;
        void RemindDesk(double now) {
            if(checking || now<nextReminder || hidden || fullScreen || flight!=null || alarm || hasBanner || dialog) return;
            nextReminder=now+8;
            var item=DueDesk(DateTime.UtcNow,true);
            if(item==null) return;
            if(!expanded) {
                Banner("history","Пора вернуться","Открыть задачу или отложить",13);
                bannerLink=Section.Desk;
            }
            Balloon("Айлби · Пора вернуться","Открой задачу в Атлейре или отложи напоминание.");
            deskBalloon=true;
            item.announced=true;PersistDesk();
            nextReminder=now+44;
            if(InSettings && center.Current==Section.Desk) center.ReminderArrived();
        }
        sealed partial class Center {
            enum DeskStep { List, Create, Windows, Address, Timer, Custom, Resume, Delete }
            DeskStep deskStep;
            DeskTask task;
            DeskPlace[] windowChoices;
            string deskHint;
            int windowPage;
            bool choosingTime;
            void LeaveDesk() {
                task=null;windowChoices=null;deskStep=DeskStep.List;deskHint=null;choosingTime=false;
            }
            void DeskShow(DeskStep next,string hint=null) {
                deskStep=next;deskHint=hint;Page(Section.Desk,false);
            }
            internal void ReminderArrived() {
                if(deskStep==DeskStep.List) DeskShow(DeskStep.List);
            }
            bool DeskBack() {
                switch(deskStep) {
                    case DeskStep.List:return false;
                    case DeskStep.Create: LeaveDesk();DeskShow(DeskStep.List);break;
                    case DeskStep.Delete: DeskShow(DeskStep.Resume);break;
                    case DeskStep.Custom: DeskShow(DeskStep.Timer);break;
                    case DeskStep.Timer: if(choosingTime) DeskShow(DeskStep.Resume);else DeskShow(DeskStep.Create);break;
                    case DeskStep.Windows:case DeskStep.Address:DeskShow(DeskStep.Create);break;
                    default:LeaveDesk();DeskShow(DeskStep.List);break;
                }
                return true;
            }
            void DeskPage() {
                Heading("Мои задачи",null);
                if(host.Agenda.Broken) {
                    Paragraph(body,7,140,345,120,"Не удалось прочитать задачи этого профиля. Файл сохранён без изменений.",16);return;
                }
                switch(deskStep) {
                    case DeskStep.List: DeskList();break;
                    case DeskStep.Create: DeskCreate();break;
                    case DeskStep.Address: DeskAddress();break;
                    case DeskStep.Windows: DeskWindows();break;
                    case DeskStep.Custom: DeskCustom();break;
                    case DeskStep.Timer: DeskTime();break;
                    case DeskStep.Resume: DeskResume();break;
                    case DeskStep.Delete:
                        Paragraph(body,5,52,348,102,"Удалить задачу «"+task.name+"» вместе с напоминанием?",18,UI.White);
                        Paragraph(body,5,152,350,76,"Окна, файлы и папки останутся на месте.",15);
                        Btn(body,0,244,170,"Отмена",delegate{DeskBack();},true,null,43);
                        Btn(body,180,244,180,"Удалить задачу",DeleteDesk,false,amber,43);break;
                }
                if(!String.IsNullOrEmpty(deskHint)) Paragraph(body,5,472,349,48,deskHint,13.3,amber);
            }
            void DeskList() {
                var list=host.Agenda.tasks;
                var now=DateTime.UtcNow;
                if(list.Count==0) {
                    UI.Panel(body,0,5,360,197,22,card);
                    UI.Put(body,UI.Icon("history",40,cyan),20,25);
                    UI.Text(body,"Продолжить позже",17,84,330,23,UI.White,true);
                    Paragraph(body,17,125,325,68,"Собери окна, папки и ссылки. Айлби напомнит вернуться, когда тебе удобно.",15);
                    Btn(body,0,218,360,"Сохранить задачу",StartDesk,true,null,47);
                    Paragraph(body,5,292,350,105,"Ничего не закроется. Ссылки и папки можно открыть после перезапуска. К окну можно вернуться, пока оно открыто.",14.5);
                    return;
                }
                int y=0;
                foreach(var entry in list.OrderByDescending(t=>t.Due(now)).ThenBy(t=>t.due==0?Int64.MaxValue:t.due)) {
                    var item=entry;
                    Entry(y,item.Due(now)?"timer":"history",item.name,item.Time(now)+(item.places.Count>0?"   ·   Объектов "+item.places.Count:""),
                        delegate {task=item;DeskShow(DeskStep.Resume);},item.Due(now)?amber:cyan,57);
                    y+=64;
                }
                if(list.Count<6) Btn(body,0,y+8,360,"Новая задача",StartDesk,true,null,44);
                else Paragraph(body,4,406,350,61,"Уже шесть задач. Удали завершённую, чтобы добавить следующую.",14);
            }
            void StartDesk() {task=new DeskTask{name=""};choosingTime=false;DeskShow(DeskStep.Create);}
            void DeskCreate() {
                Heading("Новая задача",null);
                UI.Text(body,"На чём остановился?",4,0,350,17,UI.White,true);
                var field=InputField(0,32,360,47,"Название задачи",58,task.name);
                field.TextChanged+=delegate {task.name=field.Text;};
                UI.Text(body,"Что вернуть",4,97,350,14,UI.Grey,true);
                if(task.places.Count==0)
                    Paragraph(body,4,135,349,68,"Можно оставить только напоминание. Для возврата к работе добавь нужные окна, папки или ссылки.",14);
                for(int i=0;i<task.places.Count;i++) {
                    var place=task.places[i];int y=123+36*i;
                    UI.Put(body,UI.Icon(place.Icon,18,cyan),8,y+9);
                    var t=UI.Text(body,place.Label,38,y+6,262,14.5,UI.White);
                    t.ToolTip=place.value;t.IsHitTestVisible=true;
                    UI.Symbol(body,319,y,34,"close","Убрать "+place.Label,delegate {task.places.Remove(place);DeskShow(DeskStep.Create);},UI.Grey);
                }
                bool more=task.places.Count<6;
                Btn(body,0,346,110,"Окно",ChooseWindow,false,cyan,39).IsEnabled=more;
                Btn(body,119,346,117,"Папка",ChooseDeskFolder,false,cyan,39).IsEnabled=more;
                Btn(body,245,346,115,"Ссылка",delegate {DeskShow(DeskStep.Address);},false,cyan,39).IsEnabled=more;
                Btn(body,0,403,360,"Продолжить позже",delegate {
                    task.name=task.name.Trim();
                    if(task.name=="") task.name=task.places.Count>0?task.places[0].Label:"Вернуться к работе";
                    if(task.name.Length>58) task.name=task.name.Substring(0,58).TrimEnd();
                    if(!task.Safe) {DeskShow(DeskStep.Create,"Проверь название и выбранные элементы.");return;}
                    DeskShow(DeskStep.Timer);
                },true,null,46);
                if(deskHint==null) Paragraph(body,5,472,350,47,"Список сохранится только в твоём профиле Windows.",13.3);
            }
            void ChooseWindow() {
                windowPage=0;
                if(!host.checking) windowChoices=DesktopActions.OpenDesks();
                else windowChoices=new[]{new DeskPlace{kind="window",handle=17,pid=31,started=11,value="Блокнот"}};
                DeskShow(DeskStep.Windows);
            }
            void DeskWindows() {
                Heading("Выбери окно",null);
                Paragraph(body,5,5,350,70,"Вижу только названия программ. Документы и текст окон не читаю. Закрытые окна заново не запускаю.",14.3);
                if(windowChoices.Length==0) Paragraph(body,5,118,350,76,"Нет подходящих окон. Можно добавить папку или ссылку.",15,UI.White);
                int y=87;
                foreach(var entry in windowChoices.Skip(windowPage*6).Take(6)) {
                    var place=entry;
                    string number=windowChoices.Count(x=>x.value==place.value)>1?"  ·  окно "+(1+Array.IndexOf(windowChoices,place)):"";
                    Btn(body,0,y,360,place.value+number,delegate {
                        DeskShow(DeskStep.Create,task.Add(place)?null:"Уже в списке или нет места.");
                    },false,null,44);
                    y+=52;
                }
                Btn(body,0,420,116,"Назад",delegate {DeskBack();},false,null,41);
                Btn(body,124,420,105,"Раньше",delegate {windowPage--;DeskShow(DeskStep.Windows);},false,null,41).IsEnabled=windowPage>0;
                Btn(body,237,420,123,"Дальше",delegate {windowPage++;DeskShow(DeskStep.Windows);},false,null,41).IsEnabled=windowChoices.Length>(windowPage+1)*6;
            }
            void ChooseDeskFolder() {
                if(host.checking) return;
                host.dialog=true;
                try {
                    using(var box=new System.Windows.Forms.FolderBrowserDialog {Description="Выбери папку на этом ПК",ShowNewFolderButton=false}) {
                        if(box.ShowDialog()!=System.Windows.Forms.DialogResult.OK) return;
                        DeskShow(DeskStep.Create,task.Add(new DeskPlace{kind="folder",value=box.SelectedPath})?null:"Выбери другую папку на этом ПК.");
                    }
                } finally {host.dialog=false;}
            }
            void DeskAddress() {
                Heading("Ссылка",null);
                Paragraph(body,3,6,350,70,"Вставь ссылку с https://. Не добавляй одноразовые коды или ссылки для входа.",15);
                var box=InputField(0,90,360,112,"Ссылка HTTPS",1024,"",true);
                var hint=Paragraph(body,3,281,350,73,"",14,amber);
                Btn(body,0,221,146,"Назад",delegate {DeskBack();},false,null,43);
                Btn(body,155,221,205,"Добавить",delegate {
                    if(task.Add(new DeskPlace{kind="link",value=box.Text.Trim()})) DeskShow(DeskStep.Create);
                    else hint.Text="Нужна новая ссылка https:// без пароля и нестандартного порта.";
                },true,null,43);
            }
            void DeskTime() {
                Heading("Айлби",null);
                UI.Panel(body,0,5,360,147,20,card);
                UI.Text(body,"Продолжить позже",17,22,327,14.4,cyan,true);
                Paragraph(body,17,52,326,78,"Когда напомнить тебе о задаче «"+task.name+"»?",18,UI.White);
                int[] values={15,60};
                for(int i=0;i<2;i++) {
                    int minutes=values[i];
                    Btn(body,183*i,169,176,minutes==15?"Через 15 минут":"Через час",delegate {SaveDesk(minutes);},true,null,47);
                }
                Btn(body,0,228,360,"Выбрать время",delegate {DeskShow(DeskStep.Custom);},false,null,45);
                Btn(body,0,282,360,"Без напоминания",delegate {SaveDesk(0);},false,null,45);
                Paragraph(body,5,352,348,103,"Напомню в островке. Если компьютер спит или Атлейра закрыта, покажу задачу при возвращении. Обычный таймер не изменится.",14);
            }
            void DeskCustom() {
                Heading("Время",null);
                Paragraph(body,3,14,350,71,"Введи время на часах, например 18:30. Если оно уже прошло, напомню завтра.",15);
                var field=InputField(0,98,360,50,"Время в формате ЧЧ:ММ",5,DateTime.Now.AddHours(2).ToString("HH:mm"));
                var hint=Paragraph(body,3,240,350,60,"",14,amber);
                Btn(body,0,168,126,"Назад",delegate {DeskBack();},false,null,42);
                Btn(body,135,168,225,"Напомнить",delegate {
                    var local=DateTime.Now;
                    DateTime parsed;
                    if(!DateTime.TryParseExact(field.Text.Trim(),new[]{"H:mm","HH:mm"},System.Globalization.CultureInfo.InvariantCulture,
                        System.Globalization.DateTimeStyles.None,out parsed)) {hint.Text="Нужны часы и минуты, например 09:15.";return;}
                    DateTime when=local.Date+parsed.TimeOfDay;
                    if(when<=local) when=when.AddDays(1);
                    SaveDesk(0,when.ToUniversalTime());
                },true,null,42);
            }
            void SaveDesk(int minutes,DateTime? when=null) {
                var store=host.Agenda.tasks;
                bool created=!store.Contains(task);
                if(created) store.Add(task);
                long old=task.due;bool seen=task.announced;
                task.Schedule(DateTime.UtcNow,minutes);
                if(when.HasValue) task.due=when.Value.Ticks;
                if(!host.PersistDesk()) {
                    if(created) store.Remove(task);
                    task.due=old;task.announced=seen;
                    DeskShow(DeskStep.Timer,"Не удалось сохранить задачу. Проверь свободное место.");return;
                }
                LeaveDesk();DeskShow(DeskStep.List);
            }
            void DeleteDesk() {
                int index=host.Agenda.tasks.IndexOf(task);
                host.Agenda.tasks.RemoveAt(index);
                if(!host.PersistDesk()) {
                    host.Agenda.tasks.Insert(index,task);DeskShow(DeskStep.Delete,"Не удалось сохранить изменение.");return;
                }
                LeaveDesk();DeskShow(DeskStep.List);
            }
            void DeskResume() {
                Heading("Вернуться",null);
                Paragraph(body,3,0,352,60,task.name,19,UI.White);
                UI.Text(body,task.Time(DateTime.UtcNow),4,62,350,14,cyan,true);
                if(task.places.Count==0) Paragraph(body,5,118,345,100,"Ничего открывать не нужно. Вернись к работе или перенеси напоминание на другое время.",15);
                int y=97;
                foreach(var place in task.places) {
                    var target=place;
                    string label=place.kind=="window"?"К окну  ·  "+place.value:place.value;
                    if(label.Length>42) label=label.Substring(0,40)+"…";
                    var b=Btn(body,0,y,360,label,delegate {OpenPlace(target);},false,null,39);
                    UI.Name(b,"Перейти · "+target.value);y+=45;
                }
                Btn(body,0,379,173,"Напомнить позже",delegate {choosingTime=true;DeskShow(DeskStep.Timer);},false,cyan,42);
                Btn(body,183,379,177,"Завершить",delegate {DeskShow(DeskStep.Delete);},false,null,42);
                Btn(body,0,430,360,"Все задачи",delegate {DeskBack();}).Foreground=UI.Grey;
            }
            void OpenPlace(DeskPlace place) {
                if(host.checking || task==null || !task.places.Contains(place) || !place.Safe) return;
                if(place.kind=="link" && !Confirm("Открыть в браузере?\n"+place.value,"Переход к задаче")) return;
                bool launched=false;host.dialog=true;
                try {launched=place.Open();}
                finally {host.dialog=false;}
                if(!launched) DeskShow(DeskStep.Resume,"Окно уже закрыто или объект недоступен. Другие элементы остались в списке.");
                else if(task.Due(DateTime.UtcNow)) {task.Schedule(DateTime.UtcNow,0);host.PersistDesk();DeskShow(DeskStep.Resume);}
            }
        }
    }
}
