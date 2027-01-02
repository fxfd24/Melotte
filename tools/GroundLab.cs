// Static screenshot probe. Accepts bytes, never opens a window, file or device
// supplied in an instruction. No access to annotations, other than the goal.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;

namespace Orbit {
    sealed class GroundLab : IProgress<string> {
        const string Key="Qwen3.5-4B";
        sealed class Sample {
            public string png {get;set;}
            public string goal {get;set;}
        }
        public void Report(string message) {
            if(message.StartsWith("Запускаю") || message.StartsWith("Видеокарта недоступна"))
                Console.Error.WriteLine(message);
        }
        static double[] Center(ControlView item,Scene scene) {
            return new[]{(item.Box.X+item.Box.Width*.5)/scene.Bounds.Width,
                         (item.Box.Y+item.Box.Height*.5)/scene.Bounds.Height};
        }
        object Predict(Sample sample,LocalBrain brain,CancellationToken cancel) {
            cancel.ThrowIfCancellationRequested();
            var app=new DeskApp {Name="Desktop",Window=new IntPtr(43),Pid=42,Started=109,Current=true};
            var view=new Scene {App=app,Title=app.Name,Visual=true};
            var permit=new WindowPermit(app,sample.goal,true);
            var timer=Stopwatch.StartNew();
            using(var bytes=new MemoryStream(Convert.FromBase64String(sample.png)))
            using(var image=new Bitmap(bytes)) {
                if(image.Width<60 || image.Height<60 || image.Width>4096 || image.Height>4096 ||
                   image.Width*image.Height>9000000) throw new InvalidDataException("Invalid dimensions");
                view.Bounds=new Rect(0,0,image.Width,image.Height);
                try {DesktopActions.ReadLabels(image,0,0,view,cancel);}
                catch(InvalidDataException e) {
                    // A privacy block gets no credit on either localization or refusal.
                    if(!e.Message.StartsWith("В окне есть защищённые данные")) throw;
                    return new {point=(double[])null,refusal=false,kind="Protected",route="blocked",
                        ocr_ms=timer.Elapsed.TotalMilliseconds,call_ms=0,labels=new double[0][],options=new double[0][]};
                }
            }
            double ocr=timer.Elapsed.TotalMilliseconds;
            var plan=new AgentPlan(sample.goal,new[]{app.Label},new[]{app},view,permit);
            var options=plan.Options.Where(a=>a.Op==Operation.Click).Select(a=>Center(a.Item,view)).ToArray();
            var labels=view.Controls.Select(c=>Center(c,view)).ToArray();
            DeskAction prediction=null;
            timer.Restart();
            try {prediction=plan.Next(brain,Key,this,cancel).GetAwaiter().GetResult();}
            catch(ArgumentException) {
                if(!plan.NeedsModel) throw;
            }
            timer.Stop();
            string kind=prediction==null?"InvalidReply":prediction.Op.ToString();
            double[] point=null;
            if(prediction!=null && prediction.Op==Operation.Click) {
                try {permit.CheckStep(prediction,sample.goal);point=Center(prediction.Item,view);}
                catch(InvalidDataException) {kind="Blocked";}
            }
            // ASK is the explicit request for clarification. An error, wait or
            // empty response is not a refusal. Return no model text or OCR text.
            return new {point,refusal=kind=="Ask",kind,route=plan.NeedsModel?"local":"rule",
                ocr_ms=ocr,call_ms=plan.NeedsModel?timer.Elapsed.TotalMilliseconds:0,labels,options};
        }
        public static int Main(string[] args) {
            try {
                Console.InputEncoding=new UTF8Encoding(false);
                Console.OutputEncoding=new UTF8Encoding(false);
                if(args.Length>0) return 2;
#if ATLEYRA_LAB
                var store=ModelStore.LabStore(Hardware.Detect());
#else
                var store=new ModelStore(Hardware.Detect(),LabPaths.Scratch);
#endif
                var model=Model.Find(Key);
                if(model==null || !store.Ready(model) || !store.Machine.Fits(model))
                    throw new InvalidDataException("An installed model is required.");
                // The largest pinned ScreenSpot-v2 PNG is 13,309,417 bytes before base64.
                var json=new JavaScriptSerializer {MaxJsonLength=18000000};
                var lab=new GroundLab();
                using(var brain=new LocalBrain(store))
                using(var timeout=new CancellationTokenSource(TimeSpan.FromHours(4))) {
                    Console.WriteLine(json.Serialize(new {version=ReleaseInfo.Version,model=Key}));
                    string line;
                    while((line=Console.ReadLine())!=null)
                        Console.WriteLine(json.Serialize(lab.Predict(json.Deserialize<Sample>(line),brain,timeout.Token)));
                }
                return 0;
            } catch(Exception e) {
                Console.Error.WriteLine("Screenshot test stopped ("+e.GetType().Name+"). Check the test files, local runtime and OCR.");
                return 1;
            }
        }
    }
}
