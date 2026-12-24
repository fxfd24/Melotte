// An optional documentation target, never linked into the distributed executables.
using System;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Orbit {
    partial class Island {
        sealed partial class Center {
            internal void SelectExample(int index,bool graph,bool batchMode) {
                Page(Section.Tables,false);
                ExampleBook(index);
                if(batchMode) SelectReport(SheetBatch.Calculate(sheetBook,CancellationToken.None),index);
                ShowTable(graph);
            }
            internal void SurfaceExample() {
                SelectExample(0,false,false);
                plot=Plot.Surface;InvalidateSheet();
                ShowReport(SheetTeam.Calculate(sheetBook,sheetData,job,sheetData.Range,"","",plot,CancellationToken.None),false);
                ShowTable(true);
            }
            internal BitmapSource DemoFrame(double t) {
                bool chart=t>=3.9;
                sheetView.Frame(chart,chart?(t-3.9)/1.28:t/3.6);
                UpdateTableBar();
                if(t<5.3) {
                    rowTitle.Text="Повтор работы   ·   "+results.Lanes+" из "+results.Lanes;
                    playback.Content="К результату";
                }
                var shot=RenderCenter(this,Section.Tables,2);
                return new CroppedBitmap(shot,new Int32Rect(217*2,243*2,640*2,285*2));
            }
        }
        public void TablesGallery() {
            string docs=Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"../docs"));
            string frames=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"tables");
            Directory.CreateDirectory(frames);
            prefs.Performance=2;prefs.Animate=true;
            var view=new Center(this);
            Action<Center,Section,string,int> take=(page,tab,name,theme)=>{
                var photo=RenderCenter(page,tab,2);
                SavePng(Paint(974,740,2,delegate(DrawingContext dc) {
                    Backdrop(dc,974,740,theme);
                    dc.DrawRoundedRectangle(Artwork.Ink("#5C030915"),null,new Rect(39,44,896,660),25,25);
                    dc.DrawImage(photo,new Rect(42,42,890,656));
                }),Path.Combine(docs,name+".png"));
            };
            view.SelectExample(0,false,false);
            take(view,Section.Tables,"grades",1);
            for(int i=0;i<126;i++) {
                double t=Math.Max(0,(i-5)/18d);
                bool chart=t>=3.9;
                var frame=view.DemoFrame(t);
                SavePng(Paint(720,440,1,delegate(DrawingContext dc) {
                    Backdrop(dc,720,440,1);
                    dc.DrawImage(logo,new Rect(35,21,39,39));
                    Label(dc,"Ведомость",84,20,26,"#F5F8FF",true);
                    Label(dc,"Orbit    /    Таблицы",540,31,15,"#BEB4EA",true);
                    dc.DrawRoundedRectangle(Artwork.Ink("#0D1016"),null,new Rect(40,78,640,285),15,15);
                    dc.PushClip(new RectangleGeometry(new Rect(40,78,640,285),15,15));
                    dc.DrawImage(frame,new Rect(40,78,640,285));dc.Pop();
                    Label(dc,chart?"Средний балл группы    8,58":"4 помощника    /    12 студентов",41,381,18,"#F6FAFF",true);
                    Label(dc,chart?"График готов":"Сумма и среднее",chart?564:535,384,16,"#A7F2F1",true);
                    dc.DrawRoundedRectangle(Artwork.Ink("#34FFFFFF"),null,new Rect(41,418,638,3),1.5,1.5);
                    dc.DrawRoundedRectangle(Wash("#76E9EE","#C3ABFF",0),null,new Rect(41,418,Math.Max(1,638*Math.Min(t/5.3,1)),3),1.5,1.5);
                }),Path.Combine(frames,i.ToString("D3")+".png"));
                if(i%20==19) GC.Collect();
            }
            view.SelectExample(1,false,false);
            take(view,Section.Tables,"invoice",2);
            view.SelectExample(2,true,false);
            take(view,Section.Tables,"charts",3);
            view.SelectExample(2,false,true);
            take(view,Section.Tables,"batch",0);
            view.SurfaceExample();
            take(view,Section.Tables,"surface",1);
            prefs.LearnSkills=true;
            string template=Skill.TableCode(SheetJob.Readings,Plot.Lines);
            Book.Observe(template,1);Book.Observe(template,10);
            var skill=Book.Observe(template,20);
            if(skill!=null) Book.Name(skill,"Мои замеры",false);
            string grade=Skill.TableCode(SheetJob.Grades,Plot.Bars);
            Book.Observe(grade,30);Book.Observe(grade,40);Book.Observe(grade,50);
            take(view,Section.Skills,"table-skill",3);
            view.Close();
            prefs.Performance=1;
            var lite=new Center(this);
            take(lite,Section.Performance,"lite",2);
            lite.Close();
        }
    }
}
