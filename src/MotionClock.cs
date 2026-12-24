using System;
using System.Windows.Media;
using System.Windows.Threading;

namespace Orbit {
    // Animate on presentation frames. During the still part of an instruction
    // release the rendering subscription, including its strong reference to the window.
    sealed class MotionClock {
        readonly DispatcherTimer wake=new DispatcherTimer(DispatcherPriority.Background);
        bool linked;
        TimeSpan stamp=TimeSpan.MinValue;
        public event EventHandler Tick;
        public bool IsEnabled {get{return linked || wake.IsEnabled;}}
        public MotionClock() {
            wake.Tick+=delegate {Start();};
        }
        public void Start() {
            wake.Stop();
            if(linked) return;
            linked=true;
            stamp=TimeSpan.MinValue;
            CompositionTarget.Rendering+=Render;
        }
        public void Stop() {
            wake.Stop();
            if(!linked) return;
            linked=false;
            CompositionTarget.Rendering-=Render;
        }
        public void Rest(double seconds) {
            if(!linked || seconds<.1) return;
            Stop();
            wake.Interval=TimeSpan.FromSeconds(seconds-.03);
            wake.Start();
        }
        void Render(object sender,EventArgs args) {
            var frame=(RenderingEventArgs)args;
            if(!linked || frame.RenderingTime==stamp) return;
            stamp=frame.RenderingTime;
            var tick=Tick;
            if(tick!=null) tick(this,args);
        }
    }
}
