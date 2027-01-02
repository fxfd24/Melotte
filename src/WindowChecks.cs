using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Input;

namespace Orbit {
    partial class Island {
        void CheckMessageRequests() {
            CheckWindowRouting();
            CheckNamedTab();
            const string heart="\u2764\ufe0f";
            foreach(var text in new[]{
                "Отправь "+heart+" в чат с Нико в иеридиане",
                "В Меридиане отправь Нико "+heart,
                "Отправь в чат с Нико "+heart,
                "Отправить "+heart+" Нико",
                "Отправь «"+heart+"» в чат с Нико в Meridian",
                "Открой в Меридиане чат с Нико и отправь сообщение "+heart,
                "Отправь "+heart+" в чат «Нико»",
                "Send "+heart+" to Нико in Meridian"}) {
                var request=new TaskText(text);
                Assert(request.ExactDraft && request.Send && request.Recipient=="Нико" &&
                    request.Payload==heart && request.Payload.Length==2 && !request.Instruction.Contains(heart),"Literal and target in either order");
            }
            var smile=new TaskText("В Примере напиши Нико 👋🏿");
            var phrase=new TaskText("Отправь «Привет, как дела?» в чат с «Роман Север»");
            Assert(!smile.Send && smile.ExactDraft && smile.Payload=="👋🏿" && smile.Recipient=="Нико" &&
                phrase.Send && phrase.ExactDraft && phrase.Recipient=="Роман Север" && phrase.Payload=="Привет, как дела?",
                "Emoji modifiers and literal before a quoted address");
            foreach(string refused in new[]{"Не отправляй Нико ❤️","Отправь ❤️ в чат с Нико или Романом",
                "Отправь ❤️ в чат с Нико и Роман","Отправь ❤️ ему","Отправь ❤️ в Меридиане",
                "Скажи, как отправить Нико ❤️","Отправь ❤️ в чат с Нико, затем открой файл",
                "Отправь ❤️ Нико 👋","Отправь Нико ❤️\u202e","Отправь Нико ❤️\nОтправь ещё"})
                Assert(!new TaskText(refused).ExactDraft,"Unclear or unsafe literal");
            const string goal="Отправь ❤️ в чат с Нико в иеридиане";
            var app=new DeskApp {Name="Meridian",Window=new IntPtr(400),Pid=102,Started=1000};
            var apps=Enumerable.Range(1,65).Select(i=>new DeskApp{Name="Example "+i}).Concat(new[]{app}).ToArray();
            var initial=new AgentPlan(goal,new string[0],apps,null);
            var open=initial.Options.First(a=>a.Op==Operation.Open);
            Assert(DesktopActions.AppScore("Meridian","Меридиане")>DesktopActions.AppScore("Meridian","иеридиане") &&
                DesktopActions.AppScore("Meridian","Иеридиане")>0 && DesktopActions.AppScore("Meridian","Другое")==0 &&
                open.App==app && open.Review(goal) && ApprovalBody(open,goal,"","").Contains(heart),"Suggest app spelling only for review");
            var permit=new WindowPermit(app,goal,false);
            var view=new Scene {App=app,Title=app.Name,Bounds=new Rect(0,0,500,700)};
            var field=new ControlView {Key="s",Kind="edit",Name="Поиск",Edit=true,Enabled=true,Value=""};
            view.Controls.Add(field);
            Func<AgentPlan> plan=()=>new AgentPlan(goal,new string[0],new[]{app},view,permit);
            var search=plan();
            var seek=search.Decode(search.Options.Single(x=>x.Op==Operation.Type).Id+"\n"+heart);
            Assert(seek.Argument=="Нико" && !seek.Review(goal,permit),"Target only in search");
            view.Title="Ника @ Example";field.Name="Сообщение…";
            Assert(!plan().Options.Any(c=>c.Op==Operation.Type),"Never autocorrect a recipient");
            view.Title="Нико @ Example";
            var type=plan();
            var write=type.Decode(type.Options.Single(x=>x.Op==Operation.Type).Id+"\nзамена");
            Assert(!write.Review(goal,permit) && write.Argument==heart,"Emoji is never regenerated");
            permit.CheckStep(write,goal);permit.Record(write);
            field.Value="\u2764";
            Assert(permit.CheckedDraft(view)==null && !plan().Options.Any(c=>c.Op==Operation.Enter),"Selector removed");
            field.Value=heart;
            var submit=plan().Options.Single(c=>c.Op==Operation.Enter);
            string review=ApprovalBody(submit,goal,"","",permit);
            Assert(submit.Review(goal,permit) && review.Contains("Нико") && review.Contains(heart),"Review the exact recipient and message");
        }
        void CheckNamedTab() {
            const string goal="Открой вкладку «Архив»";
            foreach(var text in new[]{goal,"Переключись на вкладку Архив","Switch to tab \"Архив\"","Выбери вкладку «Архив»."})
                Assert(new TaskText(text).RequestedTab=="Архив" && new TaskText(text).DirectDesktop(false),
                    "One named tab is an explicit task");
            foreach(var text in new[]{"Удали вкладку Архив","Переключись на Архив","Открой вкладку «Архив» и нажми Enter",
                "Открой вкладку Архив или Адреса","Открой вкладку «Пароль»","Открой вкладку Архив?","Открой вкладку «Pay»",
                "Открой вкладку «Папка» вместо «Работа»","Switch to tab Archive then send","Покажи вкладку Архив"})
                Assert(new TaskText(text).RequestedTab=="","No tab permission for a different action");
            var app=new DeskApp {Name="Journal",Window=new IntPtr(81),Pid=42,Started=1000,Current=true};
            var apps=new[]{new DeskApp {Name="Архив",Window=new IntPtr(42),Pid=70,Started=1234},app};
            var access=new AgentPlan(goal,new string[0],apps,null).Options.Single();
            Assert(access.App==app && access.Review(goal) && !access.OpensOnly(goal),"Use the previous window, not a homonymous app");
            var permit=new WindowPermit(app,goal,false);
            var page=new Scene {App=app,Title="Заметки",Bounds=new Rect(0,0,500,310)};
            var item=new ControlView {Key="1",Kind="Tab",ParentKey="Tabs",Name="Архив",Tab=true,Clickable=true,
                Selectable=true,Enabled=true,Box=new Rect(5,5,100,34)};
            page.Controls.Add(item);
            Func<DeskAction> next=()=>new AgentPlan(goal,new string[0],apps,page,permit).Options.Single();
            var action=next();
            Assert(action.Op==Operation.Click && action.Item==item && !action.Review(goal,permit) &&
                action.Review(goal,new WindowPermit(app,goal,false,false)) && action.Review("Другая задача",permit),
                "Tab selection only for the granted task");
            item.Tab=false;
            Assert(next().Op==Operation.Stop && action.Review(goal,permit),"An ordinary button cannot stand in for a tab");
            item.Tab=true;page.Truncated=true;
            Assert(next().Op==Operation.Stop,"Require a complete view");
            page.Truncated=false;
            page.Controls.Add(new ControlView {Name=item.Name,Tab=true});
            Assert(next().Op==Operation.Stop,"Reject duplicate titles");
            page.Controls.RemoveAt(1);
            permit.CheckStep(action,goal);permit.Record(action);
            Assert(next().Op==Operation.Stop && action.Review(goal,permit),"Never select again after an unverified transition");
            item.Selected=true;
            Assert(next().Op==Operation.Done && next().Observed,"Verify the exact selected tab");
            item.ParentKey="OtherTabs";
            Assert(next().Op==Operation.Stop,"A different tab strip cannot satisfy the task");
        }
        void CheckWindowRouting() {
            CheckFieldGroup();
            var one=new DeskApp {Name="Sirius",Process="Sirius",Window=new IntPtr(120),Pid=5,Started=9};
            var two=new DeskApp {Name="Astra",Process="Astra",Window=new IntPtr(121),Pid=7,Started=10,Current=true};
            var apps=new[]{one,two};
            var none=new string[0];
            foreach(var phrase in new[]{"Открой Sirius","Переключись на Сириус","Open the app Sirius"}) {
                var plan=new AgentPlan(phrase,none,apps,null);
                var action=plan.Options.Single();
                Assert(new TaskText(phrase).JustActivate(one) && !new TaskText(phrase).JustActivate(two) &&
                    !plan.NeedsModel && action.App==one && action.Review(phrase),"Activation needs one explicit confirmation");
            }
            foreach(var phrase in new[]{"Покажи поиск в Sirius","Открой Sirius и нажми «Привет»","Открой меню в Sirius",
                "Открой Sirius?","Не открывай Sirius"})
                Assert(!new TaskText(phrase).JustActivate(one),"Do not stop after activating a window for a longer task");
            foreach(var phrase in new[]{"Где находится Париж?","Что такое Sirius?","Напиши код кнопки",
                "Как открыть Sirius?","Открой пример кода","Открой файл","Открой Sirius?",
                "«Открой Sirius»","Отмени","Поясни, как нажать кнопку","Не открывай Sirius","Да"})
                Assert(!new TaskText(phrase).DirectDesktop(false),"Examples, questions and declines cannot prepare a window");
            const string goal="Открой проигрыватель";
            var studio=new DeskApp {Name="Ocean Studio",Window=new IntPtr(70),Started=16,Pid=200};
            var substitute=new AgentPlan("Покажи меню в Mountain Studio",none,new[]{studio},null);
            Assert(substitute.NeedsModel && substitute.SelectedWindow("OPEN1").Op==Operation.Ask &&
                !DesktopActions.ConflictingProduct(new TaskText("Открой Ocaen Studio"),studio) &&
                !DesktopActions.ConflictingProduct(new TaskText("Открой Ocean Studio"),studio),
                "A common product category must not override a different brand");
            var editor=new AgentPlan("Открой фоторедактор",none,apps,null).SelectedWindow("OPEN1");
            Assert(editor.OpensOnly("Открой фоторедактор") && editor.Review("Открой фоторедактор") &&
                AuthorizeLabel(editor,"Открой фоторедактор")=="Открыть" &&
                !editor.OpensOnly("Открой настройки фоторедактора") &&
                !editor.OpensOnly("Открой фоторедактор и найди палитру"),
                "Translated app request ends on activation, without reading the first screen");
            foreach(var phrase in new[]{"В этом окне покажи кнопку поиска","В текущем окне, найди значок лупы",
                "In this window, show me the search button","Айлби, в активном окне покажи меню"}) {
                var target=new AgentPlan(phrase,none,new[]{one,two},null);
                Assert(PictureRequest.FromChat(new TaskText(phrase)) && !target.NeedsModel &&
                    target.Options.Single().App==two,"An explicit foreground instruction can precede the request");
            }
            var query=new AgentPlan(goal,none,apps,null);
            Assert(query.NeedsModel && query.SelectedWindow("OPEN2").App==two &&
                query.SelectedWindow("OPEN2").Review(goal) && query.SelectedWindow("OPEN0").Op==Operation.Ask,
                "Only a current option can be proposed");
            var second=new DeskApp {Name="Sirius",Process="Sirius",Window=new IntPtr(143),Pid=5,Started=9};
            var many=apps.Concat(Enumerable.Range(1,60).Select(i=>new DeskApp {Name="Example "+i})).Concat(new[]{second}).ToArray();
            Assert(new AgentPlan("Открой Sirius",none,many,null).Options.Single().Op==Operation.Ask &&
                new AgentPlan(goal,none,many,null).SelectedWindow("OPEN1").Op==Operation.Ask,
                "Duplicates outside the model budget remain ambiguous");
            var json=new System.Web.Script.Serialization.JavaScriptSerializer();
            string[] codes={"OPEN1","OPEN2"};
            Assert(LocalBrain.OneMatch(json,@"{""matches"":[""OPEN2""]}",codes)=="OPEN2","A unique code survives decoding");
            foreach(var response in new[]{"","{}","{",@"{""matches"":[]}",@"{""matches"":null}",@"{""matches"":""OPEN1""}",
                @"{""matches"":[""OPEN1"",""OPEN2""]}",@"{""matches"":[""OPEN3""]}",
                @"{""matches"":[""OPEN1""],""command"":""run""}"})
                Assert(LocalBrain.OneMatch(json,response,codes)=="","Invalid choices cannot open a program");
        }
        void CheckFieldGroup() {
            var app=new DeskApp {Name="Cumulus",Process="Cumulus",Pid=99,Started=77,Window=new IntPtr(60)};
            const string goal="Заполни город «Тверь» и серию «40»";
            var a=new ControlView {Name="Город",Key="a",Kind="edit",Enabled=true,Edit=true,Value="",Box=new Rect(5,5,220,35)};
            var b=new ControlView {Name="Серия",Key="b",Kind="edit",Enabled=true,Edit=true,Value="",Box=new Rect(5,50,220,35)};
            var page=new Scene {App=app,Title="Форма",Bounds=new Rect(0,0,500,300)};
            page.Controls.Add(b);page.Controls.Add(a);
            var grant=new WindowPermit(app,goal,false);
            Func<DeskAction> next=()=>new AgentPlan(goal,new string[0],new[]{app},page,grant).Options.Single();
            Func<DeskAction,bool> blocked=proposal=>{
                try {grant.CheckStep(proposal,goal);return false;} catch(InvalidDataException) {return true;}
            };
            foreach(var bad in new[]{"Заполни город «Клин» и пароль «42»","Заполни город «Клин» и серию «2» и отправь",
                "Заполни город «Клин» и город «Пермь»","Заполни пустое «да» и серию «1»"}) {
                var test=new AgentPlan(bad,new string[0],new[]{app},page,new WindowPermit(app,bad,false));
                Assert(test.Options.Single().Op==Operation.Stop,"Never write part of an invalid field group");
            }
            b.Value="занято";Assert(next().Op==Operation.Stop,"Review the entire group before the first write");b.Value="";
            b.Name="Город";Assert(next().Op==Operation.Stop,"Duplicate names block the group");b.Name="Серия";
            page.Truncated=true;Assert(next().Op==Operation.Stop,"No partial field group");page.Truncated=false;
            var first=next();
            Assert(first.Item==a && first.Argument=="Тверь" && first.Review(goal,grant) && !blocked(first) &&
                grant.FieldReview(first) && ApprovalBody(first,goal,"","",grant).Contains("Серия  ·  «40»"),
                "Confirm the values of all fields at once");
            bool declined=false;
            try {DesktopActions.Act(first,false,goal,System.Threading.CancellationToken.None,grant);}
            catch(InvalidOperationException) {declined=true;}
            Assert(declined && grant.CompletedFields==0 && !grant.HasDraft && next().Review(goal,grant),
                "Declining a group grants no rights");
            grant.Record(first);
            Assert(next().Op==Operation.Stop,"Do not move ahead until the first value has been observed");
            a.Value="Тверь";
            var second=next();
            Assert(second.Item==b && second.Argument=="40" && !second.Review(goal,grant) && !blocked(second) &&
                blocked(new DeskAction {Op=Operation.Enter,View=page,Item=b}) &&
                blocked(new DeskAction {Op=Operation.Type,View=page,Item=b,Argument="41"}),
                "Only the next exact value is allowed, never Enter");
            a.Value="Другая строка";
            Assert(blocked(second) && next().Op==Operation.Stop,"Reject changes to earlier fields");
            a.Value="Тверь";b.Key="new";
            Assert(blocked(second),"Reject new control with the same label");
            b.Key="b";page.Title="Другая форма";Assert(blocked(second),"Reject another form");page.Title="Форма";
            grant.Record(second);b.Value="40";
            Assert(next().Op==Operation.Done && next().Observed && blocked(second),"Both exact values observed without retry or submit");
            a.Value="Тверь ";Assert(next().Op==Operation.Stop,"Check every value even after the last step");
        }
        void CheckCompoundMessage() {
            const string goal="Надо открыть мр на моем пк, найти чат с нико и отправить ей смайлик ❤️";
            const string heart="\u2764\ufe0f";
            var text=new TaskText(goal);
            Assert(text.Addressed && text.ExactDraft && text.Send && text.Recipient=="нико" &&
                text.Payload==heart && text.ApplicationHint=="мр","Compound request with short app name");
            foreach(string valid in new[]{
                "Открой МР, найди чат с Нико и отправь ей смайлик ❤️",
                "Айлби, нужно открыть МР на моём ПК, найти чат «Нико» и отправить туда ❤️",
                "В МР найди чат с Нико и отправь ему ❤️",
                "Открой приложение МР и найди там чат с Нико, отправь ❤️",
                "Открой МР и отправь Нико ❤️",
                "Открой в МР Нико и отправь туда ❤️",
                "Открой МР, найди там Нико и отправь туда ❤️",
                "Открой «Нико» в МР и отправь в этот чат ❤️",
                "Найди в МР чат «Нико» и отправь ей «❤️»"}) {
                var t=new TaskText(valid);
                Assert(t.ExactDraft && t.Send && TaskText.Same(t.Recipient,"Нико") &&
                    t.Payload==heart && t.ApplicationHint=="МР","Recognize one quoted addressee: "+valid);
            }
            foreach(string invalid in new[]{
                "Открой МР и отправь ей смайлик ❤️", "Найди чат с ней и отправь ей ❤️",
                "Найди чат с Нико или Левой и отправь ей ❤️", "Открой МР и в Примере найди чат с Нико и отправь ей ❤️",
                "Не надо открыть МР, найти чат с Нико и отправить ей ❤️",
                "Открой МР, найди чат с Нико и не отправляй ей ❤️", "Найди чат с Нико, отправь ему ❤️ и ещё раз",
                "Найди чат с Нико и отправь Роману ❤️","В МР найди чат с Нико и отправь ей ❤️\u202e",
                "Как открыть МР, найти чат с Нико и отправить ей смайлик ❤️?",
                "Открой в МР и отправь туда ❤️", "Открой в приложении МР и отправь туда ❤️",
                "Открой в МР чат и отправь туда ❤️", "Найди её и отправь туда ❤️",
                "Открой МР и отправь туда ❤️", "Открой в МР Нико и отправь ему ❤️",
                "Найди чат с Нико, удали его и отправь ❤️"}) {
                Assert(!new TaskText(invalid).ExactDraft,"Refuse indirect, negated or ambiguous instructions: "+invalid);
            }
            Assert(text.AcceptsClarification("Нико") && text.AcceptsClarification("МР") && text.AcceptsClarification("да") &&
                !text.AcceptsClarification("Нет") && !text.AcceptsClarification("В другой чат") &&
                !text.AcceptsClarification("Отправь Роману ❤️") && !text.AcceptsClarification("не отправляй") &&
                new TaskText("Не отправляй Нико ❤️").UnclearSymbol && new TaskText("Отправь ему ❤️").UnclearSymbol,
                "A clarification cannot silently change the original addressee or intent");
            var app=new DeskApp {Name="Meridian Desktop",Window=new IntPtr(430),Pid=11,Started=1000};
            var apps=Enumerable.Range(1,67).Select(i=>new DeskApp{Name="Example "+i}).Concat(new[]{app}).ToArray();
            var initial=new AgentPlan(goal,new string[0],apps,null);
            Assert(initial.Options.First(c=>c.Op==Operation.Open).App==app &&
                DesktopActions.AppScore("Meridian","мр")>0 &&
                DesktopActions.AppScore("Meridian","мр")<DesktopActions.AppScore("MR","мр") &&
                DesktopActions.AppScore("Moon Radar","мр")>0 && DesktopActions.AppScore("Market","хз")==0,
                "App hint affects suggestions, never the authorization");

            var view=new Scene {App=app,Title=AgentPlan.Short("\u200eНико @ \u200eПример (121)",220)};
            var permit=new WindowPermit(app,goal,false);
            var editor=new ControlView {Key="editor",Kind="edit",Name="",Value="",Edit=true,Enabled=true,Focused=true};
            Func<AgentPlan> plan=()=>new AgentPlan(goal,new string[0],apps,view,permit);
            Func<DeskAction,bool> refused=step=>{
                try {permit.CheckStep(step,goal);return false;}catch(InvalidDataException){return true;}
            };
            Assert(permit.Text.AtDestination(view) && permit.ManualReason(view)!=null && permit.WaitForEditor(view),
                "Directional marks in UI labels do not change the addressee; an empty tree is not an editor");
            view.Controls.Add(editor);
            var prompt=plan();
            var type=prompt.Decode(prompt.Options.Single(c=>c.Op==Operation.Type).Id+"\n<3");
            Assert(type.Argument==heart && type.Review(goal,permit) && permit.ConfirmField(type) &&
                !refused(type) && permit.ManualReason(view)==null,"Review the single focused unnamed editor");
            editor.Focused=false;
            Assert(refused(type) && permit.ManualReason(view)!=null && !plan().Options.Any(c=>c.Op==Operation.Type),
                "Lost focus revokes an unnamed field");
            editor.Focused=true;
            view.Truncated=true;Assert(refused(type),"Incomplete view cannot authorize an unknown field");view.Truncated=false;
            editor.Value=null;Assert(refused(type),"Unknown contents are not an empty field");
            editor.Value="Чужой черновик";
            Assert(refused(type) && !permit.ManualReason(view).Contains(editor.Value) && !permit.WaitForEditor(view) &&
                !plan().Prompt.Contains(editor.Value) && !plan().Options.Any(c=>c.Op==Operation.Type),
                "Do not replace an existing message or include its text in the handoff");
            editor.Value="";editor.Visual=true;Assert(refused(type),"Never type in an OCR label");editor.Visual=false;
            editor.Name="Поиск сообщений";
            Assert(refused(type) && !TaskText.Composer(editor),"Never use search as an editor");
            editor.Name="";view.Controls.Add(new ControlView {Key="other",Kind="edit",Name="Комментарий",Value="",Edit=true,Enabled=true});
            Assert(refused(type) && permit.ManualReason(view)!=null,"Multiple possible editors");
            view.Controls.RemoveAt(1);
            view.Title="Николь @ Пример";Assert(refused(type) && !text.AtDestination(view),"No typo expansion for people");
            view.Title="Нико @ Пример";
            foreach(string name in new[]{"Написать сообщение…","Поле ввода сообщения","Message input","Type a message…","Write a message"}) {
                editor.Name=name;
                Assert(!refused(type) && !type.Review(goal,permit) && !permit.ConfirmField(type),"Recognize a complete message caption");
            }
            editor.Name="";
            permit.Record(type);editor.Value="\ufffc";
            Assert(permit.CheckedDraft(view)==null && permit.ManualReason(view)==null &&
                !plan().Options.Any(c=>c.Op==Operation.Enter || c.Op==Operation.Type),
                "An embedded object is not proof of an exact emoji. Do not retry");
            editor.Value=heart;
            var submit=plan().Options.Single(c=>c.Op==Operation.Enter);
            Assert(submit.Review(goal,permit) && !refused(submit),"Separate confirmation for the checked draft");
            editor.Name="Новый редактор";Assert(refused(submit),"Same key with a different editor label");editor.Name="";
            editor.Focused=false;Assert(refused(submit),"Anonymous editor lost focus after typing");editor.Focused=true;
            view.Title="Нико @ Другой профиль";Assert(refused(submit),"Account changed before submission");
            view.Title="Нико @ Пример";permit.Record(submit);
            Assert(refused(submit) && permit.ManualReason(view)==null,"No replay or copy fallback after submit");
        }
        void CheckPermit() {
            CheckMessageRequests();CheckCompoundMessage();
            const string goal="Открой в Примере чат «Роман Север» и отправь сообщение «Встрееча в 12, жду!»";
            const string person="Роман Север",literal="Встрееча в 12, жду!";
            var app=new DeskApp {Name="Пример",Window=new IntPtr(100),Pid=200,Started=1000};
            var grant=new WindowPermit(app,goal,false);
            var view=new Scene {App=app,Title=app.Name,Bounds=new Rect(0,0,500,700)};
            var field=new ControlView {Edit=true,Enabled=true,Name="Поиск",Key="f",Value=""};
            var row=new ControlView {DataRow=true,Selected=true,Enabled=true,Clickable=true,Selectable=true,
                Activates=true,Name=person,Key="r",Box=new Rect(0,50,430,48)};
            view.Controls.Add(field);
            var other=new ControlView {Enabled=true,Clickable=true,Name="Подтвердить",Key="c"};
            view.Controls.Add(other);
            Func<AgentPlan> plan=()=>new AgentPlan(goal,new string[0],new[]{app},view,grant);
            Func<DeskAction,bool> blocked=step=>{
                try {grant.CheckStep(step,goal);return false;}catch(InvalidDataException){return true;}
            };
            Assert(grant.Text.Send && grant.Text.ExactDraft && grant.Text.Payload==literal &&
                grant.Text.Recipient==person && !grant.Text.Named("Встрееча"),"Literal stays out of destination matching");
            Assert(!new TaskText(goal.Replace("и отправь","и не отправь")).ExactDraft &&
                !new TaskText("Только напиши в чат «Роман Север» сообщение «Отправь документ»").Send &&
                !new TaskText("Найди «Пример» и введи «Текст»").ExactDraft &&
                !new TaskText("Напиши в чат «Роман» сообщение «Два\nслова»").ExactDraft,"Bounded quoting and negation");
            var list=plan();
            var seek=list.Decode(list.Options.Single(a=>a.Op==Operation.Type).Id+"\n"+literal);
            Assert(seek.Argument==person && !seek.Review(goal,grant) && seek.Review(goal,null) &&
                !list.Options.Any(a=>a.Op==Operation.Click),"Only named search under scoped permission");
            view.Controls.Add(row);
            var choose=plan();
            var open=choose.Options.Single(a=>a.Op==Operation.Click);
            Assert(open.Item==row && !open.Review(goal,grant) && open.Review(goal+"!",grant) &&
                !choose.Options.Any(a=>a.Op==Operation.Enter || a.Op==Operation.Type || a.Op==Operation.Done),
                "A highlighted list entry can be opened, never treated as proof");
            view.Truncated=true;Assert(open.Review(goal,grant),"Incomplete list must ask");view.Truncated=false;
            view.Controls.Add(new ControlView {Key="s",Name=person,DataRow=true,Clickable=true,Enabled=true});
            Assert(open.Review(goal,grant) && !plan().Options.Any(a=>a.Op==Operation.Click),"Same-name rows");
            view.Controls.RemoveAt(view.Controls.Count-1);
            view.Visual=true;Assert(!grant.Bound(view,goal),"No implicit image access");view.Visual=false;
            app.Started++;Assert(open.Review(goal,grant) && blocked(open),"Reused window ID");
            bool stopped=false;
            try {plan();} catch(InvalidDataException) {stopped=true;}
            Assert(stopped,"Stale window cannot produce another model prompt");
            app.Started--;
            var wrong=new WindowPermit(app,goal,false,false);
            Assert(open.Review(goal,wrong),"Clarifications cannot reuse the original grant");
            Assert(ControlView.RowName(person+", 12:00, Личный текст")==person &&
                ControlView.RowName(person+"\nЛичный текст")==person &&
                ControlView.RowName("Север, Роман")=="Север, Роман","Discard structured preview only");
            view.Controls.Clear();view.Controls.Add(other);
            field.Name="Сообщение...";view.Controls.Add(field);
            string title=person+" @ Пример";
            view.Title=person+"ов @ Пример";
            Assert(!plan().Options.Any(a=>a.Op==Operation.Type || a.Op==Operation.Enter),"Reject title prefix");
            view.Title=person+" — Группа";
            Assert(!grant.Text.AtDestination(view),"A longer name with a dash is not proof");
            view.Title=title;
            var compose=plan();
            var enterText=compose.Decode(compose.Options.Single(a=>a.Op==Operation.Type).Id+"\nВстреча в 12, жду!");
            Assert(enterText.Argument==literal && !enterText.Review(goal,grant) && !blocked(enterText),"Write the user's exact quote");
            field.Value=" ";Assert(enterText.Review(goal,grant),"Never overwrite whitespace");field.Value="";
            view.Controls.Add(new ControlView {Key="f2",Enabled=true,Edit=true,Name="Сообщение…",Value=""});
            Assert(enterText.Review(goal,grant) && !plan().Options.Any(a=>a.Op==Operation.Type),"Ambiguous fields");
            view.Controls.RemoveAt(view.Controls.Count-1);
            var unrelated=new DeskAction {Op=Operation.Click,Item=new ControlView {Name="Отправить",Enabled=true,Clickable=true},View=view};
            Assert(blocked(unrelated),"No submission of a pre-existing draft");
            grant.Record(enterText);
            field.Value=literal;
            other.Name="Отправить";
            var last=plan();
            var click=last.Options.Single(a=>a.Op==Operation.Click);
            var send=last.Options.Single(a=>a.Op==Operation.Enter);
            string preview=ApprovalBody(send,goal,"","",grant);
            Assert(preview.Contains(person) && preview.Contains(literal) && grant.CheckedDraft(view)==field &&
                send.Review(goal,grant) && click.Review(goal,grant) && !blocked(send) && !blocked(click) && blocked(enterText),
                "Review exact destination and draft, no second write");
            view.Controls.Add(new ControlView {Key="also",Enabled=true,Edit=true,Name="Сообщение…",Value=""});
            Assert(blocked(send) && blocked(click) && !plan().Options.Any(c=>c.Op==Operation.Enter),
                "Another message editor appeared after typing");
            view.Controls.RemoveAt(view.Controls.Count-1);
            var detached=new DeskAction {Op=Operation.Click,Item=new ControlView {Name="Отправить",Enabled=true,Clickable=true},View=view};
            Assert(blocked(detached),"A matching caption outside the current control list is never sufficient");
            field.Name="Поиск";Assert(blocked(send) && blocked(click),"Editor changed to search");
            field.Name="Поле ввода сообщения";Assert(blocked(send) && blocked(click),"Editor changed after typing");
            field.Name="Сообщение...";view.Truncated=true;
            Assert(grant.CheckedDraft(view)==null,"Incomplete views cannot prove a draft");view.Truncated=false;
            view.Title="Другое окно";Assert(blocked(click) && blocked(send),"Switched destination");view.Title=title;
            field.Key="replaced";Assert(blocked(click) && blocked(send),"Changed field");field.Key="f";
            field.Value+=" ";Assert(blocked(click) && blocked(send) && !plan().Options.Any(a=>a.Op==Operation.Enter),
                "Even a trailing space invalidates the grant");field.Value=literal;
            grant.Record(send);
            Assert(blocked(send) && blocked(click) && !grant.DraftCleared(view),"A send attempt is terminal");
            field.Value="";Assert(grant.DraftCleared(view),"Cleared editor checked in the original window");
            field.Name="Комментарий";Assert(!grant.DraftCleared(view),"A replacement field is not a cleared draft");
            Assert(FreshReturn(false,ModifierKeys.None,true,true) && !FreshReturn(true,ModifierKeys.None,true,true) &&
                !FreshReturn(false,ModifierKeys.Control,true,true) && !FreshReturn(false,ModifierKeys.None,false,true) &&
                !FreshReturn(false,ModifierKeys.None,true,false),"One fresh Enter on an active enabled card only");
        }
        void CheckAgentDisplay() {
            var screen=new Rect(-1920,-50,1920,1080);
            foreach(double scale in new[]{1.0,1.25,1.5,2}) {
                var strips=AgentEdge.Strips(screen,scale);
                var edge=strips[0].Height;
                Assert(strips.Length==4 && strips.All(p=>screen.Contains(p)) &&
                    strips.Sum(p=>p.Width*p.Height)==screen.Width*screen.Height-(screen.Width-2*edge)*(screen.Height-2*edge),
                    "Four perimeter strips without a desktop surface");
            }
            var crop=new Rect(-1990,120,105,24);
            Assert(DesktopActions.VisibleRow(screen,crop) && !DesktopActions.VisibleRow(screen,new Rect(0,0,500,40)) &&
                !DesktopActions.VisibleRow(screen,new Rect(-700,1400,12,25)) &&
                screen.Contains(AgentOverlay.Target(screen,crop,false)) && crop.Contains(AgentOverlay.Target(screen,crop,true)),
                "Visible row budget and clipped high-DPI pointer on a secondary display");
            bool stopped=false;
            try {AgentOverlay.Target(screen,new Rect(600,-200,80,30),false);}catch(InvalidDataException){stopped=true;}
            Assert(stopped,"No target on disconnected monitor");
        }
    }
}
