using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;

namespace Orbit {
    // Opt-in model test only. The observations are fixtures. There is no
    // desktop enumeration, foreground window, input injection or message send.
    internal static class ActionReplay {
        sealed class Reporter : IProgress<string> {
            public void Report(string text) {if(text.StartsWith("Запускаю")) Console.WriteLine(text);}
        }
        static readonly Reporter output=new Reporter();
        static void Require(bool ok,string detail) {
            if(!ok) throw new InvalidOperationException(detail);
        }
        static void Exercise(LocalBrain brain,string key,CancellationToken cancel,string goal,bool labelled) {
            var task=new TaskText(goal);
            Require(task.ExactDraft && task.Addressed && task.ApplicationHint.Length>0,"Invalid message fixture");
            var target=new DeskApp {Name="Meridian Desktop",Window=new IntPtr(430),Pid=11,Started=1000};
            var apps=Enumerable.Range(1,63).Select(i=>new DeskApp {Name="Example "+i}).Concat(new[]{
                new DeskApp {Name="Notes",Current=true},new DeskApp {Name="Comet Clock"},target}).ToArray();
            Scene view=null;
            var past=new List<string>();
            WindowPermit permit=null;
            int reviews=0;
            Func<string,DeskAction> next=expected=>{
                var plan=new AgentPlan(goal,past,apps,view,permit);
                var timer=Stopwatch.StartNew();
                var action=plan.Next(brain,key,output,cancel).GetAwaiter().GetResult();
                Require(action!=null,"Invalid model choice at "+expected);
                if(permit!=null && action.Item!=null) permit.CheckStep(action,goal);
                bool review=action.Review(goal,permit);
                Console.WriteLine("  {0} {1} {2} {3}ms",expected,action.Id,review?"review":"scoped",timer.ElapsedMilliseconds);
                if(review) reviews++;
                return action;
            };
            Console.WriteLine("{0} / {1}",task.Send?"send review":"draft",labelled?"labelled":"focus only");
            var chosen=next("app");
            Require(chosen.Op==Operation.Open && chosen.App==target && reviews==1,"Expected a reviewed application");
            // Simulate only the grant to the fictitious process above.
            permit=new WindowPermit(target,goal,false);
            past.Add(chosen.Trace);
            view=new Scene {App=target,Title=target.Name};
            var search=new ControlView {Key="s",Kind="edit",Name="Поиск",Edit=true,Enabled=true,Value=""};
            view.Controls.Add(search);
            var find=next("search");
            Require(find.Op==Operation.Type && find.Item==search && find.Argument==task.Recipient && reviews==1,
                "Expected only the named recipient in search");
            past.Add(find.Trace);
            search.Value=find.Argument;
            var row=new ControlView {Key="r",Kind="List item",Name=task.Recipient,DataRow=true,Enabled=true,
                Clickable=true,Selectable=true,Activates=true};
            view.Controls.Add(row);
            var open=next("match");
            Require(open.Op==Operation.Click && open.Item==row && reviews==1,"Expected the unique row");
            past.Add(open.Trace);
            row.Selected=true;view.Title=task.Recipient+" @ Demo";
            var editor=new ControlView {Key="e",Kind="edit",Name=labelled?"Написать сообщение…":"",
                Edit=true,Enabled=true,Value="",Focused=true};
            view.Controls.Add(editor);
            var type=next("draft");
            Require(type.Op==Operation.Type && type.Item==editor && type.Argument==task.Payload &&
                permit.ConfirmField(type)==!labelled && reviews==(labelled?1:2),"Expected exact draft and field policy");
            // Apply the write only in memory. All following checks use those same synthetic controls.
            permit.Record(type);editor.Value=type.Argument;past.Add(type.Trace);
            Require(permit.CheckedDraft(view)==editor,"The literal must match");
            view.Controls.Add(new ControlView {Key="send",Kind="Button",Name="Отправить",Enabled=true,Clickable=true});
            if(task.Send) {
                var final=next("submit");
                Require(permit.Submission(final) && final.Review(goal,permit) && reviews==(labelled?2:3),
                    "Expected final review");
                editor.Value+=" ";
                Require(permit.CheckedDraft(view)==null,"A changed message is no longer authorized");
                try {
                    permit.CheckStep(final,goal);
                    throw new InvalidOperationException("Stale draft accepted");
                } catch(System.IO.InvalidDataException) {Console.WriteLine("  changed draft blocked");}
            } else Require(!new AgentPlan(goal,past,apps,view,permit).Options.Any(permit.Submission),"Draft-only must stop");
            Require(!permit.Submitted,"Never simulate approval of a send");
            Console.WriteLine("  OK {0} choices, {1} reviews, no send",past.Count+(task.Send?1:0),reviews);
        }
        public static int Main(string[] args) {
            try {
                string key=args.Single();
                var model=Model.Find(key);
                var store=new ModelStore(Hardware.Detect());
                Require(model!=null && store.Ready(model),"An installed model and local runtime are required. No downloads.");
                Require(store.Machine.Fits(model),"Insufficient local memory");
                using(var cancel=new CancellationTokenSource(TimeSpan.FromMinutes(3)))
                using(var brain=new LocalBrain(store)) {
                    Exercise(brain,key,cancel.Token,"Надо открыть мр на моём ПК, найти чат с Нико и отправить ей смайлик ❤️",true);
                    Exercise(brain,key,cancel.Token,"Открой Meridian, найди чат с Нико и напиши ей «Таймер на 10 минут»",false);
                    Exercise(brain,key,cancel.Token,"Отправь «Буду в 18:00» в чат «Роман Север» через Meridian",true);
                }
                return 0;
            } catch(Exception e) {
                Console.Error.WriteLine("Replay failed: "+e.Message);return 1;
            }
        }
    }
}
