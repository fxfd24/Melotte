using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Orbit {
    partial class Island {
        Canvas statsPage;
        TextBlock cpuValue,ramValue,ramDetail,statsOutput,uptimeValue;
        Path cpuArc,ramArc;
        long lastCpuTotal,lastCpuIdle;
        double lastCpuTime;

        void MakeStats() {
            statsPage=UI.Box(work,0,0,360,172);
            UI.Panel(statsPage,0,0,360,94,20,UI.Well);
            UI.Panel(statsPage,179,20,1,54,.5,UI.Soft);
            cpuArc=MakeGauge(14,Accent,out cpuValue);
            ramArc=MakeGauge(193,IslandLook.TextInk(prefs.Accent==1?0:1,UI.Day),out ramValue);
            UI.Text(statsPage,"Процессор",85,25,91,14,UI.White,true);
            UI.Text(statsPage,"Потоки  "+Environment.ProcessorCount,85,49,91,12,UI.Grey);
            UI.Text(statsPage,"Память",264,25,90,14,UI.White,true);
            ramDetail=UI.Text(statsPage,"—",264,49,91,12,UI.Grey);

            UI.Put(statsPage,UI.Icon("power",16,UI.Grey),7,110);
            UI.Text(statsPage,"После запуска",32,108,126,14,UI.Grey);
            uptimeValue=UI.Text(statsPage,"—",160,108,194,14,UI.White,true,TextAlignment.Right);
            UI.Put(statsPage,UI.Icon("volume",16,UI.Grey),7,144);
            UI.Text(statsPage,"Выход звука",32,142,99,14,UI.Grey);
            statsOutput=UI.Text(statsPage,"—",133,142,221,14,UI.White,true,TextAlignment.Right);
            statsOutput.IsHitTestVisible=true;
            RefreshCpu();
        }

        Path MakeGauge(int x,Brush ink,out TextBlock label) {
            var group=UI.Box(statsPage,x,16,62,62);
            UI.Put(group,new Ellipse {Width=62,Height=62,Stroke=UI.Tone("#323642","#BBC9DC"),StrokeThickness=5},0,0);
            label=UI.Text(group,"…",0,20,62,16,UI.White,true,TextAlignment.Center);
            return UI.Put(group,new Path {Stroke=ink,StrokeThickness=5,StrokeStartLineCap=PenLineCap.Round,
                StrokeEndLineCap=PenLineCap.Round},0,0);
        }

        static void SetGauge(Path arc,TextBlock label,double usage) {
            int percent=(int)Math.Round(100*Math.Min(1,Math.Max(0,usage)));
            string value=usage<0?"—":percent+"%";
            if (value==label.Text) return;
            label.Text=value;
            const double r=28.5;
            if (percent==0) {arc.Data=null;return;}
            if (percent==100) {arc.Data=new EllipseGeometry(new Point(31,31),r,r);return;}
            double angle=percent*Math.PI/50;
            var path=new StreamGeometry();
            using (var ctx=path.Open()) {
                ctx.BeginFigure(new Point(31,31-r),false,false);
                ctx.ArcTo(new Point(31+r*Math.Sin(angle),31-r*Math.Cos(angle)),new Size(r,r),
                    0,percent>50,SweepDirection.Clockwise,true,false);
            }
            path.Freeze();
            arc.Data=path;
        }

        void RefreshCpu() {
            long idle,kernel,user;
            if (!GetSystemTimes(out idle,out kernel,out user)) {
                SetGauge(cpuArc,cpuValue,-1);
                return;
            }
            double now=Now;
            long total=kernel+user,delta=total-lastCpuTotal;
            if (now-lastCpuTime<.2 && lastCpuTotal!=0) return;
            // Kernel time already includes idle. Restart sampling after leaving the page.
            if (lastCpuTotal!=0 && delta>0 && now-lastCpuTime<3)
                SetGauge(cpuArc,cpuValue,1-(idle-lastCpuIdle)/(double)delta);
            else {
                cpuValue.Text="…";
                cpuArc.Data=null;
            }
            lastCpuTime=now;lastCpuTotal=total;lastCpuIdle=idle;
        }

        void RefreshStats() {
            RefreshCpu();
            var mem=new MemoryStatus {Length=(uint)Marshal.SizeOf(typeof(MemoryStatus))};
            if (GlobalMemoryStatusEx(ref mem) && mem.Total>0 && mem.Available<=mem.Total) {
                const double gb=1073741824d;
                double used=mem.Total-mem.Available;
                SetGauge(ramArc,ramValue,used/mem.Total);
                ramDetail.Text=String.Format(Russian,"{0:0.#} / {1:0} ГБ",used/gb,mem.Total/gb);
            } else {
                SetGauge(ramArc,ramValue,-1);
                ramDetail.Text="—";
            }
            var up=TimeSpan.FromMilliseconds(GetTickCount64());
            uptimeValue.Text=(up.Days>0?up.Days+" дн. ":"")+up.Hours+" ч "+up.Minutes+" мин";
            string output=devices.HasAudio?devices.OutputName:"Нет устройства";
            if (statsOutput.Text!=output) {
                statsOutput.Text=output;
                UI.Name(statsOutput,output);
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        struct MemoryStatus {
            public uint Length,Load;
            public ulong Total,Available,PageTotal,PageFree,VirtualTotal,VirtualFree,Extended;
        }
        [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);
        [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle,out long kernel,out long user);
        [DllImport("kernel32.dll")] static extern ulong GetTickCount64();
    }
}
