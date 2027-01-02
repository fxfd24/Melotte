#if VISION_PREVIEW && ATLEYRA_PREVIEW
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using D=System.Drawing;

namespace Orbit {
    // Opt-in check in the developer preview. No desktop handle, screen capture,
    // input, network download or access to the user's real preferences.
    static class VisionPreviewCheck {
        sealed class Sink:IProgress<string> {
            public readonly System.Diagnostics.Stopwatch Clock=System.Diagnostics.Stopwatch.StartNew();
            public long engine,ready;
            public int starts;
            public void Report(string message) {
                if(message.StartsWith("Запускаю модель",StringComparison.Ordinal)) {starts++;engine=Clock.ElapsedMilliseconds;}
                if(message.StartsWith("Ищу на изображении",StringComparison.Ordinal)) ready=Clock.ElapsedMilliseconds;
            }
        }
        static void Check(bool state,string text) {
            if(!state) throw new InvalidDataException(text);
        }
        static D.Bitmap Library() {
            var image=new D.Bitmap(820,460);
            using(var g=D.Graphics.FromImage(image))
            using(var label=new D.Font("Segoe UI",15))
            using(var title=new D.Font("Segoe UI",20,D.FontStyle.Bold))
            using(var icon=new D.Pen(D.Color.MidnightBlue,3)) {
                g.SmoothingMode=D.Drawing2D.SmoothingMode.AntiAlias;
                g.Clear(D.Color.AliceBlue);
                g.FillRectangle(D.Brushes.White,0,0,820,76);
                g.DrawString("Библиотека",title,D.Brushes.MidnightBlue,26,17);
                g.DrawString("Недавние",label,D.Brushes.SteelBlue,262,23);
                g.DrawString("Мои книги",label,D.Brushes.SteelBlue,400,23);
                g.DrawEllipse(icon,632,22,22,22);
                g.DrawLine(icon,650,40,663,53);
                g.DrawLine(icon,698,38,726,38);g.DrawLine(icon,712,24,712,52);
                foreach(int y in new[]{28,38,48}) g.DrawLine(icon,758,y,786,y);
                g.DrawString("Читаю сейчас",title,D.Brushes.MidnightBlue,26,101);
                var brushes=new[]{D.Brushes.SteelBlue,D.Brushes.Teal,D.Brushes.Indigo};
                string[] titles={"Моря","Заливы","Горы"};
                for(int i=0;i<3;i++) {
                    var x=33+264*i;
                    g.FillRectangle(brushes[i],x,166,224,210);
                    g.DrawString(titles[i],label,D.Brushes.White,x+19,190);
                    g.DrawString((11+20*i)+" %",label,D.Brushes.MidnightBlue,x,395);
                }
            }
            return image;
        }
        internal static void Run() {
            var store=ModelStore.PreviewWeights(Hardware.Detect());
            const string model=VisionModel.Key;
            bool routed=!Environment.GetCommandLineArgs().Contains("--direct-vision");
            string goal=routed?"Покажи кнопку поиска в браузере":"Покажи, где здесь кнопка поиска";
            var token=CancellationToken.None;
            var app=new DeskApp {Name="Firefox",Process="Firefox",Window=new IntPtr(7),Pid=124,Started=912,Current=!routed};
            var view=new Scene {Title="Книги",Visual=true,Bounds=new Rect(0,0,820,460),App=app};
            Check(Distribution.Folder=="Atleyra-Vision-Preview" && store!=null &&
                store.Borrowed(Model.Find(model)) && store.SightFor(model,goal)==WindowSight.Picture,
                "This check needs the pinned model and lab projector. Nothing was downloaded.");
            var expected=new Rect(620,10,55,56);
            Check(PictureRequest.FromChat(new TaskText(goal)),"Direct request");
            var log=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"vision-check.log");
            using(var image=Library())
            using(var brain=new LocalBrain(store)) {
                var sink=new Sink();
                var watch=sink.Clock;
                long route=0;
                if(routed) {
                    var other=new DeskApp {Name="Книги",Process="Книги",Pid=20,Started=1000,Window=new IntPtr(40),Current=true};
                    var prompt=new AgentPlan(goal,new string[0],new[]{other,app},null);
                    Check(prompt.NeedsModel,"Semantic choice must use the model");
                    var choice=prompt.Next(brain,model,sink,token).GetAwaiter().GetResult();
                    Check(choice.App==app && choice.Review(goal),"One reviewed proposal");
                    route=watch.ElapsedMilliseconds;
                }
                var grant=new WindowPermit(app,goal,true,picture:true);
                DesktopActions.ReadLabels(image,0,0,view,token);
                Check(!view.Controls.Any(c=>c.Name.ToLowerInvariant().Contains("поиск")),"No label for the icon");
                int validations=0;
                using(var first=new WindowPicture(image,0,0,view,grant,goal,token)) {
                    first.LiveCheck=delegate {validations++;};
                    var point=brain.Locate(first,model,sink,token).GetAwaiter().GetResult();
                    watch.Stop();
                    Check(brain.Running==null && first.Length==0 && validations>=3,"Release the private inference process");
                    if(route!=0 && store.VisionGPU(Model.Find(model))) Check(sink.starts==1,"Do not launch twice for a visual task");
                    Check(point!=null && !point.Missing,"No point for the search icon");
                    var raw=point.At(view.Bounds);
                    Point pos;
                    using(var same=new WindowPicture(image,0,0,view,grant,goal,token)) {
                        Check(first.Unchanged(same,point),"Confirm the unmodified result");
                        pos=same.Hint(point,token).At(view.Bounds);
                    }
                    File.WriteAllText(log,"Synthetic search ("+Math.Round(raw.X)+","+Math.Round(raw.Y)+") -> ("+
                        Math.Round(pos.X)+","+Math.Round(pos.Y)+") in "+
                        watch.ElapsedMilliseconds+" ms. Target "+expected.ToString(System.Globalization.CultureInfo.InvariantCulture)+
                        ". Verify and prepare "+sink.engine+" ms. From start to image query "+(sink.ready-sink.engine)+
                        " ms. Request and cleanup "+(watch.ElapsedMilliseconds-sink.ready)+
                        " ms. Live checks "+validations+". Worker closed. Route "+route+" ms. Starts "+sink.starts+".");
                    Check(expected.Contains(pos),"Search point missed its target");
                    using(var g=D.Graphics.FromImage(image)) g.FillRectangle(D.Brushes.Purple,620,10,55,56);
                    using(var changed=new WindowPicture(image,0,0,view,grant,goal,token))
                        Check(!first.Unchanged(changed,point),"Reject a different target");
                }
                using(var canceled=new WindowPicture(image,0,0,view,grant,goal,token)) {
                    grant.EndVision();
                    try {
                        brain.Locate(canceled,model,new Sink(),token).GetAwaiter().GetResult();
                        throw new Exception("Stop must not reach the model");
                    } catch(InvalidDataException) {Check(brain.Running==null,"No process after revocation");}
                }
            }
            File.AppendAllText(log," Recheck, changed target and revocation OK. No clicks.");
        }
    }
}
#endif
