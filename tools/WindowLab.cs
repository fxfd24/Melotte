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
                Island.CheckNativeLayout();
                return 0;
            } catch(Exception error){Console.Error.WriteLine(error);return 1;}
        }
        static void Exercise(DeskApp app,string title,CancellationToken cancel) {
            var source=CaptureSource.Windows(false).SingleOrDefault(w=>w.Name.EndsWith("   ·   "+title,StringComparison.Ordinal));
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
            // Switch the same disposable editor to an accessible, focused
            // field without a caption. It must not inherit automatic typing.
            goal="Открой МР, найди чат «"+title+"» и отправь туда смайлик "+heart;
            permit=new WindowPermit(app,goal,false);
            var candidate=permit.EmptyComposer(scene);
            if(candidate==null || !candidate.Focused || !String.IsNullOrEmpty(candidate.Name))
                throw new Exception("Expected a focused editor without a label");
            editor=new AgentPlan(goal,new string[0],new[]{app},scene,permit);
            write=editor.Decode(editor.Options.Single(x=>x.Op==Operation.Type).Id+"\n<3");
            blocked=false;
            try {DesktopActions.Act(write,false,goal,cancel,permit);} catch(InvalidOperationException) {blocked=true;}
            if(!blocked || !permit.ConfirmField(write)) throw new Exception("Unexpected automatic typing");
            DesktopActions.Act(write,true,goal,cancel,permit);
            permit.Record(write);
            Thread.Sleep(450);
            scene=DesktopActions.Observe(app,false,cancel);
            if(permit.CheckedDraft(scene)==null || permit.CheckedDraft(scene).Value!=heart)
                throw new Exception("Could not verify the reviewed editor");
            if(!scene.Controls.Any(c=>c.Name=="Exact")) throw new Exception("Extra submit");
            Console.WriteLine("OK: a compound request keeps the literal, requires a separate unnamed-field review and stops at the draft");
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
                } else {
                    label.Text=++submitted==1 && field.Text=="\u2764\ufe0f"?"Exact":"Error";
                    field.Clear();
                    System.Windows.Automation.AutomationProperties.SetName(field,"");
                    field.Focus();
                }
            };
            panel.Children.Add(field);panel.Children.Add(button);panel.Children.Add(label);
            win.Content=panel;
            win.ContentRendered+=delegate {win.Activate();field.Focus();};
            return app.Run(win);
        }
    }
}
