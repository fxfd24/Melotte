using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using System.Globalization;
using System.Collections.Generic;
using System.Threading;

namespace Orbit {
    internal sealed partial class WorkbookSource {
        static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
        // The source is a read-only snapshot. Publish by an atomic same-directory rename without replacement.
        public void Save(SheetReport report,string filename,CancellationToken cancel) {
            Save(new[]{report},filename,cancel);
        }
        public void Save(SheetReport[] reports,string filename,CancellationToken cancel) {
            if(reports==null || reports.Length==0 || reports.Any(report=>report==null || report.Sheet.Owner!=this || report.CellCount==0)
                || reports.Select(report=>report.Sheet.Path).Distinct().Count()!=reports.Length) throw new InvalidDataException("Проверь выбранные листы.");
            cancel.ThrowIfCancellationRequested();
            string path=Path.GetFullPath(filename);
            if(!String.Equals(Path.GetExtension(path),".xlsx",StringComparison.OrdinalIgnoreCase) || Path.GetFileName(path).Contains(":"))
                throw new InvalidDataException("Для копии нужен файл .xlsx.");
            if(File.Exists(path) || (SourcePath!=null && String.Equals(path,Path.GetFullPath(SourcePath),StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException("Это имя занято. Выбери новое имя для копии.");
            string temp=Path.Combine(Path.GetDirectoryName(path),".orbit-"+Guid.NewGuid().ToString("N")+".tmp");
            bool own=false;
            try {
                using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {
                    own=true;
                    Write(reports,output,cancel);
                    output.Flush(true);
                }
                cancel.ThrowIfCancellationRequested();
                using(var check=new ZipArchive(File.OpenRead(temp),ZipArchiveMode.Read,false)) {
                    if(reports.Any(report=>check.GetEntry(report.Sheet.Path)==null) || check.GetEntry(BookPath)==null || check.GetEntry(TypesPath)==null)
                        throw new InvalidDataException("Не удалось проверить сохранённую книгу.");
                }
                cancel.ThrowIfCancellationRequested();
                File.Move(temp,path);own=false;
            } finally {
                if(own) try { File.Delete(temp); } catch(IOException) {} catch(UnauthorizedAccessException) {}
            }
        }
        static XDocument Document(XElement root) {return new XDocument(new XDeclaration("1.0","UTF-8","yes"),root);}
        static void Declare(XDocument types,string path,string content) {
            if(types.Root.Elements(T+"Override").Any(e=>(string)e.Attribute("PartName")=="/"+path))
                throw new InvalidDataException("Часть с таким именем уже есть в книге.");
            types.Root.Add(new XElement(T+"Override",new XAttribute("PartName","/"+path),new XAttribute("ContentType",content)));
        }
        static string Relate(XDocument relationships,string target,string kind) {
            int n=1;
            while(relationships.Root.Elements().Any(r=>(string)r.Attribute("Id")=="rIdOrbit"+n)) n++;
            string id="rIdOrbit"+n;
            relationships.Root.Add(new XElement(P+"Relationship",new XAttribute("Id",id),new XAttribute("Target",target),
                new XAttribute("Type",R.NamespaceName+"/"+kind)));
            return id;
        }
        static void Before(XElement parent,XElement element,params string[] next) {
            var following=parent.Elements().FirstOrDefault(e=>next.Contains(e.Name.LocalName));
            if(following!=null) following.AddBeforeSelf(element);else parent.Add(element);
        }
        static void SetDimension(XElement root,SheetReport report) {
            int x=report.Start,y=report.Filling?report.Top:Math.Max(1,report.Top-1),z=report.Last,
                w=report.Bottom+(report.Summary.Count>0?1:0);
            if(report.Summary.Count>0) x=1;
            var dim=root.Element(X+"dimension");
            if(dim==null) return; // It is optional. Do not invent bounds for other content.
            string range=(string)dim.Attribute("ref");
            int[] d=Bounds(range.Contains(":")?range:range+":"+range);
            dim.SetAttributeValue("ref",Column(Math.Min(x,d[0]))+Math.Min(y,d[1])+":"+Column(Math.Max(z,d[2]))+Math.Max(w,d[3]));
        }
        static void Widen(XElement root,SheetReport report) {
            if(report.Filling) return;
            var columns=root.Elements(X+"cols").LastOrDefault();
            if(columns==null) {columns=new XElement(X+"cols");root.Element(X+"sheetData").AddBeforeSelf(columns);}
            for(int i=report.Start;i<=report.Last;i++) {
                if(root.Elements(X+"cols").Elements(X+"col").Any(e=>(int)e.Attribute("min")<=i && (int)e.Attribute("max")>=i)) continue;
                var entry=new XElement(X+"col",new XAttribute("min",i),new XAttribute("max",i),
                    new XAttribute("width",19),new XAttribute("customWidth",1));
                var after=columns.Elements(X+"col").FirstOrDefault(e=>(int)e.Attribute("min")>i);
                if(after==null) columns.Add(entry);else after.AddBeforeSelf(entry);
            }
        }
        static void ApplyCell(XElement cell,Change change,Dictionary<CellStyle,int> styles) {
            if(cell.Element(X+"f")!=null || cell.Element(X+"is")!=null || !String.IsNullOrEmpty((string)cell.Element(X+"v")))
                throw new InvalidDataException(change.Address+" уже занята. Книга не изменена.");
            cell.SetAttributeValue("r",change.Address);
            if(change.Style!=CellStyle.Keep) cell.SetAttributeValue("s",styles[change.Style]);
            cell.Elements(X+"v").Remove();
            cell.SetAttributeValue("t",null);
            if(change.Text!=null) {
                // User strings are always literal values, including leading '=', '+', '-' or '@'.
                cell.SetAttributeValue("t","inlineStr");
                string literal=System.Text.RegularExpressions.Regex.Replace(change.Text,@"_(?=x[0-9A-Fa-f]{4}_)","_x005F_");
                Before(cell,new XElement(X+"is",new XElement(X+"t",new XAttribute(XNamespace.Xml+"space","preserve"),literal)),"extLst");
            } else {
                if(change.Formula!=null) Before(cell,new XElement(X+"f",change.Formula),"extLst");
                if(change.Value.HasValue) Before(cell,new XElement(X+"v",change.Value.Value.ToString("G15",Inv)),"extLst");
                else {
                    cell.SetAttributeValue("t","str");
                    Before(cell,new XElement(X+"v",""),"extLst");
                }
            }
        }
        static void AppendResults(XElement root,SheetReport report,Dictionary<CellStyle,int> styles,CancellationToken cancel) {
            SetDimension(root,report);Widen(root,report);
            var data=root.Element(X+"sheetData");
            var rows=data.Elements(X+"row").ToArray();
            int pos=0,previous=0;
            foreach(var row in rows) {
                int n=(int)row.Attribute("r");
                if(n<=previous) throw new InvalidDataException("Строки листа идут не по порядку.");
                previous=n;
            }
            int current=0;XElement target=null;
            XElement[] existing=null;
            int k=0;
            foreach(var change in report.Changes()) {
                if(change.Row!=current) {
                    cancel.ThrowIfCancellationRequested();
                    if(change.Row<current) throw new InvalidDataException();
                    current=change.Row;
                    while(pos<rows.Length && (int)rows[pos].Attribute("r")<current) pos++;
                    if(pos<rows.Length && (int)rows[pos].Attribute("r")==current) target=rows[pos];
                    else {
                        target=new XElement(X+"row",new XAttribute("r",current));
                        if(pos<rows.Length) rows[pos].AddBeforeSelf(target);else data.Add(target);
                    }
                    target.SetAttributeValue("spans",null);
                    existing=target.Elements(X+"c").ToArray();k=0;
                }
                while(k<existing.Length && ColumnNumber(Address.Match((string)existing[k].Attribute("r")).Groups[1].Value)<change.Col) k++;
                XElement cell;
                if(k<existing.Length && (string)existing[k].Attribute("r")==change.Address) cell=existing[k++];
                else {
                    cell=new XElement(X+"c");
                    if(k<existing.Length) existing[k].AddBeforeSelf(cell);else Before(target,cell,"extLst");
                }
                ApplyCell(cell,change,styles);
            }
        }
        static void Recalculate(XDocument book,XDocument relationships,XDocument types,HashSet<string> skip) {
            var props=book.Root.Element(X+"calcPr");
            if(props==null) {
                props=new XElement(X+"calcPr");
                Before(book.Root,props,"oleSize","customWorkbookViews","pivotCaches","smartTagPr","smartTagTypes","webPublishing","fileRecoveryPr","webPublishObjects","extLst");
            }
            props.SetAttributeValue("fullCalcOnLoad",1);
            props.SetAttributeValue("forceFullCalc",1);
            props.SetAttributeValue("calcMode","auto");
            foreach(var chain in relationships.Root.Elements(P+"Relationship").Where(e=>(string)e.Attribute("Type")==R.NamespaceName+"/calcChain").ToArray()) {
                string path=Resolve(BookPath,(string)chain.Attribute("Target"));
                if(path!="xl/calcChain.xml") throw new InvalidDataException("Необычная цепочка вычислений. Сохрани книгу заново в Excel.");
                skip.Add(path);
                types.Root.Elements(T+"Override").Where(e=>(string)e.Attribute("PartName")=="/"+path).Remove();chain.Remove();
            }
        }
        void Write(SheetReport[] reports,Stream output,CancellationToken cancel) {
            using(var zip=ReadOnlyZip())
            using(var result=new ZipArchive(output,ZipArchiveMode.Create,true)) {
                var changes=new Dictionary<string,XDocument>();
                var skip=new HashSet<string>();
                var types=changes[TypesPath]=ReadPart(zip,TypesPath);
                var rels=changes[RelPath]=ReadPart(zip,RelPath);
                var book=changes[BookPath]=ReadPart(zip,BookPath);
                var styles=reports.All(report=>report.Filling)?null:AddStyles(zip,changes,types,rels);
                // Open the result sheet in new workbooks while preserving existing window and tab groups.
                if(book.Root.Element(X+"bookViews")==null) {
                    var tabs=book.Root.Element(X+"sheets");
                    int index=tabs.Elements(X+"sheet").TakeWhile(e=>(string)e.Attribute("name")!=reports[0].Sheet.Name).Count();
                    tabs.AddBeforeSelf(new XElement(X+"bookViews",new XElement(X+"workbookView",new XAttribute("activeTab",index))));
                }
                Recalculate(book,rels,types,skip);
                foreach(var report in reports) {
                    cancel.ThrowIfCancellationRequested();
                    string path=report.Sheet.Path;
                    var sheet=changes[path]=ReadPart(zip,path);
                    AppendResults(sheet.Root,report,styles,cancel);
                    if(report.Chart!=Plot.None) AddChart(zip,report,changes,types,cancel);
                }
                var buffer=new byte[65536];
                foreach(var entry in zip.Entries) {
                    cancel.ThrowIfCancellationRequested();
                    if(changes.ContainsKey(entry.FullName) || skip.Contains(entry.FullName)) continue;
                    using(var from=entry.Open())
                    using(var to=result.CreateEntry(entry.FullName,CompressionLevel.Fastest).Open()) {
                        int n;long written=0;
                        while((n=from.Read(buffer,0,buffer.Length))>0) {
                            cancel.ThrowIfCancellationRequested();written+=n;
                            if(written>entry.Length) throw new InvalidDataException("Неверный размер части книги.");
                            to.Write(buffer,0,n);
                        }
                        if(written!=entry.Length) throw new InvalidDataException("Неполная книга.");
                    }
                }
                foreach(var part in changes) {
                    cancel.ThrowIfCancellationRequested();
                    using(var entry=result.CreateEntry(part.Key,CompressionLevel.Fastest).Open())
                    using(var writer=XmlWriter.Create(entry,new XmlWriterSettings {Encoding=new UTF8Encoding(false),Indent=false}))
                        part.Value.Save(writer);
                }
            }
        }
    }
}
