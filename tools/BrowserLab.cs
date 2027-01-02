// Invoked only by WindowLab on an isolated Windows runner. A new browser
// profile displays a local page. No extensions, real accounts, content or URLs.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Orbit {
    static class BrowserLab {
        static string Page(string marker) {
            return @"<!doctype html><html lang='ru'><meta charset='utf-8'>
<meta http-equiv='Content-Security-Policy' content=""default-src 'none'; style-src 'unsafe-inline'; script-src 'unsafe-inline'; media-src blob:"">
<title>"+marker+@"</title>
<style>body{font:14px sans-serif} main{display:grid;grid-template-columns:repeat(12,1fr)}button{height:26px}main button{height:17px;font:10px sans-serif;padding:0}</style>
<button id='visit'>Радио</button><main></main>
<section aria-label='Карточка'><button id='single'>Воспроизведение</button></section>
<section aria-label='Плеер'><button>Предыдущая песня</button>
<button id='transport'>Воспроизведение</button><button>Следующая песня</button></section><output>0</output>
<script>
const visit=document.querySelector('#visit'), ctl=document.querySelector('#transport'), statusLine=document.querySelector('output');
document.querySelector('#single').onclick=()=>{statusLine.textContent='Wrong player';ctl.remove()};
for(let n=1;n<=144;n++){
 const b=document.createElement('button');b.textContent='Раздел '+n;document.querySelector('main').append(b);
 b.onclick=()=>{statusLine.textContent='Wrong control';ctl.hidden=true};
}
visit.onclick=()=>{visit.disabled=true;ctl.hidden=true;document.title='Загрузка…';setTimeout(()=>{document.title='Радио — "+marker+@"';ctl.hidden=false},480)};
// One second of silent PCM. Use the browser's media state, never a remote track.
const pcm=new Uint8Array(8044), header=new DataView(pcm.buffer);
const tag=(pos,s)=>Array.from(s).forEach((c,i)=>pcm[pos+i]=c.charCodeAt(0));
tag(0,'RIFF');header.setUint32(4,8036,true);tag(8,'WAVEfmt ');header.setUint32(16,16,true);
header.setUint16(20,1,true);header.setUint16(22,1,true);header.setUint32(24,8000,true);
header.setUint32(28,8000,true);header.setUint16(32,1,true);header.setUint16(34,8,true);
tag(36,'data');header.setUint32(40,8000,true);pcm.fill(128,44);
const media=new Audio(URL.createObjectURL(new Blob([pcm],{type:'audio/wav'})));
media.muted=true;media.loop=true;
let presses=0;
ctl.onclick=()=>{++presses;if(media.paused)media.play().catch(()=>{statusLine.textContent='Playback rejected'});else media.pause()};
media.onplaying=()=>{ctl.textContent='Pause';statusLine.textContent='Playing '+presses};
media.onpause=()=>{ctl.textContent='Play';statusLine.textContent='Paused '+presses};
</script></html>";
        }
        public static void Run() {
            if(Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT")!="github-hosted" ||
                Environment.GetEnvironmentVariable("GITHUB_ACTIONS")!="true") throw new InvalidOperationException("CI only");
            var browser=new[]{Environment.SpecialFolder.ProgramFiles,Environment.SpecialFolder.ProgramFilesX86}
                .Select(d=>Path.Combine(Environment.GetFolderPath(d),@"Google\Chrome\Application\chrome.exe")).First(File.Exists);
            string tag="PlayerLab"+Guid.NewGuid().ToString("N").Substring(0,12);
            string root=Path.Combine(Path.GetTempPath(),tag);
            Directory.CreateDirectory(root);
            string page=Path.Combine(root,"player.html");
            string other=Path.Combine(root,"station.html");
            File.WriteAllText(page,Page("Маяк "+tag),Encoding.UTF8);
            File.WriteAllText(other,Page("Север "+tag),Encoding.UTF8);
            var args="--user-data-dir=\""+Path.Combine(root,"profile")+"\" --no-first-run --no-default-browser-check "+
                "--disable-background-networking --disable-sync --disable-background-mode --disable-extensions "+
                "--window-size=1050,720 --new-window \""+new Uri(page).AbsoluteUri+"\" \""+new Uri(other).AbsoluteUri+"\"";
            using(var time=new CancellationTokenSource(TimeSpan.FromSeconds(125)))
            using(var process=Process.Start(new ProcessStartInfo(browser,args){UseShellExecute=false,CreateNoWindow=true})) {
                try {
                    var watch=Stopwatch.StartNew();
                    do {
                        Thread.Sleep(150);
                        process.Refresh();
                        if(process.HasExited) throw new Exception("Isolated browser exited");
                    } while(!process.MainWindowTitle.Contains(tag) && watch.ElapsedMilliseconds<18000);
                    if(process.MainWindowHandle==IntPtr.Zero || !process.MainWindowTitle.Contains(tag))
                        throw new Exception("Isolated fixture could not be verified");
                    var app=new DeskApp {Name=process.ProcessName,Process=process.ProcessName,Window=process.MainWindowHandle,
                        Pid=(uint)process.Id,Started=process.StartTime.Ticks,Current=true};
                    Task.Run(()=>Exercise(app,tag,time.Token)).GetAwaiter().GetResult();
                    Island.CheckPlayerFlight(app);
                    Task.Run(()=> {
                        if(!DesktopActions.Restore(app,time.Token)) throw new Exception("Chrome is no longer active");
                        Until(app,time.Token,s=>s.Controls.Any(c=>c.Name=="Play") && s.Controls.Any(c=>c.Name=="Paused 2"));
                    }).GetAwaiter().GetResult();
                    Console.WriteLine("OK: WPF action request, cancel before access, one fresh review, overlay, actual Chrome pause, verified result");
                } finally {
                    if(!process.HasExited) {process.CloseMainWindow();if(!process.WaitForExit(3000)) process.Kill();}
                }
            }
        }
        static Scene Until(DeskApp app,CancellationToken token,Func<Scene,bool> match) {
            Scene view=null;
            for(int i=0;i<12;i++) {
                if(token.WaitHandle.WaitOne(220)) token.ThrowIfCancellationRequested();
                try {view=DesktopActions.Observe(app,false,token);}
                catch(InvalidDataException e) {
                    if(i==11 || !e.Message.StartsWith("Окно или элемент")) throw;
                    continue;
                }
                if(match(view)) return view;
            }
            if(view!=null) Console.WriteLine("Browser UIA: controls={0}, buttons={1}, truncated={2}, document={3}, play={4}, pause={5}",
                view.Controls.Count,view.Controls.Count(c=>c.InvokableButton),view.Truncated,view.Controls.Any(c=>c.Document),
                view.Controls.Any(c=>PlaybackGoal.Role(c)>0),view.Controls.Any(c=>PlaybackGoal.Role(c)<0));
            throw new Exception("Expected browser control or media status did not appear");
        }
        static DeskAction Decide(Scene view,WindowPermit permit,List<string> past) {
            var plan=new AgentPlan(permit.Text.Request,past,new[]{view.App},view,permit);
            if(plan.NeedsModel) throw new Exception("Expected unambiguous observed state");
            return plan.Next(null,null,null,CancellationToken.None).GetAwaiter().GetResult();
        }
        static void Exercise(DeskApp app,string tag,CancellationToken token) {
            var page=Until(app,token,s=>s.Controls.Any(c=>c.Name=="Радио" && c.Clickable) && s.Controls.Any(c=>c.Name=="Раздел 144"));
            var destination=(page.Title.StartsWith("Маяк")?"Север ":"Маяк ")+tag;
            const string resume="Включи музыку";
            var list=DesktopActions.Discover(resume,app.Window,token);
            var request=new AgentPlan(resume,new string[0],list,null).Options.Single();
            if(request.Op!=Operation.Open || request.App.Window!=app.Window || !request.Review(resume))
                throw new Exception("Foreground follow-up must request a fresh grant for this window");
            Console.WriteLine("Browser: accessible controls before navigation {0}, truncated {1}",page.Controls.Count,page.Truncated);
            if(page.Truncated || !page.Controls.Any(c=>c.Name=="Раздел 144")) throw new Exception("End of the long page unavailable");
            string origin=(page.Title.StartsWith("Маяк")?"Маяк ":"Север ")+tag;
            foreach(var title in new[]{destination,origin}) {
                string goal="Открой вкладку «"+title+"»";
                var options=DesktopActions.Discover(goal,app.Window,token);
                var proposal=new AgentPlan(goal,new string[0],options,null).Options.Single();
                if(proposal.App==null || proposal.App.Window!=app.Window || !proposal.Review(goal) || proposal.OpensOnly(goal))
                    throw new Exception("Tab proposal must target the granted process");
                var tabs=new WindowPermit(app,goal,false);
                page=Until(app,token,s=>s.Controls.Any(c=>c.Tab && c.Name==title && !c.Selected));
                var change=Decide(page,tabs,new List<string>());
                if(change.Op!=Operation.Click || !change.Item.Tab || change.Review(goal,tabs))
                    throw new Exception("Expected a single granted TabItem");
                DesktopActions.Act(change,false,goal,token,tabs);
                tabs.Record(change);
                page=Until(app,token,s=>s.Title.StartsWith(title) && s.Controls.Any(c=>c.Tab && c.Selected && c.Name==title)
                    && s.Controls.Any(c=>c.Name=="Раздел 144"));
                var check=Decide(page,tabs,new List<string>{change.Trace});
                if(check.Op!=Operation.Done || !check.Observed) throw new Exception("Named tab was not verified");
            }
            Console.WriteLine("OK: exact tab in both directions, one grant per task, no capture or repeat");
            const string task="Открой Радио и включи музыку";
            var grant=new WindowPermit(app,task,false);
            var trail=new List<string>();
            var visit=Decide(page,grant,trail);
            if(visit.Op!=Operation.Click || visit.Item.Name!="Радио" || !visit.Review(task,grant))
                throw new Exception("Navigation must be reviewed");
            DesktopActions.Act(visit,true,task,token,grant);
            grant.Record(visit);trail.Add(visit.Trace);
            page=Until(app,token,s=>s.Title.StartsWith("Радио") && s.Controls.Count(c=>c.Clickable && c.Name=="Воспроизведение")==2);
            var play=Decide(page,grant,trail);
            Console.WriteLine("Browser: action={0}, complete={1}, player={2}, here={3}",play.Op,!page.Truncated,
                PlaybackGoal.Controls(page).Length,grant.Playback.Here(page));
            foreach(var c in page.Controls.Where(c=>new[]{"Предыдущая песня","Следующая песня","Воспроизведение"}.Contains(c.Name)))
                Console.WriteLine("Fixture {0} enabled={1} invoke={2} parent={3} box={4}",c.Name,c.Enabled,c.InvokableButton,c.ParentKey,c.Box);
            if(play.Op!=Operation.Click || play.Item.Name!="Воспроизведение" || play.Review(task,grant))
                throw new Exception("Expected the unique verified button after navigation");
            bool cancelled=false;
            try {DesktopActions.Act(play,false,task,new CancellationToken(true),grant);}
            catch(OperationCanceledException){cancelled=true;}
            if(!cancelled) throw new Exception("Stop did not cancel playback");
            DesktopActions.Act(play,false,task,token,grant);
            grant.Record(play);trail.Add(play.Trace);
            page=Until(app,token,s=>s.Controls.Any(c=>c.Name=="Pause") && s.Controls.Any(c=>c.Name=="Playing 1"));
            var done=Decide(page,grant,trail);
            if(!done.Observed || done.Op!=Operation.Done) throw new Exception("Playback not verified");
            var again=Decide(page,new WindowPermit(app,"Включи музыку",false),new List<string>());
            if(!again.Observed || again.Op!=Operation.Done) throw new Exception("Unwanted pause");
            const string pause="Поставь музыку на паузу";
            grant=new WindowPermit(app,pause,false);trail.Clear();
            var halt=Decide(page,grant,trail);
            if(halt.Op!=Operation.Click || halt.Item.Name!="Pause" || halt.Review(pause,grant))
                throw new Exception("Wrong control for pause");
            DesktopActions.Act(halt,false,pause,token,grant);
            grant.Record(halt);trail.Add(halt.Trace);
            page=Until(app,token,s=>s.Controls.Any(c=>c.Name=="Play") && s.Controls.Any(c=>c.Name=="Paused 2"));
            if(!Decide(page,grant,trail).Observed) throw new Exception("Pause not verified");
            Console.WriteLine("OK: Chrome, offline HTML, 144 controls, navigation, two Play labels, cancellation, single silent play, no duplicate, verified pause");
            // Simulate a separate task with one new window grant. The other
            // tab has its own player. Neither user data nor the network is used.
            string another="Открой "+destination+" и включи музыку";
            grant=new WindowPermit(app,another,false);trail.Clear();
            // A new task starts with a new observation, not the final frame
            // of the previous grant (the browser may still animate the tab).
            var prior=page;
            page=Until(app,token,s=>s.Controls.Any(c=>c.Tab && c.Name==destination && !c.Selected));
            Console.WriteLine("Browser: new task, same context={0}",prior.Context==page.Context);
            foreach(var tab in page.Controls.Where(c=>c.Tab && c.Name.Contains(tag)))
                Console.WriteLine("Fixture tab {0} selected={1} selectable={2} stable={3}",tab.Name,tab.Selected,tab.Selectable,
                    prior.Controls.Any(c=>c.Signature==tab.Signature && c.ParentKey==tab.ParentKey));
            var select=Decide(page,grant,trail);
            if(select.Op!=Operation.Click || !select.Item.Tab || select.Item.Name!=destination || select.Review(another,grant))
                throw new Exception("Expected a verified tab selection");
            DesktopActions.Act(select,false,another,token,grant);
            grant.Record(select);trail.Add(select.Trace);
            Console.WriteLine("Browser: activated the requested tab");
            page=Until(app,token,s=>s.Title.StartsWith(destination) && s.Controls.Any(c=>c.Tab && c.Selected && c.Name==destination)
                && s.Controls.Any(c=>c.Name=="Воспроизведение"));
            play=Decide(page,grant,trail);
            if(play.Op!=Operation.Click || play.Item.Name!="Воспроизведение" || play.Review(another,grant))
                throw new Exception("Wrong playback target after tab change");
            DesktopActions.Act(play,false,another,token,grant);
            Console.WriteLine("Browser: invoked the second player");
            grant.Record(play);trail.Add(play.Trace);
            page=Until(app,token,s=>s.Controls.Any(c=>c.Name=="Pause") && s.Controls.Any(c=>c.Name=="Playing 1"));
            if(!Decide(page,grant,trail).Observed) throw new Exception("Second tab not verified");
            Console.WriteLine("OK: foreground discovery, two real Chrome tabs with players, one window grant, verified tab change and playback");
        }
    }
}
