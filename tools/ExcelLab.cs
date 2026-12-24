// Optional integration test for a machine with desktop Excel. No GetActiveObject, file arguments,
// interactive selection, external data, workbook edits, saves or changes to a user's live session.
using System;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading;
using System.Security.Cryptography;

namespace Orbit {
    internal static class ExcelLab {
        const string DemoSHA256="0ECE2CBC5A29D3F8AB70BD129AC4448F6F87686E374A7C38C305984752A2DF57";
        static readonly CancellationToken CT=CancellationToken.None;
        static void Check(bool ok,string context) {if(!ok) throw new InvalidDataException(context);}
        // Exercise the product's actual COM Range.Address binding with a synthetic window.
        // Our private application stays hidden throughout, and the mock never switches focus.
        internal sealed class DemoWindow {
            public dynamic Engine;
            public bool Visible {get{return true;}}
            public object ActiveWorkbook {get{return Engine.ActiveWorkbook;}}
            public object Selection {get{return Engine.ActiveSheet.Range["B2:D13"];}}
        }
        static void VerifyNumber(object actual,double expected,string context) {
            Check(actual is double && Math.Abs((double)actual-expected)<1e-8,context);
        }
        static void VerifyChart(object obj,SheetReport report) {
            dynamic chart=obj;
            bool surface=report.Chart==Plot.Surface,lines=report.Chart==Plot.Lines;
            int n=surface?report.Right-report.Left+1:lines?3:1;
            Check((int)chart.ChartType==(surface?83:lines?65:51),"Unexpected Excel chart type");
            Check((int)chart.SeriesCollection().Count==n,"Unexpected series count");
            for(int j=0;j<n;j++) {
                object series=chart.SeriesCollection(j+1);
                // Excel can return a one-based SAFEARRAY. Keep its actual lower bound.
                var values=(Array)series.GetType().InvokeMember("Values",System.Reflection.BindingFlags.GetProperty,null,series,null);
                Check(values.Length==report.Count,"Chart point count");
                for(int r=0;r<report.Count;r++) {
                    double expected=surface?report.Sheet.Get(report.Top+r,report.Left+j).Value:
                        report.Rows[r][j==0?report.Series:j].Value.Value;
                    VerifyNumber(values.GetValue(r+values.GetLowerBound(0)),expected,report.Sheet.Name+" chart, row "+(r+report.Top));
                }
            }
        }
        static void Verify(object engine,string file,params SheetReport[] reports) {
            dynamic app=engine;
            Check(!app.Visible && !app.UserControl && app.Workbooks.Count==0,"Unexpected Excel session");
            int formulas=0,charts=0;
            try {
                // Invariant XLSX syntax. Local=true would make automation parse localized formula names.
                dynamic book=app.Workbooks.Open(file,0,true);
                Check(!app.Visible && !app.UserControl && book.ReadOnly && book.FullName==file && book.Sheets.Count==3,"Wrong fixture");
                string fixture=Path.GetFileName(file);
                if(fixture=="Examples.xlsx") {
                    var pick=ExcelSelection.ReadWindow(new DemoWindow{Engine=app});
                    Check(pick.File==file && pick.Sheet=="Ведомость" && pick.Range=="B2:D13","Excel Range binding");
                    Console.WriteLine("OK Excel Workbook and Range with simulated selection");
                }
                app.CalculateFull();
                if(fixture=="percent.xlsx") {
                    dynamic first=book.Sheets[1];
                    foreach(string address in new[]{"F2","F3","F4","F6"})
                        Check((bool)first.Range[address].HasFormula && (object)first.Range[address].Value2 is string &&
                            (string)first.Range[address].Value2=="","Expected blank at "+address);
                    VerifyNumber((object)first.Range["F7"].Value2,(double)first.Range["B7"].Value2/3d,"Recalculated referenced formula");
                    Console.WriteLine("OK Excel missing numbers, zero divisor, text and uncached source formula");
                    return;
                }
                if(fixture=="fill.xlsx") {
                    dynamic cell=book.Sheets[1].Range["C2"];
                    Check(!(bool)cell.HasFormula && (string)cell.Value2=="=7+3","Literal text became a formula");
                    Console.WriteLine("OK Excel treats leading equals as literal text");
                    return;
                }
                if(fixture=="numbers.xlsx") {
                    VerifyNumber((object)book.Sheets[1].Range["A15"].Value2,15,"Wrong number");
                    Console.WriteLine("OK Excel numbering in a blank sheet");
                    return;
                }
                for(int i=0;i<3;i++) {
                    var report=reports.FirstOrDefault(r=>r.Sheet.Index==i);
                    dynamic sheet=book.Sheets[i+1];
                    Check((int)sheet.ChartObjects().Count==(report==null?0:1),"Chart count");
                    if(report==null) continue;
                    Check((string)sheet.Name==report.Sheet.Name,"Worksheet name");
                    foreach(var change in report.Changes().Where(c=>c.Formula!=null)) {
                        dynamic cell=sheet.Range[change.Address];
                        Check((bool)cell.HasFormula,change.Address+" lost its formula");
                        VerifyNumber((object)cell.Value2,change.Value.Value,report.Sheet.Name+"!"+change.Address);
                        formulas++;
                    }
                    VerifyChart((object)sheet.ChartObjects(1).Chart,report);
                    charts++;
                }
                Check(formulas==(reports.Length==0?0:reports.Length==1?25:87),"Formula coverage");
                Console.WriteLine("OK Excel {0}: live formulas including totals = {1}, charts = {2}",fixture,formulas,charts);
            } finally {
                if(!app.Visible && !app.UserControl && app.Workbooks.Count==1 && app.ActiveWorkbook.FullName==file)
                    app.ActiveWorkbook.Close(false);
            }
        }
        public static void Run(string root) {
            if(Process.GetProcessesByName("EXCEL").Length>0)
                throw new InvalidOperationException("Close Excel before running this optional test.");
            string starter=Path.Combine(root,"Examples.xlsx");
            using(var src=Embedded.Open("Examples"))
            using(var dst=new FileStream(starter,FileMode.CreateNew,FileAccess.Write,FileShare.None)) src.CopyTo(dst);
            using(var hash=SHA256.Create()) using(var src=File.OpenRead(starter))
                Check(BitConverter.ToString(hash.ComputeHash(src)).Replace("-","")==DemoSHA256,"Review the changed synthetic workbook first.");
            var book=WorkbookSource.Open(null,false);
            var batch=SheetBatch.Calculate(book,CT);
            var surface=SheetTeam.Calculate(book,book.Load(0,CT),SheetJob.Grades,"B2:D13","","",Plot.Surface,CT);
            dynamic app=null;
            bool owned=false;
            try {
                app=Activator.CreateInstance(Type.GetTypeFromProgID("Excel.Application",true));
                owned=!app.Visible && !app.UserControl && app.Workbooks.Count==0;
                Check(owned,"No isolated Excel instance");
                app.DisplayAlerts=false;app.EnableEvents=false;app.AutomationSecurity=3;
                Console.WriteLine("Excel {0} / {1}",app.Version,CultureInfo.CurrentCulture.Name);
                Verify((object)app,starter);
                Verify((object)app,Path.Combine(root,"Batch.xlsx"),batch.Reports.ToArray());
                Verify((object)app,Path.Combine(root,"Surface.xlsx"),surface);
                Verify((object)app,Path.Combine(root,"percent.xlsx"));
                Verify((object)app,Path.Combine(root,"fill.xlsx"));
                Verify((object)app,Path.Combine(root,"numbers.xlsx"));
            } finally {
                if(owned && !app.Visible && !app.UserControl && app.Workbooks.Count==0) app.Quit();
                if(app!=null) Marshal.ReleaseComObject(app);
            }
        }
    }
}
