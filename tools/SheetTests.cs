// Standalone offline tests. All sample data are fictional. No Office installation is needed.
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml.Linq;
using System.Globalization;
using System.Threading;
using System.Text;
using System.Diagnostics;
using System.Collections.Generic;

namespace Orbit {
    static class SheetTests {
        static readonly XNamespace X=WorkbookSource.X;
        static readonly CancellationToken CT=CancellationToken.None;
        static void Check(bool test,string name) {if(!test) throw new Exception(name);}
        static void Invalid(Action a,string name) {
            bool refused=false;
            try {a();} catch(InvalidDataException) {refused=true;}
            Check(refused,"Expected rejection: "+name);
        }
        static readonly string Root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"books",Guid.NewGuid().ToString("N"));
        static string PathFor(string stem) {return Path.Combine(Root,stem+".xlsx");}
        static string Part(string file,string key) {
            using(var zip=new ZipArchive(File.OpenRead(file),ZipArchiveMode.Read,false))
            using(var stream=new StreamReader(zip.GetEntry(key).Open())) return stream.ReadToEnd();
        }
        static byte[] Fixture(Action<XElement> edit) {
            using(var data=new MemoryStream()) {
                using(var input=Embedded.Open("Examples")) input.CopyTo(data);
                using(var zip=new ZipArchive(data,ZipArchiveMode.Update,true)) {
                    var sheet=zip.GetEntry("xl/worksheets/sheet1.xml");
                    XDocument xml;
                    using(var source=sheet.Open()) xml=XDocument.Load(source);
                    edit(xml.Root);
                    using(var file=sheet.Open()) {file.SetLength(0);xml.Save(file);}
                }
                return data.ToArray();
            }
        }
        static XElement At(XElement root,string address) {
            return root.Descendants(X+"c").Single(c=>(string)c.Attribute("r")==address);
        }
        static SheetReport Run(WorkbookSource book,int index,SheetJob task,string range=null,string dest="",string value="",Plot type=Plot.Auto) {
            var grid=book.Load(index,CT);
            return SheetTeam.Calculate(book,grid,task,range??grid.Range,dest,value,type,CT);
        }
        // Compare package contents, ignoring ZIP entry timestamps set when each copy is generated.
        static void SameSample(string file,string label) {
            string sample="assets/Orbit-"+label+".xlsx";
            using(var src=new ZipArchive(File.OpenRead(file),ZipArchiveMode.Read,false))
            using(var dst=new ZipArchive(File.OpenRead(sample),ZipArchiveMode.Read,false))
            using(var hash=System.Security.Cryptography.SHA256.Create()) {
                Check(src.Entries.Count==dst.Entries.Count,sample+": part count");
                foreach(var e in src.Entries) {
                    var other=dst.GetEntry(e.FullName);
                    Check(other!=null && other.Length==e.Length,sample+": size of "+e.FullName);
                    using(var a=e.Open()) using(var b=other.Open())
                        Check(hash.ComputeHash(a).SequenceEqual(hash.ComputeHash(b)),sample+": stale "+e.FullName);
                }
            }
        }
        static void TestExamples(bool lite) {
            var book=WorkbookSource.Open(null,lite);
            Check(book.Sheets.Count==3,"Demo worksheets");
            var group=SheetBatch.Calculate(book,CT);
            Check(group.Reports.Count==3 && group.Skipped.Count==0 && group.Cells==84 && group.Problems==0,"Batch analysis");
            string all=PathFor(lite?"lite-Batch":"Batch");
            book.Save(group.Reports.ToArray(),all,CT);
            SameSample(all,"Results");
            var joined=WorkbookSource.Open(all,lite);
            Check(Enumerable.Range(0,3).All(i=>joined.Load(i,CT).HasChart) && joined.Load(1,CT).Get(14,4).Value==16215.5,"Batch charts and totals");
            Invalid(()=>SheetBatch.Calculate(joined,CT),"Batch never treats generated results as fresh inputs");
            Check(joined.Load(0,CT).Range=="B2:D13" && joined.Load(2,CT).Range=="B2:D13","Do not count summary twice");
            Invalid(()=>book.Save(new[]{group.Reports[0],group.Reports[0]},PathFor("duplicate"),CT),"Duplicate worksheet");
            Check(Part(all,"xl/charts/chart3.xml").Contains("'Замеры'!$E$2:$E$13"),"Multi-sheet references");
            var surface=Run(book,0,SheetJob.Grades,"B2:D13","","",Plot.Surface);
            string relief=PathFor(lite?"lite-Surface":"Surface");
            book.Save(surface,relief,CT);
            SameSample(relief,"Surface");
            var surfaceXml=XDocument.Parse(Part(relief,"xl/charts/chart1.xml"));
            XNamespace c="http://schemas.openxmlformats.org/drawingml/2006/chart";
            Check(surfaceXml.Descendants(c+"surface3DChart").Elements(c+"ser").Count()==3 &&
                surfaceXml.Descendants(c+"serAx").Count()==1 && surfaceXml.Descendants(c+"f").Any(e=>e.Value=="'Ведомость'!$D$2:$D$13"),"Native 3D surface uses input range");
            Invalid(()=>Run(book,0,SheetJob.Grades,"B2:B5","","",Plot.Surface),"Surface depth");
            Invalid(()=>Run(book,0,SheetJob.Grades,"A2:B5","","",Plot.Surface),"Surface requires numeric cells");
            Invalid(()=>Run(book,0,SheetJob.Grades,"B2:C255","","",Plot.Surface),"Surface limits");
            for(int i=0;i<3;i++) {
                var job=(SheetJob)i;
                var report=Run(book,i,job);
                Check(SheetTeam.Guess(report.Sheet)==job,"Task inference");
                Check(report.Count==12 && report.Valid==12 && report.Missing==0,"Expected valid rows");
                Check(report.Workers<=4 && (!lite || report.Workers==1) && report.Lanes==4,"Worker budget");
                string path=PathFor((lite?"lite-":"")+job);
                book.Save(report,path,CT);
                Check((int)XDocument.Parse(Part(path,"xl/workbook.xml")).Descendants(X+"workbookView").Single().Attribute("activeTab")==i,"Result tab");
                Check(Part(path,"xl/worksheets/sheet"+((i+1)%3+1)+".xml").Length>0,"Other worksheets retained");
                var saved=WorkbookSource.Open(path,lite);
                var sheet=saved.Load(i,CT);
                double number=sheet.Get(2,report.Start).Value;
                Check(Math.Abs(number-new[]{27d,1275d,20.3d}[i])<.0000001,"First result");
                Check(sheet.Text(1,report.Start)==report.Titles[0] && sheet.Get(2,report.Start).Formula,"Real formula with header");
                Check(sheet.HasChart && sheet.LastRow==14,"Native chart and summary");
                if(i==0) Check(sheet.Get(2,6).Value==9,"Grade average");
                if(i==1) Check(Math.Abs(sheet.Get(14,4).Value-report.Summary[1].Value.Value)<.00001,"Invoice total");
                if(i==2) Check(Math.Abs(sheet.Get(2,8).Value-.2)<1e-8,"Reading spread");
                var chart=Part(path,"xl/charts/chart1.xml");
                Check(chart.Contains(i==2?"lineChart":"barChart") && chart.Contains("$13") && chart.Contains("numRef"),"Live chart ranges");
                var original=File.ReadAllBytes(path);
                Invalid(()=>book.Save(report,path,CT),"File collision");
                Check(original.SequenceEqual(File.ReadAllBytes(path)),"Collision left file intact");
                Console.WriteLine("{0}: {1} -> {2}  {3} cells  {4} workers  {5}  summary={6}",job,report.Range,report.Target,
                    report.CellCount,report.Workers,report.Chart,report.Total);
            }
        }
        static void TestGuards() {
            Check(WorkbookSource.Column(16384)=="XFD" && WorkbookSource.ColumnNumber("AA")==27,"Columns");
            foreach(string address in new[]{"","A:B","A0:B7","B5:A6","Z4:AA3","A1:XFE3","A1:A1048577","A1:B2;C3:D4","Б2:Д3"})
                Invalid(()=>WorkbookSource.Bounds(address),address);
            var book=WorkbookSource.Open(null,true);
            Invalid(()=>Run(book,0,SheetJob.Sum,"B2:C13","D"),"Occupied output");
            Invalid(()=>Run(book,0,SheetJob.Grades,"B2:D13","C"),"Overlap");
            Invalid(()=>Run(book,0,SheetJob.Invoice,"B2:D13"),"Wrong input width");
            Invalid(()=>Run(book,0,SheetJob.Sum,"B1:B10001"),"Lite limit");
            Invalid(()=>Run(book,0,SheetJob.Sum,"J1:J100"),"Empty input");
            Invalid(()=>Run(book,0,SheetJob.Number,"A2:D2","","1"),"Single column numbering");
            var changed=Fixture(root=>{
                At(root,"C2").Remove();
                At(root,"C3").SetElementValue(X+"v","0");
                At(root,"C4").SetAttributeValue("t","str");At(root,"C4").SetElementValue(X+"v","текст");
                At(root,"C5").AddFirst(new XElement(X+"f","1+7"));
                At(root,"C6").Remove();
                At(root,"C7").RemoveNodes();At(root,"C7").Add(new XElement(X+"f","1+2"));
                root.Element(X+"sheetData").AddAfterSelf(new XElement(X+"mergeCells",new XElement(X+"mergeCell",new XAttribute("ref","H2:I2"))));
            });
            var edit=new WorkbookSource(changed,null,true);
            Invalid(()=>Run(edit,0,SheetJob.Sum,"B2:D12","H"),"Merged cells");
            var pct=Run(edit,0,SheetJob.Percent,"B2:C7","F");
            Check(pct.Missing==5 && pct.Valid==1 && pct.InputFormulas==2 && !pct.Rows[1][0].Value.HasValue,"Missing, formula cache, text and zero denominator");
            edit.Save(pct,PathFor("percent"),CT);
            var saved=WorkbookSource.Open(PathFor("percent"),true).Load(0,CT);
            Check(saved.Get(3,6).Formula && !saved.Get(3,6).Numeric,"No invented zero");
            var fill=Run(edit,0,SheetJob.Fill,"C2:C7","","=7+3");
            Check(fill.CellCount==2,"Only empty fields");
            edit.Save(fill,PathFor("fill"),CT);
            var filled=WorkbookSource.Open(PathFor("fill"),true).Load(0,CT);
            Check(filled.Text(2,3)=="=7+3" && !filled.Get(2,3).Formula && filled.Get(7,3).Formula,"No formula injection");
            var series=Run(edit,0,SheetJob.Number,"C2:C7","","27");
            Check(series.Rows[0][0].Value==27 && series.Rows[4][0].Value==28,"Numbering");
            Check(Run(book,0,SheetJob.Difference,"B2:C4").Rows[0][0].Value==-1,"Difference");
            Check(Run(book,0,SheetJob.Average,"B2:D3").Rows[0][0].Value==9,"Average");
            Check(Run(book,0,SheetJob.Sum,"B2:D3").Rows[0][0].Value==27,"Sum");
            var locked=Fixture(root=>root.Add(new XElement(X+"sheetProtection",new XAttribute("sheet",1))));
            Invalid(()=>new WorkbookSource(locked,null,false).Load(0,CT),"Protected worksheet");
            Check(new WorkbookSource(locked,null,false).Initial(CT).Index==1,"Protected cover page");
            var blank=new WorkbookSource(Fixture(root=>root.Element(X+"sheetData").RemoveNodes()),null,true);
            Check(blank.Initial(CT).Index==1 && SheetTeam.Guess(blank.Load(0,CT))==SheetJob.Number,"Blank cover and empty worksheet");
            var numbering=Run(blank,0,SheetJob.Number,"A1:A15","","1");
            blank.Save(numbering,PathFor("numbers"),CT);
            Check(WorkbookSource.Open(PathFor("numbers"),true).Load(0,CT).Text(15,1)=="15","Populate a blank worksheet");
            var modified=new WorkbookSource(Fixture(root=>{
                At(root,"B2").Remove();
                At(root,"D2").Remove();
                At(root,"A12").SetElementValue(X+"v","Итого");
                At(root,"A13").SetElementValue(X+"v","Проверил преподаватель");
                root.Descendants(X+"row").Skip(2).First().SetAttributeValue("hidden",1);
            }),null,true);
            var guessed=Run(modified,0,SheetJob.Grades);
            Check(guessed.Range=="B2:D11" && guessed.Missing==1 && guessed.Notice.Contains("Скрытых"),"Blank edges and trailing subtotal");
            Check(SheetBatch.Calculate(modified,CT).Skipped.Count==1,"Hidden row review");
            var simple=new WorkbookSource(Fixture(root=>{
                At(root,"A1").SetElementValue(X+"v","Цена");
                At(root,"B1").SetElementValue(X+"v","Кол-во");
                foreach(var c in root.Descendants(X+"c").Where(c=>((string)c.Attribute("r"))[0]=='A').Skip(1)) {
                    c.SetAttributeValue("t","n");c.SetElementValue(X+"v","0.125");
                }
            }),null,false);
            var withoutId=Run(simple,0,SheetJob.Invoice);
            Check(withoutId.Range=="A2:B13" && withoutId.Rows[0][0].Value==1,"Two columns, no key");
            var basicPrice=Run(simple,0,SheetJob.Invoice,"A4:B4");
            Check(basicPrice.Rows[0][0].Value==1.13,"Half cent rounds away from zero");
            bool stopped=false;
            try {book.Save(Run(book,0,SheetJob.Sum),PathFor("stopped"),new CancellationToken(true));}
            catch(OperationCanceledException){stopped=true;}
            Check(stopped && !File.Exists(PathFor("stopped")),"Cancel before publication");
            Console.WriteLine("OK: 9 jobs, boundaries, existing cells, protected ranges, literal text, cancellation");
        }
        // A small test double for the read-only Excel object model. Never touch a running Office session.
        internal sealed class FakeAddress {
            public string Value="B2:D13";
            public string this[bool absoluteRows,bool absoluteColumns,int style,bool external,object relative] {
                get {
                    if(absoluteRows || absoluteColumns || style!=1 || external) throw new Exception("Expected relative A1 notation");
                    return Value;
                }
            }
        }
        internal sealed class FakeExcel {
            public bool Visible=true,Saved=true;
            public string Name="Замеры",FullName=@"C:\Demo\Проба.xlsx";
            public FakeExcel ActiveSheet {get{return this;}}
            public FakeExcel Selection {get{return this;}}
            int calls;
            public FakeExcel Replacement;
            public FakeExcel ActiveWorkbook {get{return ++calls==1 || Replacement==null?this:Replacement;}}
            public FakeAddress Address=new FakeAddress();
        }
        static void TestSelection() {
            var stub=new FakeExcel();
            var picked=ExcelSelection.ReadWindow(stub);
            Check(picked.File==stub.FullName && picked.Range=="B2:D13" && picked.Sheet==stub.Name,"Selected worksheet");
            stub.Address.Value="B2";
            Check(ExcelSelection.ReadWindow(stub).Range==null,"Single cell uses suggested range");
            stub.Address.Value="A1:B2,D3:E4";
            Invalid(()=>ExcelSelection.ReadWindow(stub),"Non-rectangular selection");
            Invalid(()=>ExcelSelection.ReadWindow(new FakeExcel{Saved=false}),"Unsaved Excel file");
            Invalid(()=>ExcelSelection.ReadWindow(new FakeExcel{Visible=false}),"Hidden Excel");
            Invalid(()=>ExcelSelection.ReadWindow(new FakeExcel{FullName="https://example.invalid/sheet.xlsx"}),"Non-local selection");
            Invalid(()=>ExcelSelection.ReadWindow(new FakeExcel{FullName=@"C:\Demo\Проба.xlsm"}),"Macro workbook");
            Invalid(()=>ExcelSelection.ReadWindow(new FakeExcel{Replacement=new FakeExcel{Name="Счёт"}}),"Changed sheet");
            Invalid(()=>ExcelSelection.ReadWindow(new FakeExcel{Replacement=new FakeExcel{FullName=@"C:\Demo\Other.xlsx"}}),"Changed document");
            Console.WriteLine("OK: simulated Excel selection, file scope and window changes");
        }
        static void Benchmark(int count) {
            bool lite=count<=10000;
            var data=Fixture(root=>{
                var rows=root.Element(X+"sheetData");
                rows.Elements().Skip(1).Remove();
                for(int r=2;r<=count+1;r++) {
                    var row=new XElement(X+"row",new XAttribute("r",r));
                    for(int j=1;j<=4;j++) row.Add(new XElement(X+"c",new XAttribute("r",WorkbookSource.Column(j)+r),new XElement(X+"v",j==1?r:1+(r*j)%10)));
                    rows.Add(row);
                }
            });
            GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();
            long start=GC.GetTotalMemory(true);
            var time=Stopwatch.StartNew();
            var book=new WorkbookSource(data,null,lite);
            var report=Run(book,0,SheetJob.Grades,null,"","",Plot.None);
            var calc=time.ElapsedMilliseconds;
            Check(report.Valid==count && report.CellCount==count*2 && report.Chart==Plot.None,"Large job");
            book.Save(report,PathFor("bench-"+count),CT);
            time.Stop();
            Console.WriteLine("Benchmark rows={0} inputs={1} workers={2} calc+parse={3}ms total={4}ms heap delta={5}MiB process peak={6}MiB",count,
                count*4,report.Workers,calc,time.ElapsedMilliseconds,(GC.GetTotalMemory(false)-start)/1048576,Process.GetCurrentProcess().PeakWorkingSet64/1048576);
            var copy=WorkbookSource.Open(PathFor("bench-"+count),lite).Load(0,CT);
            Check(copy.Get(count+1,6).Numeric && copy.HasResults && copy.LastRow==count+2,"Reopen generated file at the row limit");
        }
        [STAThread] static int Main(string[] args) {
            Console.OutputEncoding=Encoding.UTF8;
            try {
                Directory.CreateDirectory(Root);Console.WriteLine(Root);
                bool excel=args.Length==1 && args[0]=="--excel";
                if(args.Length>0 && !excel) {Benchmark(int.Parse(args[0],CultureInfo.InvariantCulture));return 0;}
                TestExamples(false);TestExamples(true);TestGuards();TestSelection();
                if(excel) ExcelLab.Run(Root);
                return 0;
            } catch(Exception error){Console.Error.WriteLine(error);return 1;}
        }
    }
}
