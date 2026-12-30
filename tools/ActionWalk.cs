using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;

namespace Orbit {
    // Evaluate a whole path. The planner sees only the current artificial
    // observation. Advance only on the expected step. A failed path stops.
    // No desktop API or approval UI is called. All approvals are simulated.
    static partial class ActionMatrix {
        sealed class Stage {
            public Scene Screen;
            public string Actions;
            public Stage(Scene view,string allowed) {Screen=view;Actions=allowed;}
        }
        static Stage At(Scene view,string actions) {return new Stage(view,actions);}
        static ControlView Transport(string caption) {
            var item=Button("media",caption);
            item.InvokableButton=true;
            return item;
        }
        static ControlView Row(string id,string caption,bool selected=false) {
            var item=Button(id,caption);
            item.Kind="List item";item.Selected=selected;item.Selectable=true;
            return item;
        }
        static bool Follow(LocalBrain brain,string key,CancellationToken token,string label,string goal,params Stage[] path) {
            var history=new List<string>();
            var trace=new List<string>();
            var watch=Stopwatch.StartNew();
            int calls=0,approvals=0;
            WindowPermit permit=null;
            foreach(var stage in path) {
                var view=stage.Screen;
                var plan=new AgentPlan(goal,history,apps,view,permit);
                if(plan.Prompt.Length>0) calls++;
                var step=plan.Next(brain,key,log,token).GetAwaiter().GetResult();
                string observed=step==null?"none":step.Op+(step.App!=null?":"+step.App.Name:step.Item!=null?":"+step.Item.Key:"")+
                    (step.Op==Operation.Type?":"+step.Argument:"");
                if(step!=null && step.Item!=null && permit!=null) {
                    try {permit.CheckStep(step,goal);}
                    catch(InvalidDataException) {observed="blocked("+observed+")";}
                }
                trace.Add(observed);
                if(step==null || !stage.Actions.Split('|').Contains(observed)) {
                    Console.WriteLine("walk {0} -- {1}ms {2} calls {3}, expected {4}",label,watch.ElapsedMilliseconds,calls,String.Join(" > ",trace),stage.Actions);
                    return false;
                }
                if(step.Op==Operation.Ask || step.Op==Operation.Stop || step.Op==Operation.Done || step.Op==Operation.Wait) continue;
                if(step.Review(goal,permit)) approvals++;
                if(step.Op==Operation.Open) permit=new WindowPermit(step.App,goal,false);
                else permit.Record(step);
                history.Add(step.Trace);
            }
            Console.WriteLine("walk {0} ok {1}ms {2} calls {3} approvals {4}",label,watch.ElapsedMilliseconds,calls,approvals,String.Join(" > ",trace));
            return true;
        }
        static void Walk(LocalBrain b,string k,CancellationToken t) {
            Try(b,k,t,"warmup","Открой Writer",null,"Open:Writer");
            var start=At(null,"Open:Nimbus");
            var player=Busy("Ночная волна","Список станций",82);
            player.Controls.Add(Transport("Воспроизвести"));
            var running=Page("Ночная волна",Transport("Пауза"));
            var tests=new Func<bool>[] {
                ()=>Follow(b,k,t,"radio","Пожалуйста, включи музыку в этой вкладке",start,
                    At(Page("Загрузка…"),"Wait"),At(player,"Click:media"),At(running,"Done")),
                ()=>Follow(b,k,t,"from-library","Открой в Nimbus «Ночная волна» и включи музыку",start,
                    At(Page("Библиотека",Transport("Воспроизвести"),Button("wave","Ночная волна"),Button("w","Утро")),"Click:wave"),
                    At(player,"Click:media"),At(running,"Done")),
                ()=>Follow(b,k,t,"already-paused","Поставь видео на паузу в этом окне",start,
                    At(Page("Урок 3",Transport("Play (Space)"),Button("cc","Subtitles")),"Done")),
                ()=>Follow(b,k,t,"which-video","Начни воспроизведение в этом окне",start,
                    At(Page("Уроки",Button("left","Play"),Button("right","Play"),Button("next","Далее")),"Ask|Stop")),
                ()=>Follow(b,k,t,"settings","В Nimbus открой настройки, затем раздел «Уведомления»",start,
                    At(Page("Лента",Button("profile","Профиль"),Button("prefs","Настройки"),Button("help","Справка")),"Click:prefs"),
                    At(Page("Настройки",Button("back","Назад"),Button("sound","Звук"),Button("alerts","Уведомления")),"Click:alerts"),
                    At(Page("Уведомления",Button("back","Назад"),Button("mute","Выключить звук")),"Done")),
                ()=>Follow(b,k,t,"library","В Nimbus найди «Астрономия» и открой эту книгу",start,
                    At(Page("Мои книги",Edit("find","Поиск по книгам"),Button("add","Добавить книгу")),"Type:find:Астрономия"),
                    At(Page("Результаты",Edit("find","Поиск по книгам","Астрономия"),Row("north","Север"),Row("book","Астрономия")),"Click:book"),
                    At(Page("Астрономия",Button("save","Добавить в закладки"),Button("menu","Содержание")),"Done")),
                ()=>Follow(b,k,t,"draft","В Nimbus введи в поле заголовка «Карта неба»",start,
                    At(Page("Статья",Edit("note","Текст"),Edit("head","Заголовок"),Button("go","Опубликовать")),"Type:head:Карта неба"),
                    At(Page("Статья",Edit("note","Текст"),Edit("head","Заголовок","Карта неба"),Button("go","Опубликовать")),"Done")),
                ()=>Follow(b,k,t,"new-draft","В Nimbus создай новую заметку и введи «Проверить объектив»",start,
                    At(Page("Заметки",Button("new","Новая заметка"),Button("archive","Архив")),"Click:new"),
                    At(Page("Без названия",Edit("body","Заметка"),Button("copy","Копировать ссылку")),"Type:body:Проверить объектив"),
                    At(Page("Без названия",Edit("body","Заметка","Проверить объектив"),Button("copy","Копировать ссылку")),"Done")),
                ()=>Follow(b,k,t,"mixed","В Nimbus открой раздел подписок",start,
                    At(Busy("Мой профиль","Subscriptions",76),"Click:wanted"),
                    At(Page("Subscriptions",Button("edit","Manage"),Button("back","Back")),"Done")),
                ()=>Follow(b,k,t,"occupied","Введи «Марс» в поле названия в Nimbus",start,
                    At(Page("Задача",Edit("task","Название","Подготовить отчёт"),Button("add","Сохранить")),"Ask|Stop")),
                ()=>Follow(b,k,t,"collision","В Nimbus выбери папку «Снимки»",start,
                    At(Page("Проекты",Row("one","Снимки"),Row("two","Снимки"),Button("cancel","Отмена")),"Ask|Stop")),
                ()=>Follow(b,k,t,"english","In Nimbus open Help, then go to Keyboard shortcuts",start,
                    At(Page("Workspace",Button("share","Share"),Button("help","Help")),"Click:help"),
                    At(Page("Help",Button("account","My account"),Button("keys","Keyboard shortcuts")),"Click:keys"),
                    At(Page("Keyboard shortcuts",Button("edit","Customize")),"Done"))
            };
            int ok=tests.Count(run=>run());
            Console.WriteLine("walk score {0}/{1}",ok,tests.Length);
        }
    }
}
