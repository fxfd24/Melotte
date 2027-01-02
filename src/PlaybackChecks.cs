using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;

namespace Orbit {
    partial class Island {
        static ControlView TransportControl(string key,string name) {
            return new ControlView {Key=key,Kind="Button",Name=name,Enabled=true,Clickable=true,InvokableButton=true,
                Box=new Rect(240,125,80,35)};
        }
        static bool Refused(WindowPermit permit,DeskAction action,string task) {
            try {permit.CheckStep(action,task);return false;}
            catch(InvalidDataException){return true;}
        }
        void CheckPlaybackTasks() {
            Assert(ControlView.TabName("Север - Memory usage - 20.6 MB")=="Север" &&
                ControlView.TabName("Альфа - Использование памяти - 31,7 МБ")=="Альфа" &&
                ControlView.TabName("Север - Memory usage - 20.6 MB - 2")!="Север" &&
                ControlView.TabName("Север - 21 MB")!="Север","Drop only a final numeric tab resource counter");
            var app=new DeskApp{Name="Nimbus",Window=new IntPtr(21),Pid=42,Started=101,Current=true};
            var apps=new[]{new DeskApp{Name="Другой плеер"},app};
            const string task="Включи музыку";
            var scene=new Scene {App=app,Title="Орбита — Nimbus",Bounds=new Rect(0,0,800,600)};
            var permit=new WindowPermit(app,task,false);
            Func<AgentPlan> plan=()=>new AgentPlan(task,new string[0],apps,scene,permit);
            var choose=new AgentPlan(task,new string[0],apps,null).Options.Single();
            Assert(choose.App==app && choose.Review(task,null) && ApprovalNote(choose,task).Contains("один раз"),
                "The current window is only a suggestion. A new task must be reviewed");
            foreach(var same in new[]{"Включи музыку в этой вкладке","Поставь на паузу на текущей странице","Play music in this tab",
                "Пожалуйста, включи музыку в этом окне","Please, play music in this tab"}) {
                var intent=PlaybackGoal.Read(same);
                Assert(intent!=null && intent.UseForeground && intent.Destination(app)=="" &&
                    new AgentPlan(same,new string[0],apps,null).Options.Single().App==app,"Name of the current tab is not a new destination");
            }
            foreach(var byTab in new[]{"Открой вкладку „Радио“ и включи музыку","Включи музыку на вкладке Радио","Open tab Радио and play music"}) {
                var intent=PlaybackGoal.Read(byTab);
                var request=new AgentPlan(byTab,new string[0],apps,null).Options.Single();
                Assert(intent!=null && intent.UseForeground && intent.Destination(app)=="радио" && request.App==app &&
                    request.Review(byTab,null),"A named tab stays in the foreground window until approved");
            }
            Assert(!PlaybackGoal.Read("Открой вкладку Радио в Nimbus и включи музыку").UseForeground,
                "Keep an explicitly named host");
            app.Current=false;
            Assert(new AgentPlan(task,new string[0],apps,null).Options.Single().Op==Operation.Ask,"Do not guess the player");
            app.Current=true;
            for(int i=0;i<80;i++) scene.Controls.Add(TransportControl("extra"+i,"Подборка "+i));
            var play=TransportControl("main","Воспроизвести");
            scene.Controls.Add(play);
            var start=plan().Options.Single();
            Assert(start.Item==play && start.Op==Operation.Click && !start.Review(task,permit) && start.Review(task,null) &&
                start.Review(task+"!",permit) && !Refused(permit,start,task),"Unique player beyond the prompt, scoped to one task");
            Assert(start.Review(task,new WindowPermit(app,task,false,false)),"Clarification cannot extend playback approval");
            foreach(var text in new[]{"Не включай музыку","Открой музыку","Включи музыку и удали всё",
                "Напиши «Включи музыку»","Купи и слушай","Открой радио, но не включай музыку","Play music or pause"}) {
                var other=new WindowPermit(app,text,false);
                Assert(other.Playback==null && start.Review(text,other),"No implied playback");
            }
            var wrong=TransportControl("other","Play");
            scene.Controls.Add(wrong);
            Assert(start.Review(task,permit) && Refused(permit,start,task) && plan().Options.Single().Op==Operation.Ask,
                "Two equivalent playback controls never authorize a guess");
            var back=TransportControl("before","Предыдущая песня");
            var forward=TransportControl("after","Следующая песня");
            play.Name="Воспроизведение";play.ParentKey=back.ParentKey=forward.ParentKey="controls";
            wrong.ParentKey="individual";
            back.Box=new Rect(130,126,72,32);forward.Box=new Rect(350,123,72,36);
            scene.Controls.Add(back);scene.Controls.Add(forward);
            var track=new DeskAction {Op=Operation.Click,Item=wrong,View=scene};
            Assert(plan().Options.Single().Item==play && !start.Review(task,permit) && Refused(permit,track,task),
                "Prefer one player strip, never an individual card with the same caption");
            forward.Box=new Rect(319,126,72,32);
            Assert(plan().Options.Single().Item==play,"One-pixel rounding of adjacent browser controls");
            forward.Box=new Rect(316,126,72,32);
            Assert(plan().Options.Single().Op==Operation.Ask,"Overlapping controls cannot prove a player strip");
            forward.Box=new Rect(330,158,72,32);
            Assert(plan().Options.Single().Op==Operation.Ask,"Adjacent rows must not be joined");
            forward.Box=new Rect(330,126,72,32);
            forward.ParentKey="different";
            Assert(plan().Options.Single().Op==Operation.Ask,"Neighbor in a different group is not evidence");
            scene.Controls.Remove(back);scene.Controls.Remove(forward);
            play.Name="Воспроизвести";play.ParentKey=null;
            scene.Controls.Remove(wrong);
            scene.Truncated=true;Assert(start.Review(task,permit),"Incomplete view requires review");scene.Truncated=false;
            scene.Visual=true;Assert(start.Review(task,permit),"No implicit image access");scene.Visual=false;
            play.InvokableButton=false;Assert(start.Review(task,permit),"No automatic coordinate fallback");play.InvokableButton=true;
            play.Enabled=false;Assert(start.Review(task,permit) && plan().Options.Single().Op==Operation.Wait,"Disabled");play.Enabled=true;
            var original=play.Box;play.Box=new Rect(-45,-100,12,9);
            Assert(start.Review(task,permit),"Out-of-window control");play.Box=original;
            var fake=TransportControl("other","Play and pay");
            Assert(PlaybackGoal.Role(fake)==0,"No partial label match");
            fake.Name="Пауза";fake.DataRow=true;Assert(PlaybackGoal.Role(fake)==0,"Track titles are not player controls");
            bool cancelled=false;
            try {plan().Next(null,null,null,new CancellationToken(true)).GetAwaiter().GetResult();}
            catch(OperationCanceledException){cancelled=true;}
            Assert(cancelled,"Stop also cancels a fast local decision");
            app.Started++;
            Assert(Refused(permit,start,task) && start.Review(task,permit),"Same handle, different process");
            app.Started--;
            permit.Record(start);
            Assert(plan().Options.Single().Op==Operation.Wait && Refused(permit,start,task),"Delayed response must not toggle twice");
            var another=TransportControl("new","Pause");
            another.Box=new Rect(10,10,35,20);
            scene.Controls.Remove(play);scene.Controls.Add(another);
            Assert(plan().Options.Single().Op==Operation.Wait,"An unrelated button is not evidence");
            scene.Controls.Remove(another);scene.Controls.Add(TransportControl("main","Пауза"));
            var done=plan().Options.Single();
            Assert(done.Observed && done.Op==Operation.Done && done.Argument.Contains("Пауза"),"Post-action state was checked");
            permit=new WindowPermit(app,task,false);
            Assert(plan().Options.Single().Op==Operation.Done,"Do not pause an already playing item");
            const string pause="Поставь музыку на паузу";
            var hold=new WindowPermit(app,pause,false);
            Assert(!new AgentPlan(pause,new string[0],apps,scene,hold).Options.Single().Review(pause,hold),
                "Separate pause task");
            const string visit="Открой в Nimbus Радио и включи музыку";
            var nav=new WindowPermit(app,visit,false);
            scene.Controls.Clear();scene.Controls.Add(play);
            var link=TransportControl("link","Радио");scene.Controls.Add(link);
            var route=new AgentPlan(visit,new string[0],apps,scene,nav).Options.Single();
            Assert(route.Item==link && route.Review(visit,nav) && Refused(nav,start,visit),"Never start a different page's player");
            var tab=TransportControl("tab","Радио");tab.Tab=tab.Selectable=true;tab.InvokableButton=false;
            scene.Controls.Add(tab);
            var select=new AgentPlan(visit,new string[0],apps,scene,nav).Options.Single();
            Assert(select.Item==tab && !select.Review(visit,nav) && !Refused(nav,select,visit),
                "An exact, unique tab selection is covered by the displayed playback grant");
            scene.Truncated=true;Assert(select.Review(visit,nav),"Incomplete tab list needs review");scene.Truncated=false;
            var duplicate=TransportControl("tab2","Радио");duplicate.Tab=duplicate.Selectable=true;
            scene.Controls.Add(duplicate);
            Assert(select.Review(visit,nav) && new AgentPlan(visit,new string[0],apps,scene,nav).Options.Single().Op==Operation.Ask,
                "Ambiguous tab selection never inherits permission");
            tab.Selected=true;
            scene.Title="Радио — Nimbus";
            Assert(start.Review(visit,nav) && Refused(nav,start,visit) &&
                new AgentPlan(visit,new string[0],apps,scene,nav).Options.Single().Op==Operation.Ask,
                "A matching title cannot disambiguate two identically named tabs");
            tab.Selected=false;
            scene.Title="Орбита — Nimbus";
            scene.Controls.Remove(duplicate);
            var row=TransportControl("other","Радио");row.DataRow=row.Selectable=true;
            scene.Controls.Add(row);
            Assert(new DeskAction {View=scene,Item=row,Op=Operation.Click}.Review(visit,nav),
                "Permission to change tabs and play never selects an unrelated row");
            scene.Controls.Remove(row);
            nav.Record(select);
            Assert(select.Review(visit,nav) && new AgentPlan(visit,new[]{select.Trace},apps,scene,nav).Options.Single().Op==Operation.Wait,
                "One tab selection per playback task");
            tab.Selected=true;
            Assert(new AgentPlan(visit,new[]{select.Trace},apps,scene,nav).Options.Single().Op==Operation.Wait &&
                Refused(nav,start,visit),"An early selection change cannot authorize the previous page's player");
            scene.Title="Радио — Nimbus";
            Assert(new AgentPlan(visit,new[]{select.Trace},apps,scene,nav).Options.Single().Item==play,
                "The requested tab and new title agree");
            scene.Controls.Remove(tab);nav=new WindowPermit(app,visit,false);
            scene.Title="Загрузка…";
            Assert(new AgentPlan(visit,new[]{route.Trace},apps,scene,nav).Options.Single().Op==Operation.Wait,"Wait for navigation");
            scene.Title="Радио — Nimbus";
            var ready=new AgentPlan(visit,new[]{route.Trace},apps,scene,nav).Options.Single();
            Assert(ready.Item==play && !ready.Review(visit,nav),"Act on the requested page after navigation");
            CheckChangingControls(app);
            CheckTaskCompletion(app);
        }
        void CheckTaskCompletion(DeskApp app) {
            var apps=new[]{app};
            var prefs=TransportControl("preferences","Настройки");
            var news=TransportControl("news","Новости");
            var archive=TransportControl("old","Archive");
            var first=new Scene {App=app,Title="Старт"};
            first.Controls.AddRange(new[]{prefs,news,archive});
            var next=new Scene {App=app,Title="Настройки — Браузер"};
            next.Controls.Add(TransportControl("extra","Изменить"));next.Controls.Add(news);
            const string visit="Открой настройки, затем раздел Новости";
            var permit=new WindowPermit(app,visit,false);
            permit.Record(new DeskAction {Op=Operation.Click,View=first,Item=prefs});
            Assert(permit.OpenedDestination(next)==null && !permit.CheckSection(next),
                "An intermediate section cannot complete a compound task");
            permit.Record(new DeskAction {Op=Operation.Click,View=next,Item=news});
            var final=new Scene {App=app,Title="Новости — Браузер"};
            final.Controls.Add(TransportControl("share","Поделиться"));
            Assert(new AgentPlan(visit,new string[0],apps,final,permit).Options.Single().Op==Operation.Done,
                "Stop after reaching the final named section");
            final.Truncated=true;
            Assert(permit.OpenedDestination(final)==null,"Never certify an incomplete page");
            const string translate="Открой раздел архива";
            var translation=new WindowPermit(app,translate,false);
            translation.Record(new DeskAction {Op=Operation.Click,View=first,Item=archive});
            final.Title="Archive";final.Truncated=false;
            var check=new AgentPlan(translate,new string[0],apps,final,translation);
            Assert(check.NeedsModel && check.Options.Count==2 && check.Options.All(x=>x.Op==Operation.Done || x.Op==Operation.Ask),
                "Verify a translated name without access to unrelated buttons");
            const string add="Создай заметку и введи «Мой текст!»";
            var writing=new WindowPermit(app,add,false);
            var blank=new ControlView {Key="note",Kind="edit",Name="Заметка",Edit=true,Enabled=true,Value=""};
            writing.Record(new DeskAction {Op=Operation.Click,View=first,Item=prefs});
            final.Controls.Add(blank);
            var type=new AgentPlan(add,new string[0],apps,final,writing).Options.Single();
            Assert(type.Op==Operation.Type && type.Argument=="Мой текст!" && type.Item==blank && type.Review(add,writing),
                "Offer the exact quoted text for review in the new field");
            writing.Record(type);blank.Value=type.Argument;
            Assert(new AgentPlan(add,new[]{type.Trace},apps,final,writing).Options.Single().Op==Operation.Done,
                "A prior conjunction cannot cause another click after verified writing");
            const string occupied="Введи «Луна» в поле названия";
            var keep=new WindowPermit(app,occupied,false);
            Assert(new AgentPlan(occupied,new string[0],apps,final,keep).Options.Single().Op==Operation.Ask &&
                !new TaskText("Введи «Луна» в поле названия и сохрани").FinalTyping,
                "Handle the quoted text before a field reference without overwriting the field");
            var same=TransportControl("one","Планы");same.DataRow=same.Selectable=true;
            var other=TransportControl("two","Планы");other.DataRow=other.Selectable=true;
            var duplicates=new Scene{App=app,Title="Выбор"};duplicates.Controls.AddRange(new[]{same,other});
            const string choose="Выбери папку «Планы»";
            Assert(new AgentPlan(choose,new string[0],apps,duplicates,new WindowPermit(app,choose,false)).Options.Single().Op==Operation.Ask,
                "A duplicate row name requires clarification");
        }
        void CheckNegativeTasks(DeskApp app) {
            var page=new Scene {App=app,Title="Каталог"};
            var disabled=TransportControl("a","Мои заказы");disabled.Enabled=false;
            var other=TransportControl("b","Удалить заказ");
            page.Controls.Add(disabled);page.Controls.Add(other);
            const string goal="Покажи мои заказы";
            var locked=new WindowPermit(app,goal,false);
            Assert(new AgentPlan(goal,new string[0],new[]{app},page,locked).Options.Single().Op==Operation.Ask,
                "No fallback to a different button or success on an unavailable destination");
            foreach(var text in new[]{"Не открывай заказ","Айлби, пожалуйста, не меняй настройки","Не запускай плеер","Please do not play video","Стоп"}) {
                var grant=new WindowPermit(app,text,false);
                var press=new DeskAction {View=page,Item=other,Op=Operation.Click};
                Assert(new AgentPlan(text,new string[0],new[]{app},null).Options.Single().Op==Operation.Stop &&
                    new AgentPlan(text,new string[0],new[]{app},page,grant).Options.Single().Op==Operation.Stop &&
                    Refused(grant,press,text),"A negative instruction cannot advance through any control");
            }
            Assert(!new TaskText("Введи «Не запускай»").Refusal,"A quoted refusal remains text");
            const string find="Найди «План 42»";
            var search=new ControlView {Key="q",Kind="edit",Name="Поиск",Edit=true,Enabled=true,Value=""};
            page.Controls.Add(search);page.Controls.Add(TransportControl("similar","План 43"));
            var permit=new WindowPermit(app,find,false);
            var type=new AgentPlan(find,new string[0],new[]{app},page,permit).Options.Single();
            Assert(type.Op==Operation.Type && type.Argument=="План 42" && type.Item==search &&
                type.Review(find,permit),"An exact query outranks a near match without expanding typing permission");
            page.Controls.Add(new ControlView {Key="q2",Kind="edit",Name="Search",Edit=true,Enabled=true,Value=""});
            Assert(new AgentPlan(find,new string[0],new[]{app},page,permit).Options.Single().Op==Operation.Ask,
                "Ambiguous search needs clarification");
        }
        void CheckChangingControls(DeskApp app) {
            CheckNegativeTasks(app);
            CheckExplicitTargets(app);
            CheckNavigationEnd(app);
            CheckLabelOnlyView(app);
            CheckPictureGrant();
            const string goal="Перейди к уведомлениям";
            var permit=new WindowPermit(app,goal,false);
            var page=new Scene {App=app,Title="Настройки"};
            var menu=TransportControl("menu","Меню");
            page.Controls.Add(menu);
            for(int i=0;i<80;i++) page.Controls.Add(TransportControl("item"+i,"Карточка "+i));
            permit.Record(new DeskAction{Op=Operation.Click,Item=menu,View=page});
            var alerts=TransportControl("recent","Notifications");
            page.Controls.Add(alerts);
            var next=new AgentPlan(goal,new[]{"Нажать «Меню»"},new[]{app},page,permit);
            Assert(next.NeedsModel && next.Options.Any(o=>o.Item==alerts) && !next.Options.Any(o=>o.Item==menu) &&
                next.Prompt.Contains("[new]") && next.Prompt.Length<1500,"Prioritize new items and suppress unchanged buttons");
            page.Controls.Clear();
            var body=new ControlView {Key="p",Name="Текст",Edit=true,Value="",Enabled=true};
            page.Controls.Add(body);page.Controls.Add(TransportControl("submit","Отправить"));
            const string write="Введи «Сообщение»";
            var writing=new WindowPermit(app,write,false);
            var typed=new DeskAction {Op=Operation.Type,Item=body,View=page,Argument="Сообщение"};
            writing.Record(typed);body.Value=typed.Argument;
            var finish=new AgentPlan(write,new[]{typed.Trace},new[]{app},page,writing).Options.Single();
            Assert(finish.Observed && finish.Op==Operation.Done &&
                Refused(writing,new DeskAction{Op=Operation.Enter,View=page,Item=body},write),"Typing never implies Enter or send");
            body.Value+="!";
            Assert(new AgentPlan(write,new[]{typed.Trace},new[]{app},page,writing).Options.Single().Op==Operation.Stop,
                "A changed field cannot prove the intended text");
        }
        void CheckLabelOnlyView(DeskApp app) {
            const string goal="Открой фильтр";
            var view=new Scene {App=app,Title="Редактор",Visual=true};
            var label=TransportControl("ocr1","Настройки");label.Visual=true;
            view.Controls.Add(label);
            var permit=new WindowPermit(app,goal,true);
            var read=new AgentPlan(goal,new string[0],new[]{app},view,permit);
            Assert(read.Options.Any(a=>a.Op==Operation.Ask) &&
                read.Options.Single(a=>a.Op==Operation.Click).Review(goal,permit),
                "OCR evidence stays uncertain and does not authorize an automatic click");
            Assert(!new WindowPermit(app,goal,false).Bound(view,goal),
                "A text-only grant cannot accept OCR results");
            view.Controls.Clear();
            var empty=new AgentPlan(goal,new string[0],new[]{app},view,permit);
            Assert(!empty.NeedsModel && empty.Options.Single().Op==Operation.Stop &&
                !empty.Options.Single().Observed && empty.Options.Single().Argument.Length>0,
                "Empty OCR cannot propose a click or claim that a task is done");
            view.Title="Загрузка…";
            var loading=new AgentPlan(goal,new string[0],new[]{app},view,permit);
            Assert(!loading.NeedsModel && loading.Options.Single().Op==Operation.Wait,
                "Give a visibly loading window a chance to finish");
            view.Title="Редактор";view.Visual=false;
            Assert(new AgentPlan(goal,new string[0],new[]{app},view,permit).Options.Any(a=>a.Op==Operation.Scan),
                "An empty accessibility tree can still be scanned with consent");
        }
        void CheckExplicitTargets(DeskApp app) {
            var page=new Scene {App=app,Title="Форма"};
            const string click="Нажми «Скачать справку»";
            var first=TransportControl("one","Скачать справку");
            var second=TransportControl("two","СКАЧАТЬ СПРАВКУ");
            page.Controls.AddRange(new[]{first,second});
            Func<string,AgentPlan> plan=s=>new AgentPlan(s,new string[0],new[]{app},page,new WindowPermit(app,s,false));
            Func<string,bool> asks=s=>{var p=plan(s);return !p.NeedsModel && p.Options.Single().Op==Operation.Ask;};
            Assert(asks(click),"Ambiguity must not depend on a safe automatic label");
            page.Controls.Remove(second);
            Assert(plan(click).NeedsModel,"An exact risky label is not a shortcut");
            Assert(asks("Click \"Reference\""),"Missing quoted label needs clarification");
            page.Truncated=true;
            Assert(plan("Click \"Reference\"").NeedsModel,"Partial view cannot prove absence");
            page.Truncated=false;
            var city=new ControlView {Key="town",Kind="edit",Name="Город",Enabled=true,Edit=true,Value=""};
            var note=new ControlView {Key="memo",Kind="edit",Name="Примечание",Enabled=true,Edit=true,Value="",Focused=true};
            page.Controls.Clear();page.Controls.AddRange(new[]{note,city});
            const string write="Введи в поле города «Тверь»";
            var permit=new WindowPermit(app,write,false);
            var proposal=new AgentPlan(write,new string[0],new[]{app},page,permit);
            Assert(!proposal.NeedsModel,"Named field with exact quotation uses a checked proposal");
            var action=proposal.Options.Single();
            Assert(action.Op==Operation.Type && action.Item==city && action.Argument=="Тверь" && action.Review(write,permit),
                "Only propose the named empty field, still require a review");
            permit.Record(action);
            city.Value="Тверь";
            Func<DeskAction> verify=()=>new AgentPlan(write,new[]{action.Trace},new[]{app},page,permit).Options.Single();
            Assert(verify().Op==Operation.Done && verify().Observed,"Check the same named field, no further edits");
            city.Value="Тверь!";
            Assert(verify().Op==Operation.Stop,"Do not repeat or accept modified text");
            Assert(asks(write),"Leave occupied field intact");
            city.Value="";note.Name="Город";
            Assert(asks(write),"Two matching editors require clarification");
            const string reversed="Введи «Киров» в поле города";
            Assert(asks(reversed),"Quotation before duplicate field must also ask");
            note.Name="Область";page.Controls.Remove(city);
            Assert(asks(reversed),"Never substitute a single unrelated field");
            page.Controls.Add(city);
            var exact=plan(reversed);
            Assert(!exact.NeedsModel && exact.Options.Single().Item==city &&
                exact.Options.Single().Argument=="Киров","Reversed quotation also binds to the named field");
            const string create="Создай запись и введи «Киров» в поле города";
            Assert(asks(create),"A pre-existing field cannot prove the requested page change");
            page.Truncated=true;
            Assert(asks(reversed),"A partial observation cannot prove a field is unique");
            Assert(!new TaskText("Введи в поле города и нажми «Сохранить»").FinalTyping,
                "A following command is not part of a field name");
        }
        void CheckNavigationEnd(DeskApp app) {
            var home=new Scene{App=app,Title="Home"};
            var first=TransportControl("prefs","Preferences");home.Controls.Add(first);
            var menu=new Scene{App=app,Title="Preferences — Nimbus"};
            var next=TransportControl("sound","Audio");menu.Controls.Add(next);
            var end=new Scene{App=app,Title="Audio — Nimbus"};
            end.Controls.Add(TransportControl("back","Home"));
            const string goal="Открой параметры, затем настройки звука";
            var permit=new WindowPermit(app,goal,false);
            permit.Record(new DeskAction{View=home,Op=Operation.Click,Item=first});
            Assert(!permit.CheckSection(menu),"The first page is not the final destination");
            permit.Record(new DeskAction{View=menu,Op=Operation.Click,Item=next});
            var check=new AgentPlan(goal,new string[0],new[]{app},end,permit);
            Assert(check.NeedsModel && check.Options.Select(a=>a.Op).SequenceEqual(new[]{Operation.Done,Operation.Ask}),
                "Only assess the translated title, never navigate back while verifying");
            end.Truncated=true;
            Assert(!permit.CheckSection(end),"A partial observation cannot prove navigation");
            end.Truncated=false;
            var other=new WindowPermit(app,"Открой Audio через Preferences",false);
            other.Record(new DeskAction {View=home,Op=Operation.Click,Item=first});
            Assert(other.OpenedDestination(menu)==null && !other.CheckSection(menu) &&
                other.ExpectedSection(menu)=="audio","Do not stop at an intermediate page mentioned last");
            var proposal=new AgentPlan(other.Text.Request,new string[0],new[]{app},menu,other).Options.Single();
            Assert(proposal.Item==next && proposal.Review(other.Text.Request,other),"A section proposal is not permission");
            other.Record(proposal);
            Assert(other.OpenedDestination(end)=="Audio" &&
                NavigationTarget.Parse(new TaskText("Открой Audio через Preferences и сохрани"))==null &&
                NavigationTarget.Parse(new TaskText("Перейди к Audio через Preferences и нажми Enter"))==null,
                "Only a navigation-only task can finish on the final title");
            const string nested="Найди Аккорды на вкладке Audio в разделе Preferences";
            var deep=new WindowPermit(app,nested,false);
            Assert(deep.ExpectedSection(home)=="preferences","Outermost section first");
            deep.Record(new DeskAction {View=home,Op=Operation.Click,Item=first});
            Assert(deep.ExpectedSection(menu)=="audio" && !deep.CheckSection(menu),"Continue to the correct tab");
            deep.Record(new DeskAction {View=menu,Op=Operation.Click,Item=next});
            Assert(deep.ExpectedSection(end)=="аккорды" && !deep.CheckSection(end) &&
                deep.OpenedDestination(end)==null,"A tab is not the final page");
            var page=TransportControl("page","Аккорды");end.Controls.Add(page);
            var last=new AgentPlan(nested,new string[0],new[]{app},end,deep).Options.Single();
            Assert(last.Item==page && last.Review(nested,deep),"No implicit permission for a generic button");
            deep.Record(last);
            Assert(deep.OpenedDestination(new Scene{App=app,Title="Аккорды"})=="Аккорды","Complete on final page");
            Assert(NavigationTarget.Parse(new TaskText("Find melody in the Audio tab in the Media section"))
                .Sections.SequenceEqual(new[]{"media","audio","melody"}),"Section order in English");
            var item=TransportControl("result","Большая Медведица");item.DataRow=true;
            var list=new Scene{App=app,Title="Результаты"};list.Controls.Add(item);
            var detail=new Scene{App=app,Title=item.Name+" — Nimbus"};
            Func<string,string> opened=s=>{
                var p=new WindowPermit(app,s,false);
                p.Record(new DeskAction{View=list,Item=item,Op=Operation.Click});
                return p.OpenedDestination(detail);
            };
            const string find="Найди «Большая Медведица» и открой запись";
            Assert(opened(find)==item.Name && opened(find+" и измени её")==null &&
                opened("Найди «Большая Медведица 2» и открой запись")==null,"Only an exact search destination can finish");
            detail.Title="Результаты";
            Assert(opened(find)==null,"A highlighted result is not an open record");
        }
    }
}
