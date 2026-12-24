using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using Forms=System.Windows.Forms;

namespace Orbit {
    // Lives on the WPF dispatcher of a single approved task. Coordinates passed
    // by UI Automation are screen pixels, including negative monitor origins.
    sealed class AgentOverlay : IDisposable {
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
        readonly IntPtr host;
        readonly Rect bounds;
        readonly double dpi,ringScale;
        readonly bool motion;
        readonly Orbi badge;
        readonly CancellationToken token;
        readonly List<AgentGlass> surfaces=new List<AgentGlass>();
        readonly AgentMarker marker=new AgentMarker();
        readonly MotionClock clock=new MotionClock();
        AgentGlass pointer;
        int offset;
        bool closed,detached,leaving,indicate;
        Point current,from,to;
        double epoch,seconds;
        static double Now {get{return Stopwatch.GetTimestamp()/(double)Stopwatch.Frequency;}}
        internal bool Active {get{return !closed && host!=IntPtr.Zero && GetForegroundWindow()==host && !IsIconic(host);}}
        internal bool Passive {get{return surfaces.Count==5 && surfaces.TrueForAll(w=>
            w.PassiveStyle && !w.ShowActivated && !w.IsHitTestVisible && !w.IsActive);}}
        internal bool Running {get{return clock.IsEnabled;}}
        internal Point Position {get{return current;}}
        internal static Rect DisplayOf(IntPtr window) {
            var area=Forms.Screen.FromHandle(window).Bounds;
            return new Rect(area.X,area.Y,area.Width,area.Height);
        }
        internal static Point Target(Rect area,Rect element,bool edit) {
            var box=Rect.Intersect(area,element);
            if(box.IsEmpty || box.Width<2 || box.Height<2)
                throw new InvalidDataException("Элемент за пределами экрана. Перемести окно и повтори просьбу.");
            // Point near the lower left of an edit control so the body of
            // the cursor cannot cover the first letters as they appear.
            return edit?new Point(box.X+Math.Min(box.Width*.25,9),box.Bottom-Math.Min(box.Height*.25,5)):
                new Point(box.X+box.Width*.5,box.Y+box.Height*.5);
        }
        internal AgentOverlay(IntPtr window,double factor,double scale,Orbi actor,bool animate,CancellationToken cancel) {
            host=window;dpi=factor;ringScale=scale;badge=actor;motion=animate;token=cancel;
            bounds=DisplayOf(host);
            EnsureCurrent();
            if(dpi<=0 || bounds.Width<120 || bounds.Height<120) throw new InvalidOperationException();
            try {
                foreach(var strip in AgentEdge.Strips(bounds,dpi)) {
                    var edge=new AgentGlass(new AgentEdge(bounds,strip,dpi,motion),strip,dpi);
                    surfaces.Add(edge);edge.Display(strip);
                }
                current=badge.PointToScreen(new Point(30,22+badge.Lift*.438));
                offset=(int)Math.Ceiling(AgentMarker.Half*dpi);
                var tile=new Rect(Math.Round(current.X)-offset,Math.Round(current.Y)-offset,2*offset,2*offset);
                marker.Draw(0,-1,ringScale);
                pointer=new AgentGlass(marker,tile,dpi);
                surfaces.Add(pointer);pointer.Display(tile);
                clock.Tick+=Frame;
                EnsureCurrent();
            } catch {Dispose();throw;}
        }
        void EnsureCurrent() {
            token.ThrowIfCancellationRequested();
            if(!Active) throw new InvalidDataException("Сменилось активное окно. Действие остановлено.");
        }
        void Frame(object sender,EventArgs args) {
            if(!Active || token.IsCancellationRequested) {Dispose();return;}
            double elapsed=Math.Max(0,Now-epoch);
            double t=elapsed/seconds;
            double pulse=indicate && t>=1?Math.Min(1,(elapsed-seconds)/.15):-1;
            if(!Render(Math.Min(1,t),pulse) || t>=1 && (!indicate || pulse>=1)) clock.Stop();
        }
        bool Render(double t,double pulse=-1) {
            double progress=RingPointer.Ease(t);
            var position=from+(to-from)*progress;
            // Keep the arc in the same coordinate system as the monitor.
            double clearance=Math.Max(0,Math.Min(from.Y,to.Y)-bounds.Top-12*dpi);
            position.Y-=Math.Min(clearance,Math.Min(45*dpi,(to-from).Length*.075))*Math.Sin(progress*Math.PI);
            if(!pointer.Place((int)Math.Round(position.X)-offset,(int)Math.Round(position.Y)-offset)) {
                Dispose();return false;
            }
            current=position;
            double morph=leaving && motion?Math.Min(1,t*1.35):1;
            marker.Draw(morph,pulse,ringScale);
            if(motion) {
                badge.Departure=RingPointer.Ease(morph/.2);
                var center=badge.PointToScreen(new Point(30,22));
                badge.FocusPoint=Orbi.Target(position.X-center.X,position.Y-center.Y,65*dpi);
            }
            return true;
        }
        internal async Task Aim(Point destination,bool showContact=false) {
            EnsureCurrent();
            indicate=showContact;
            leaving=!detached;
            if(leaving) current=badge.PointToScreen(new Point(30,22+badge.Lift*.438));
            from=current;to=destination;
            seconds=Math.Max(leaving?.44:.21,Math.Min(.59,.19+(to-from).Length/(3800*dpi)));
            if(motion) {
                epoch=Now;
                if(!Render(0)) throw new InvalidDataException("Не удалось показать указатель.");
                clock.Start();
                // A missing compositor frame must never hang the job.
                try {await Task.Delay((int)Math.Ceiling(1000*seconds)+(indicate?150:0),token);}
                finally {clock.Stop();}
            }
            EnsureCurrent();
            if(!Render(1)) throw new InvalidDataException("Не удалось показать указатель.");
            detached=true;
        }
        internal Task Aim(DeskAction step,bool indicateAction=true) {
            if(step.View==null || step.View.App.Window!=host || step.Item==null) throw new InvalidDataException("Проверь окно.");
            var area=Rect.Intersect(bounds,step.View.Bounds);
            return Aim(Target(area,step.Item.Box,step.Item.Edit),
                indicateAction && (step.Op==Operation.Click || step.Op==Operation.Type || step.Op==Operation.Enter));
        }
        public void Dispose() {
            if(closed) return;
            closed=true;clock.Stop();clock.Tick-=Frame;
            badge.FocusPoint=null;badge.Departure=0;
            for(int i=surfaces.Count-1;i>=0;i--) {
                try {surfaces[i].Close();} catch(InvalidOperationException) {}
            }
            surfaces.Clear();
        }
    }
}
