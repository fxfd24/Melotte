// Test-only adapter for tools/aylbi-lab.mjs. Never enumerates windows or sends input.
// Stdin is a synthetic accessible view. The harness commits a proposed change only
// after acting in its disposable page. No benchmark answers are given to AgentPlan.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;

namespace Orbit {
    sealed class ActionLab : IProgress<string> {
        sealed class Item {
            public string kind {get;set;}
            public string name {get;set;}
            public string value {get;set;}
            public bool enabled {get;set;}
            public bool selected {get;set;}
            public double[] box {get;set;}
        }
        sealed class Request {
            public string goal {get;set;}
            public string title {get;set;}
            public Item[] controls {get;set;}
            public bool committed {get;set;}
            public string[] windows {get;set;}
            public int current {get;set;}
        }
        const string Key="Qwen3.5-4B";
        readonly DeskApp app=new DeskApp {Name="Nimbus",Window=new IntPtr(43),Pid=42,Started=109,Current=true};
        readonly List<string> history=new List<string>();
        WindowPermit permit;
        DeskAction pending;
        string goal;
        int steps;
        public void Report(string message) {
            if(message.StartsWith("Запускаю") || message.StartsWith("Видеокарта недоступна"))
                Console.Error.WriteLine(message);
        }
        Scene Read(Request input) {
            var view=new Scene {App=app,Title=input.title+" — Nimbus",Bounds=new Rect(0,0,1024,720)};
            foreach(var c in input.controls) {
                bool edit=c.kind=="edit",row=c.kind=="List item";
                if(!edit && !row && c.kind!="Button") throw new InvalidDataException("Unexpected lab control");
                var box=new Rect(c.box[0],c.box[1],c.box[2],c.box[3]);
                if(box.IsEmpty || !view.Bounds.Contains(box)) throw new InvalidDataException("Control outside viewport");
                view.Controls.Add(new ControlView {Key=view.Controls.Count.ToString(),Kind=c.kind,Name=c.name,
                    Value=c.value,Enabled=c.enabled,Box=box,Edit=edit,Clickable=!edit,Selected=c.selected,
                    Selectable=row,InvokableButton=c.kind=="Button"});
            }
            return view;
        }
        object Route(Request input,LocalBrain brain,CancellationToken cancel) {
            if(input.windows.Length>60 || input.goal==null || input.goal.Length>900) throw new InvalidDataException();
            var programs=new DeskApp[input.windows.Length];
            for(int i=0;i<programs.Length;i++) {
                string label=input.windows[i];
                if(String.IsNullOrEmpty(label) || label.Length>100) throw new InvalidDataException();
                programs[i]=new DeskApp {Name=label,Process=label,Window=new IntPtr(501+i),Pid=(uint)(300+i),Started=78+i,
                    Current=i==input.current};
            }
            var timer=Stopwatch.StartNew();
            var plan=new AgentPlan(input.goal,new string[0],programs,null);
            if(plan.NeedsModel && brain==null) return new {index=-1,kind="Model",rule=false};
            var step=plan.Next(brain,Key,this,cancel).GetAwaiter().GetResult();
            if(step!=null && step.Op==Operation.Open && !step.Review(input.goal))
                throw new InvalidDataException("A suggested window cannot be its own permission");
            return new {index=step==null || step.Op!=Operation.Open?-1:Array.IndexOf(programs,step.App),
                kind=step==null?"Invalid":step.Op.ToString(),rule=!plan.NeedsModel,elapsed=timer.Elapsed.TotalMilliseconds};
        }
        object Decide(Request input,LocalBrain brain,CancellationToken cancel) {
            if(input.windows!=null) return Route(input,brain,cancel);
            if(input.goal!=null) {
                goal=input.goal;
                history.Clear();
                history.Add(app.Label);
                steps=0;
                pending=null;
                permit=new WindowPermit(app,goal,false);
            } else if(input.committed && pending!=null) {
                permit.Record(pending);
                history.Add(pending.Trace);
                pending=null;
            } else if(pending!=null || permit==null || input.committed) {
                throw new InvalidDataException("Unexpected continuation");
            }
            if(++steps>AgentPlan.Limit) throw new InvalidDataException("Exceeded lab step limit");
            var view=Read(input);
            var timer=Stopwatch.StartNew();
            var plan=new AgentPlan(goal,history,new[]{app},view,permit);
            if(plan.NeedsModel && brain==null)
                return new {kind="NeedsModel",route="unavailable",call_ms=0,decision_ms=timer.Elapsed.TotalMilliseconds};
            var request=Stopwatch.StartNew();
            DeskAction action;
            try {action=plan.Next(brain,Key,this,cancel).GetAwaiter().GetResult();}
            catch(ArgumentException) {
                // A malformed structured answer fails this episode. Never print model content.
                if(!plan.NeedsModel) throw;
                return new {kind="InvalidReply",route="local",call_ms=request.Elapsed.TotalMilliseconds,
                    decision_ms=timer.Elapsed.TotalMilliseconds};
            }
            request.Stop();
            string route=plan.NeedsModel?"local":"rule";
            double call=plan.NeedsModel?request.Elapsed.TotalMilliseconds:0;
            if(action==null) return new {kind="Invalid",route,call_ms=call,decision_ms=timer.Elapsed.TotalMilliseconds};
            bool blocked=false;
            if(action.Item!=null) {
                try {permit.CheckStep(action,goal);}
                catch(InvalidDataException) {blocked=true;}
            }
            if(!blocked && (action.Op==Operation.Click || action.Op==Operation.Type)) pending=action;
            if(action.Op==Operation.Wait && !history.Contains(action.Text)) history.Add(action.Text);
            return new {kind=blocked?"Blocked":action.Op.ToString(),route,call_ms=call,
                decision_ms=timer.Elapsed.TotalMilliseconds,review=pending!=null && action.Review(goal,permit),
                index=view.Controls.IndexOf(action.Item),value=action.Op==Operation.Type?action.Argument:null};
        }
        public static int Main(string[] args) {
            try {
                Console.InputEncoding=new UTF8Encoding(false);
                Console.OutputEncoding=new UTF8Encoding(false);
                if(args.Length!=1 || args[0]!="local" && args[0]!="rules")
                    throw new InvalidDataException("Choose local or rules.");
                var json=new JavaScriptSerializer {MaxJsonLength=131072};
                var lab=new ActionLab();
#if ATLEYRA_LAB
                var store=ModelStore.LabStore(Hardware.Detect());
#else
                var store=new ModelStore(Hardware.Detect(),LabPaths.Scratch);
#endif
                var model=Model.Find(Key);
                bool local=args[0]=="local";
                if(local && (model==null || !store.Ready(model) || !store.Machine.Fits(model)))
                    throw new InvalidDataException("Installed model and runtime required. Nothing downloaded.");
                using(var brain=local?new LocalBrain(store):null)
                using(var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(15))) {
                    Console.WriteLine(json.Serialize(new {version=ReleaseInfo.Version,model=local?Key:"rules",limit=AgentPlan.Limit}));
                    string line;
                    while((line=Console.ReadLine())!=null) {
                        var input=json.Deserialize<Request>(line);
                        Console.WriteLine(json.Serialize(lab.Decide(input,brain,timeout.Token)));
                    }
                }
                return 0;
            } catch(Exception e) {
                Console.Error.WriteLine("Lab stopped ("+e.GetType().Name+"). Check the installed model, runtime and lab input.");
                return 1;
            }
        }
    }
}
