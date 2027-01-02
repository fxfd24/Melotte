// Read-only exercise for local Windows. No activation, input or model.
// --panels renders the fixture's own forms only. No desktop readback.
// Only handles owned by our child PID are inspected. Keep the interactive
// WindowLab (and all real clicks) on the isolated Windows runner.
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Automation;
using Forms=System.Windows.Forms;

namespace Orbit {
    internal static class WindowProbe {
        const string Caption="Local fixture — 42";
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr handle,int mode);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr handle);

        sealed class Sample : Forms.Form {
            protected override bool ShowWithoutActivation {get{return true;}}
            internal Sample(string title) {
                Text=title;
                ShowInTaskbar=false;
                StartPosition=Forms.FormStartPosition.Manual;
                var area=Forms.SystemInformation.VirtualScreen;
                SetBounds(area.Left-1400,area.Top-1300,520,240);
                Controls.Add(new Forms.Button {Text="Apply",AccessibleName="Apply",Top=50,Left=34});
            }
        }
        // The child owns all fixtures. Each command changes a test Form only.
        static void Fixtures() {
            using(var first=new Sample(Caption))
            using(var second=new Sample(Caption))
            using(var blank=new Sample("") {ShowInTaskbar=true})
            using(var tool=new Sample("") {FormBorderStyle=Forms.FormBorderStyle.FixedToolWindow}) {
                first.Show();
                var watch=Stopwatch.StartNew();
                string request="ready";
                while(watch.Elapsed.TotalSeconds<45) {
                    switch(request) {
                        case "ready":break;
                        case "minimize":ShowWindow(first.Handle,7);break; // SW_SHOWMINNOACTIVE
                        case "duplicate":second.Show();break;
                        case "disable":second.Enabled=false;break;
                        case "extra":tool.Show();break;
                        case "untitled":blank.Show();break;
                        case "unlist":blank.Hide();break;
                        case "close":first.Close();break;
                        default:return;
                    }
                    Console.WriteLine(first.IsDisposed?"0":first.Handle.ToInt64().ToString(CultureInfo.InvariantCulture));
                    var pending=System.Threading.Tasks.Task.Run(()=>Console.ReadLine());
                    while(!pending.IsCompleted && watch.Elapsed.TotalSeconds<45) {
                        Forms.Application.DoEvents();
                        Thread.Sleep(10);
                    }
                    if(!pending.IsCompleted) break;
                    request=pending.Result;
                }
            }
        }
        static IntPtr Reply(Process child,string request=null) {
            if(request!=null) child.StandardInput.WriteLine(request);
            var pending=child.StandardOutput.ReadLineAsync();
            if(!pending.Wait(5000) || pending.Result==null) throw new InvalidDataException("Fixture did not reply.");
            return new IntPtr(long.Parse(pending.Result,CultureInfo.InvariantCulture));
        }
        static void Check(bool condition,string name) {
            if(!condition) throw new InvalidDataException("FAIL "+name);
            Console.WriteLine("OK "+name);
        }
        static void Test(Process child) {
            IntPtr handle=Reply(child);
            uint pid=(uint)child.Id;
            Func<DeskApp[]> scan=()=>DesktopActions.RunningWindows(handle,CancellationToken.None,pid).ToArray();
            var items=scan();
            Check(items.Length==1 && items[0].Window==handle && items[0].Current &&
                items[0].Pid==pid && items[0].Started==child.StartTime.Ticks &&
                DesktopActions.RootHint(handle)==handle && DesktopActions.StillAvailable(items[0]),"identity");
            var target=items[0];
            var front=DesktopActions.ForegroundHint(handle);
            Check(front!=null && front.Window==handle && front.Pid==target.Pid && front.Current &&
                front.Started==target.Started,"remember instance before the island gains focus");
            front.Started++;
            Check(!DesktopActions.StillAvailable(front),"recycled window handle rejected");
            string goal="Покажи кнопку в "+target.Process;
            var plan=new AgentPlan(goal,new string[0],items,null);
            Check(!plan.NeedsModel && plan.Options.Single().App==target && plan.Options.Single().Review(goal),
                "one proposed window, access not granted");
            // Accessibility is exercised only against the known fixture HWND.
            var root=AutomationElement.FromHandle(handle);
            var apply=root.FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.NameProperty,"Apply"));
            Check(root.Current.ProcessId==child.Id && apply!=null && apply.Current.ProcessId==child.Id &&
                apply.Current.IsEnabled,"real UI Automation button on child");
            Reply(child,"minimize");
            Check(IsIconic(handle) && scan().Single().Window==handle,"minimized");
            Reply(child,"duplicate");
            items=scan();
            Check(items.Length==2 && items.Select(a=>a.Window).Distinct().Count()==2 &&
                new AgentPlan(goal,new string[0],items,null).Options.Single().Op==Operation.Ask &&
                DesktopActions.ForPicker(items,handle)[0].Window==handle,"identical programs require choice");
            var here=new AgentPlan("Покажи здесь кнопку",new string[0],items,null);
            Check(here.Options.Single().App.Window==handle,"explicit current window among duplicates");
            Reply(child,"disable");
            Check(scan().Single().Window==handle,"disabled window excluded");
            Reply(child,"extra");
            Check(scan().Single().Window==handle,"floating tool window excluded");
            Reply(child,"untitled");
            var other=scan().SingleOrDefault(a=>a.Window!=handle);
            Check(other!=null && DesktopActions.RootHint(other.Window)==other.Window &&
                DesktopActions.StillAvailable(other),"ordinary untitled window discovered");
            Reply(child,"unlist");
            Check(scan().Single().Window==handle && !DesktopActions.StillAvailable(other) &&
                DesktopActions.RootHint(other.Window)==IntPtr.Zero,"hidden window excluded");
            bool stopped=false;
            try {DesktopActions.RunningWindows(handle,new CancellationToken(true),pid);}
            catch(OperationCanceledException) {stopped=true;}
            Check(stopped,"cancellation");
            Reply(child,"close");
            Check(!DesktopActions.StillAvailable(target) && DesktopActions.ForegroundHint(handle)==null &&
                scan().Length==0,"closed window rejected");
        }
        [STAThread] public static int Main(string[] args) {
            if(args.Length==1 && args[0]=="--panels") return NativePanels.Render();
            if(args.Length==1 && args[0]=="--fixtures") {Fixtures();return 0;}
            if(args.Length!=0) return 2;
            try {
                var info=new ProcessStartInfo(typeof(WindowProbe).Assembly.Location,"--fixtures") {
                    CreateNoWindow=true,UseShellExecute=false,RedirectStandardInput=true,RedirectStandardOutput=true
                };
                using(var child=Process.Start(info)) {
                    try {
                        System.Threading.Tasks.Task.Run(()=>Test(child)).GetAwaiter().GetResult();
                    } finally {
                        child.StandardInput.Close();
                        if(!child.WaitForExit(3000)) child.Kill();
                    }
                }
                return 0;
            } catch(Exception error) {Console.Error.WriteLine(error);return 1;}
        }
    }
}
