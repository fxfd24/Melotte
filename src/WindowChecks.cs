using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Input;

namespace Orbit {
    partial class Island {
        void CheckPermit() {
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
            app.Started++;Assert(open.Review(goal,grant) && blocked(open),"Reused window ID");app.Started--;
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
            view.Title="Другое окно";Assert(blocked(click) && blocked(send),"Switched destination");view.Title=title;
            field.Key="replaced";Assert(blocked(click) && blocked(send),"Changed field");field.Key="f";
            field.Value+=" ";Assert(blocked(click) && blocked(send) && !plan().Options.Any(a=>a.Op==Operation.Enter),
                "Even a trailing space invalidates the grant");field.Value=literal;
            grant.Record(send);
            Assert(blocked(send) && blocked(click) && !grant.DraftCleared(view),"A send attempt is terminal");
            field.Value="";Assert(grant.DraftCleared(view),"Cleared editor checked in the original window");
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
