// An isolated desktop interaction test on a fresh Windows GitHub-hosted runner.
// Only the test's own child process can receive input. No other window is enumerated.
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;

namespace Orbit {
    static class WindowLab {
        const string Sample="Пример 42";
        [STAThread] static int Main(string[] args) {
            if(Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT")!="github-hosted" ||
                Environment.GetEnvironmentVariable("GITHUB_ACTIONS")!="true")
                throw new InvalidOperationException("Run the window lab only on a clean GitHub-hosted runner.");
            if(args.Length==1) return Fixture(args[0]);
            try {
                using(var stop=new CancellationTokenSource(45000)) {
                    var path=typeof(WindowLab).Assembly.Location;
                    var name="WindowLab-"+Guid.NewGuid().ToString("N");
                    var start=new ProcessStartInfo(path,name){UseShellExecute=false,CreateNoWindow=true};
                    using(var child=Process.Start(start)) {
                        try {
                            var id=child.Id;
                            var watch=Stopwatch.StartNew();
                            while(watch.ElapsedMilliseconds<12000) {
                                child.Refresh();
                                if(child.MainWindowTitle==name && child.MainWindowHandle!=IntPtr.Zero) break;
                                Thread.Sleep(125);
                            }
                            if(child.MainWindowTitle!=name || child.MainWindowHandle==IntPtr.Zero) throw new Exception("Test window missing");
                            var app=new DeskApp {Name="WindowLab",Pid=(uint)id,Started=child.StartTime.Ticks,Process=child.ProcessName,Window=child.MainWindowHandle};
                            Thread.Sleep(500);
                            System.Threading.Tasks.Task.Run(()=>Exercise(app,name,stop.Token)).GetAwaiter().GetResult();
                        } finally {
                            if(!child.HasExited) {child.CloseMainWindow();if(!child.WaitForExit(3000)) child.Kill();}
                        }
                    }
                }
                Console.WriteLine("OK: verified UI Automation with an isolated native window");
                BrowserLab.Run();
                Island.CheckNativeLayout();
                return 0;
            } catch(Exception error){Console.Error.WriteLine(error);return 1;}
        }
        static void Exercise(DeskApp app,string title,CancellationToken cancel) {
            const string point="Where is the Apply button?";
            var handle=DesktopActions.RootHint(app.Window);
            var open=DesktopActions.Discover(point,handle,cancel);
            if(handle!=app.Window || open.Length!=1 || !open[0].Current || open[0].Pid!=app.Pid ||
                open[0].Window!=app.Window || open[0].Started!=app.Started || !DesktopActions.StillAvailable(open[0]))
                throw new Exception("Could not retain the foreground fixture");
            if(DesktopActions.Discover(point,IntPtr.Zero,cancel).Length!=0)
                throw new Exception("A lost activation must not authorize a different window");
            var picked=DesktopActions.ForPicker(open,IntPtr.Zero).Single();
            var launch="Открой окно "+app.Process;
            var match=new AgentPlan(launch,new string[0],DesktopActions.Discover(launch,IntPtr.Zero,cancel),null);
            if(match.NeedsModel || match.Options.Count!=1 || match.Options[0].App==null ||
                match.Options[0].App.Window!=app.Window || !match.Options[0].OpensOnly(launch) || !match.Options[0].Review(launch))
                throw new Exception("Could not resolve a named window without the focus hint");
            var access=new AgentPlan(point,new string[0],open,null);
            if(access.NeedsModel || access.Options.Count!=1 || access.Options[0].App!=picked ||
                !access.Options[0].Review(point)) throw new Exception("Window access must be reviewed");
            var inspect=new WindowPermit(picked,point,false);
            var observation=DesktopActions.Observe(picked,false,cancel);
            var found=PictureRequest.NamedControl(inspect,observation,point);
            if(found==null || found.Name!="Apply" || inspect.Vision || inspect.Picture)
                throw new Exception("Expected a visible native button without any capture permission");
            var recycled=new DeskApp {Name=picked.Name,Process=picked.Process,Pid=picked.Pid,Window=picked.Window,Started=picked.Started+1};
            if(DesktopActions.StillAvailable(recycled)) throw new Exception("Stale window identity accepted");
            Console.WriteLine("OK: foreground, missing foreground, window picker, native hint, stale process identity");
            var source=CaptureSource.Windows().SingleOrDefault(w=>w.Name.EndsWith("   ·   "+title,StringComparison.Ordinal));
            if(source==null || !source.Valid()) throw new Exception("Test capture source not found");
            using(var target=new System.Drawing.Bitmap(source.Width,source.Height,System.Drawing.Imaging.PixelFormat.Format32bppArgb)) {
                source.Capture(target);
                Console.WriteLine("OK: PrintWindow returned the isolated fixture");
            }
            var scene=DesktopActions.Observe(app,false,cancel);
            if(scene.Title!=title) throw new Exception("Unexpected title");
            Console.WriteLine("UIA saw "+scene.Controls.Count+" visible controls");
            string goal="Запиши "+Sample;
            var plan=new AgentPlan(goal,new string[0],new[]{app},scene);
            var input=plan.Options.Single(a=>a.Op==Operation.Type && a.Item.Name=="Topic");
            var action=plan.Decode(input.Id+"\n"+Sample);
            if(action==null || !action.Review(goal)) throw new Exception("Text approval missing");
            var stale=plan.Options.Single(a=>a.Op==Operation.Click && a.Item.Name=="Apply");
            bool blocked=false;
            try {DesktopActions.Act(action,false,goal,cancel);} catch(InvalidOperationException) {blocked=true;}
            if(!blocked) throw new Exception("Unapproved action");
            DesktopActions.Act(action,true,goal,cancel);
            Thread.Sleep(450);
            scene=DesktopActions.Observe(app,false,cancel);
            if(!scene.Controls.Any(c=>c.Name=="Topic" && c.Value==Sample)) throw new Exception("Unicode input was not observed.");
            blocked=false;
            try {DesktopActions.Validate(stale,scene);} catch(InvalidDataException){blocked=true;}
            if(!blocked) throw new Exception("Stale approval would be reused");
            plan=new AgentPlan(goal,new[]{action.Trace},new[]{app},scene);
            if(plan.Options.Any(a=>a.Op==Operation.Type)) throw new Exception("Existing field was writable");
            var click=plan.Options.Single(a=>a.Op==Operation.Click && a.Item.Name=="Apply");
            if(!click.Review(goal)) throw new Exception("No review for button");
            DesktopActions.Act(click,true,goal,cancel);
            Thread.Sleep(450);
            scene=DesktopActions.Observe(app,false,cancel);
            if(!scene.Controls.Any(c=>c.Name=="Done")) throw new Exception("Result was not visible");
            Console.WriteLine("OK: visible controls, Unicode, approval, stale state, invoke, observed result");
            // Nothing leaves this process pair. "Send" checks the exact UTF-16
            // sequence in a disposable WPF editor and changes a local label.
            const string heart="\u2764\ufe0f";
            goal="Отправь "+heart+" в чат «"+title+"»";
            var permit=new WindowPermit(app,goal,false);
            var editor=new AgentPlan(goal,new string[0],new[]{app},scene,permit);
            var write=editor.Decode(editor.Options.Single(x=>x.Op==Operation.Type).Id+"\n<3");
            if(write.Argument!=heart || write.Review(goal,permit)) throw new Exception("Bad literal or target");
            DesktopActions.Act(write,false,goal,cancel,permit);
            permit.Record(write);
            Thread.Sleep(450);
            scene=DesktopActions.Observe(app,false,cancel);
            var checkedField=permit.CheckedDraft(scene);
            if(checkedField==null || checkedField.Value!=heart) throw new Exception("Variation selector lost");
            var final=new AgentPlan(goal,new[]{write.Trace},new[]{app},scene,permit);
            var submit=final.Options.Single(x=>x.Op==Operation.Click && x.Item.Name=="Send");
            blocked=false;
            try {DesktopActions.Act(submit,false,goal,cancel,permit);} catch(InvalidOperationException) {blocked=true;}
            if(!blocked) throw new Exception("Final approval missing");
            DesktopActions.Act(submit,true,goal,cancel,permit);
            permit.Record(submit);
            Thread.Sleep(450);
            scene=DesktopActions.Observe(app,false,cancel);
            if(!permit.DraftCleared(scene) || !scene.Controls.Any(c=>c.Name=="Exact"))
                throw new Exception("Expected exactly one accepted local fixture message");
            Console.WriteLine("OK: preserved U+2764 U+FE0F through SendInput, UI Automation and one reviewed mock submit");
            var formButton=scene.Controls.Single(c=>c.Name=="Fields" && c.InvokableButton);
            DesktopActions.Act(new DeskAction {Op=Operation.Click,Item=formButton,View=scene},true,"Open Fields",cancel);
            Thread.Sleep(450);
            const string batch="Заполни город «Минск» и сезон «Весна»";
            var form=new WindowPermit(app,batch,false);
            for(int i=0;i<3;i++) {
                var now=DesktopActions.Observe(app,false,cancel);
                var task=new AgentPlan(batch,new string[0],new[]{app},now,form);
                var next=task.Options.Single();
                if(task.NeedsModel || now.Title!=title) throw new Exception("Unexpected form state");
                if(i==2) {
                    if(next.Op!=Operation.Done || form.CompletedFields!=2 ||
                        !now.Controls.Any(c=>c.Name=="Город" && c.Value=="Минск") ||
                        !now.Controls.Any(c=>c.Name=="Сезон" && c.Value=="Весна") ||
                        new AgentPlan(batch,new string[0],new[]{app},now,new WindowPermit(app,batch,false))
                            .Options.Single().Op!=Operation.Stop)
                        throw new Exception("Incomplete or overwritable form");
                    break;
                }
                if(next.Op!=Operation.Type || next.Review(batch,form)!=(i==0) ||
                    !form.FieldSummary.Contains("Минск") || !form.FieldSummary.Contains("Весна"))
                    throw new Exception("Expected exactly one confirmation of the complete form");
                if(i==0) {
                    bool refused=false;
                    try {DesktopActions.Act(next,false,batch,cancel,form);}
                    catch(InvalidOperationException) {refused=true;}
                    if(!refused) throw new Exception("Form was editable without review");
                }
                DesktopActions.Act(next,i==0,batch,cancel,form);
                form.Record(next);
                Thread.Sleep(450);
            }
            Console.WriteLine("OK: reviewed pair of real WPF fields, exact values, no resubmission or overwrite");
        }
        static int Fixture(string title) {
            var app=new Application();
            var win=new Window {Title=title,Width=420,Height=245,WindowStartupLocation=WindowStartupLocation.CenterScreen,Topmost=true};
            var panel=new StackPanel {Margin=new Thickness(25)};
            var field=new TextBox {FontSize=18,Height=40};
            System.Windows.Automation.AutomationProperties.SetName(field,"Topic");
            var button=new Button {Content="Apply",Height=43};
            var label=new TextBlock {Text="Waiting",FontSize=17};
            int submitted=0;
            button.Click+=delegate {
                if((string)button.Content=="Apply") {
                    label.Text=field.Text==Sample?"Done":"Error";
                    field.Clear();System.Windows.Automation.AutomationProperties.SetName(field,"Message");
                    button.Content="Send";
                } else if((string)button.Content=="Fields") {
                    panel.Children.Clear();
                    foreach(var name in new[]{"Город","Сезон"}) {
                        var entry=new TextBox {FontSize=18,Height=40};
                        System.Windows.Automation.AutomationProperties.SetName(entry,name);
                        panel.Children.Add(entry);
                    }
                } else {
                    label.Text=++submitted==1 && field.Text=="\u2764\ufe0f"?"Exact":"Error";
                    field.Clear();
                    button.Content="Fields";
                }
            };
            panel.Children.Add(field);panel.Children.Add(button);panel.Children.Add(label);
            win.Content=panel;
            win.ContentRendered+=delegate {win.Activate();field.Focus();};
            return app.Run(win);
        }
    }
}
