// A synthetic, non-activating WPF window outside the desktop. No real
// profile, global shortcuts, desktop observation, audio, or network access.
// Measures distinct WPF scene ticks, not frames presented by a GPU.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace Orbit {
    partial class Island {
        Island() : this(true,true) {
            nativeLayout=true;
            Topmost=false;
            prefs.Appearance=1;prefs.Wall=0;prefs.Scale=2;
            prefs.Animate=true;prefs.AnimateOrbi=true;
            temperature="+18°";sky="Ясно";
            Place();Rebuild();Retarget();
            smallPlanet.Look=delegate {return new Vector(.1,.15);};
            smallPlanet.Set(false,Orbi.Mood.Ready,true);
            Left=-24000;Top=-24000;
        }
        static double Percentile(double[] times,double p) {
            return times[(int)Math.Ceiling(p*times.Length)-1];
        }
        internal static void TimeCompact() {
            var window=new Island();
            using(var process=Process.GetCurrentProcess()) {
                var end=new DispatcherFrame();
                var times=new List<double>();
                var watch=new Stopwatch();
                double previous=0,phase=-1;
                TimeSpan cpu=TimeSpan.Zero;
                var deadline=new DispatcherTimer(DispatcherPriority.Send) {Interval=TimeSpan.FromSeconds(8)};
                deadline.Tick+=delegate {end.Continue=false;};
                EventHandler sample=delegate {
                    if(phase==window.skyTime) return;
                    phase=window.skyTime;
                    double ms=watch.Elapsed.TotalMilliseconds;
                    if(ms<1200) return;
                    if(previous>0) times.Add(ms-previous);
                    else cpu=process.TotalProcessorTime;
                    previous=ms;
                    if(ms>6500) end.Continue=false;
                };
                try {
                    if(!window.Motion) {
                        Console.WriteLine("Windows motion is off. Skipping the cadence measurement.");
                        return;
                    }
                    window.Show();window.UpdateLayout();window.ScenePulse();
                    window.Assert(window.skyAttached && window.scenery.IsVisible,"Expected a live background");
                    watch.Start();deadline.Start();
                    CompositionTarget.Rendering+=sample;
                    Dispatcher.PushFrame(end);
                    window.Assert(times.Count>5,"No WPF presentation clock in this session");
                    var load=(process.TotalProcessorTime-cpu).TotalMilliseconds*100/times.Sum();
                    var ordered=times.OrderBy(t=>t).ToArray();
                    Console.WriteLine("Compact dark 115% | WPF tier {0} | {1} updates / {2:F2} s | {3:F1} per s | median {4:F2} ms | p95 {5:F2} ms | max {6:F2} ms | CPU {7:F2}% of one core",
                        RenderCapability.Tier>>16,ordered.Length,times.Sum()/1000,1000/times.Average(),
                        Percentile(ordered,.5),Percentile(ordered,.95),ordered.Last(),load);
                    window.prefs.Animate=false;window.ScenePulse();
                    window.Assert(!window.skyAttached,"Static mode releases the presentation clock");
                    window.prefs.Animate=true;window.ScenePulse();
                    window.Assert(window.skyAttached,"Motion resumes on request");
                    window.Hide();
                    window.Assert(!window.skyAttached && !window.smallPlanet.Running,"Hidden island releases both clocks");
                    Console.WriteLine("OK static, resume and hide");
                } finally {
                    CompositionTarget.Rendering-=sample;
                    deadline.Stop();
                    window.Close();
                }
            }
        }
    }
    static class SceneLab {
        [STAThread] public static int Main() {
            var app=new Application {ShutdownMode=ShutdownMode.OnExplicitShutdown};
            try {Island.TimeCompact();return 0;}
            catch(Exception e) {Console.Error.WriteLine(e);return 1;}
            finally {app.Shutdown();}
        }
    }
}
