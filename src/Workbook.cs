using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Globalization;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using System.Xml;
using System.Xml.Linq;

namespace Orbit {
    // Parse only the selected .xlsx. Nothing from a cell is executed, opened as a URL or sent to a model.
    internal sealed partial class WorkbookSource {
        internal static readonly XNamespace X="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        internal static readonly XNamespace R="http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        internal static readonly XNamespace P="http://schemas.openxmlformats.org/package/2006/relationships";
        internal static readonly XNamespace T="http://schemas.openxmlformats.org/package/2006/content-types";
        internal const string BookPath="xl/workbook.xml",RelPath="xl/_rels/workbook.xml.rels",TypesPath="[Content_Types].xml";
        readonly byte[] bytes;
        readonly string[] shared;
        readonly List<string> parts=new List<string>();
        public readonly List<string> Sheets=new List<string>();
        public readonly bool Lite,Demo;
        public readonly string Name;
        public readonly string SourcePath;
        public int RowsLimit {get{return Lite?10000:50000;}}
        public static WorkbookSource Open(string path,bool lite) {
            if(path!=null && !String.Equals(Path.GetExtension(path),".xlsx",StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Выбери книгу Excel в формате .xlsx.");
            using(var file=path==null?Embedded.Open("Examples"):(Stream)new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite)) {
                if(file.Length>(lite?12:32)*1048576L) throw new InvalidDataException("Слишком большая книга. Сохрани нужный лист отдельно.");
                using(var reader=new BinaryReader(file)) return new WorkbookSource(reader.ReadBytes((int)file.Length),path,lite);
            }
        }
        internal WorkbookSource(byte[] source,string path,bool lite) {
            Name=path==null?"Пример Orbit.xlsx":Path.GetFileName(path);
            SourcePath=path;Demo=path==null;Lite=lite;bytes=source;
            using(var zip=ReadOnlyZip()) {
                long remaining=(Lite?48L:128L)*1048576;
                var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                if (zip.Entries.Count>2000) throw new InvalidDataException("Слишком сложная книга.");
                foreach(var e in zip.Entries) {
                    var part=e.FullName;
                    if(!names.Add(part) || part.Contains("..") || part.Contains("\\") || part.StartsWith("/") || part.Contains(":"))
                        throw new InvalidDataException("Некорректная структура книги.");
                    if(e.Length>remaining || e.Length<0) throw new InvalidDataException("Слишком много данных для предварительного просмотра.");
                    remaining-=e.Length;
                    if(Regex.IsMatch(part,@"(?:^|/)(?:vbaProject|activeX|macrosheets|externalLinks|embeddings|connections\.xml|queryTables|_xmlsignatures|ctrlProps)",RegexOptions.IgnoreCase))
                        throw new InvalidDataException("Сохрани обычную книгу без макросов, подписей и внешних подключений.");
                }
                var types=ReadPart(zip,TypesPath);
                var workbookType=types.Root.Elements(T+"Override").SingleOrDefault(e=>(string)e.Attribute("PartName")=="/"+BookPath)
                    ??types.Root.Elements(T+"Default").SingleOrDefault(e=>(string)e.Attribute("Extension")=="xml");
                if(workbookType==null || (string)workbookType.Attribute("ContentType")!="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml" ||
                    types.Root.Elements().Any(e=>Regex.IsMatch((string)e.Attribute("ContentType")??"","macroEnabled|vbaProject|activeX|oleObject",RegexOptions.IgnoreCase)))
                    throw new InvalidDataException("Поддерживаются только обычные книги .xlsx.");
                foreach(var e in zip.Entries.Where(item=>item.FullName.EndsWith(".rels",StringComparison.OrdinalIgnoreCase))) {
                    if(ReadPart(zip,e.FullName).Root.Elements(P+"Relationship").Any(link=>
                        String.Equals((string)link.Attribute("TargetMode"),"External",StringComparison.OrdinalIgnoreCase) &&
                        (string)link.Attribute("Type")!=R.NamespaceName+"/hyperlink"))
                        throw new InvalidDataException("Сохрани копию без внешних подключений.");
                }
                var book=ReadPart(zip,BookPath);
                if(book.Root.Name!=X+"workbook" || book.Root.Element(X+"sheets")==null) throw new InvalidDataException("Формат книги не поддерживается.");
                if(book.Root.Element(X+"workbookProtection")!=null) throw new InvalidDataException("Книга защищена. Для работы нужна доступная для редактирования копия.");
                var rels=ReadPart(zip,RelPath);
                foreach(var sheet in book.Root.Element(X+"sheets").Elements(X+"sheet")) {
                    string state=(string)sheet.Attribute("state");
                    if(state!=null && state!="visible") continue;
                    string id=(string)sheet.Attribute(R+"id");
                    var link=rels.Root.Elements(P+"Relationship").SingleOrDefault(e=>(string)e.Attribute("Id")==id);
                    if(link==null || (string)link.Attribute("Type")!=R.NamespaceName+"/worksheet") continue;
                    string file=Resolve(BookPath,(string)link.Attribute("Target"));
                    if(!file.StartsWith("xl/worksheets/",StringComparison.Ordinal) || zip.GetEntry(file)==null)
                        throw new InvalidDataException("Не найден рабочий лист.");
                    Sheets.Add((string)sheet.Attribute("name"));parts.Add(file);
                }
                if(Sheets.Count==0) throw new InvalidDataException("Нет видимых листов с данными.");
                shared=zip.GetEntry("xl/sharedStrings.xml")==null?new string[0]:
                    ReadPart(zip,"xl/sharedStrings.xml").Root.Elements(X+"si").Select(TextOf).ToArray();
            }
        }
        ZipArchive ReadOnlyZip(){return new ZipArchive(new MemoryStream(bytes,false),ZipArchiveMode.Read,false);}
        static string Resolve(string source,string target) {
            if(String.IsNullOrEmpty(target) || target.Contains(":") || target.Contains("\\") || target.StartsWith("//"))
                throw new InvalidDataException("Неизвестный адрес листа.");
            var url=new Uri(new Uri("https://book.invalid/"+source),target);
            if(url.Host!="book.invalid" || url.Query!="" || url.Fragment!="") throw new InvalidDataException();
            return url.AbsolutePath.TrimStart('/');
        }
        XDocument ReadPart(ZipArchive zip,string name) {
            var entry=zip.GetEntry(name);
            int limit=(name.StartsWith("xl/worksheets/",StringComparison.Ordinal) && name.EndsWith(".xml",StringComparison.Ordinal)
                ? (Lite?12:40) : (Lite?8:24))*1048576;
            if(entry==null || entry.Length>limit) throw new InvalidDataException("Часть книги недоступна или слишком велика.");
            var options=new XmlReaderSettings {DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,
                MaxCharactersInDocument=limit,MaxCharactersFromEntities=256};
            using(var file=entry.Open())
            using(var reader=XmlReader.Create(file,options)) return XDocument.Load(reader,LoadOptions.PreserveWhitespace);
        }
        static string TextOf(XElement cell) {
            if(cell==null) return "";
            return String.Concat(cell.Descendants(X+"t").Where(t=>t.Parent.Name!=X+"rPh").Select(t=>t.Value));
        }
        string Value(XElement c) {
            string type=(string)c.Attribute("t");
            if(type=="inlineStr") return TextOf(c.Element(X+"is"));
            string value=(string)c.Element(X+"v")??"";
            if(type!="s") return value;
            int index;
            if(!Int32.TryParse(value,out index) || index<0 || index>=shared.Length) throw new InvalidDataException("Не найдена строка в справочнике книги.");
            return shared[index];
        }
        internal static string Column(int number) {
            if(number<1 || number>16384) throw new InvalidDataException("Столбец вне листа.");
            string name="";
            while(number>0) {number--;name=(char)(65+number%26)+name;number/=26;}
            return name;
        }
        internal static int ColumnNumber(string name) {
            if(String.IsNullOrEmpty(name) || name.Length>3) return 0;
            int k=0;
            foreach(char c in name.ToUpperInvariant()) {
                if(c<'A' || c>'Z') return 0;
                k=k*26+(int)c-64;
            }
            return k>16384?0:k;
        }
        static readonly Regex Address=new Regex(@"\A([A-Z]{1,3})([1-9][0-9]{0,6})\z",RegexOptions.CultureInvariant);
        static readonly Regex Area=new Regex(@"\A([A-Z]{1,3})([1-9][0-9]{0,6}):([A-Z]{1,3})([1-9][0-9]{0,6})\z",RegexOptions.CultureInvariant);
        internal sealed class Grid {
            public WorkbookSource Owner;
            public int Index,LastColumn,LastRow,FirstRow=Int32.MaxValue;
            public string Name,Path,Range;
            public readonly Dictionary<int,Dictionary<int,Cell>> Rows=new Dictionary<int,Dictionary<int,Cell>>();
            public readonly List<int[]> Merged=new List<int[]>();
            public bool HasChart,HasResults;
            public SheetJob? Suggested;
            public readonly HashSet<int> HiddenRows=new HashSet<int>();
            public bool Overlap(int left,int first,int right,int last) {
                return Merged.Any(a=>a[0]<=right && a[2]>=left && a[1]<=last && a[3]>=first);
            }
            public Cell Get(int r,int c) {
                Dictionary<int,Cell> row;
                Cell value;
                return Rows.TryGetValue(r,out row) && row.TryGetValue(c,out value)?value:null;
            }
            public string Text(int r,int c) {var value=Get(r,c);return value==null?"":value.Text;}
            public bool IsMerged(int r,int c) {return Merged.Any(a=>a[0]<=c && a[2]>=c && a[1]<=r && a[3]>=r);}
            public bool Any(int row) {Dictionary<int,Cell> cells;return Rows.TryGetValue(row,out cells) && cells.Values.Any(c=>c.Present);}
        }
        internal sealed class Cell {
            public string Text;
            public bool Present,Formula,Numeric;
            public double Value;
        }
        internal static int[] Bounds(string text) {
            var m=Area.Match((text??"").Trim().ToUpperInvariant().Replace("$",""));
            if(!m.Success) throw new InvalidDataException("Укажи диапазон данных латиницей, например B2:D13.");
            int left=ColumnNumber(m.Groups[1].Value),right=ColumnNumber(m.Groups[3].Value);
            int top=Int32.Parse(m.Groups[2].Value),bottom=Int32.Parse(m.Groups[4].Value);
            if(left==0 || right<left || top<1 || bottom<top || bottom>1048576)
                throw new InvalidDataException("Проверь границы диапазона.");
            return new[]{left,top,right,bottom};
        }
        public Grid Initial(CancellationToken cancel) {
            Grid empty=null;
            InvalidDataException error=null;
            for(int i=0;i<Sheets.Count;i++) {
                cancel.ThrowIfCancellationRequested();
                try {
                    var grid=Load(i,cancel);
                    if(grid.Rows.Count>0) return grid;
                    if(empty==null) empty=grid;
                } catch(InvalidDataException ex){if(error==null) error=ex;}
            }
            if(empty!=null) return empty;
            throw error??new InvalidDataException("Нет доступных видимых листов.");
        }
        public Grid Load(int index,CancellationToken cancel) {
            if(index<0 || index>=Sheets.Count) throw new ArgumentOutOfRangeException();
            var grid=new Grid {Owner=this,Index=index,Name=Sheets[index],Path=parts[index]};
            using(var zip=ReadOnlyZip()) {
                var sheet=ReadPart(zip,grid.Path).Root;
                var table=sheet.Element(X+"sheetData");
                if(table==null || sheet.Name!=X+"worksheet") throw new InvalidDataException("Не удалось прочитать лист.");
                if(sheet.Element(X+"sheetProtection")!=null) throw new InvalidDataException("Этот лист защищён от редактирования.");
                grid.HasChart=sheet.Element(X+"drawing")!=null;
                int count=0,lastRow=0;
                foreach(var row in table.Elements(X+"row")) {
                    cancel.ThrowIfCancellationRequested();
                    int number=(int?)row.Attribute("r")??0;
                    if(number<=lastRow || number>1048576) throw new InvalidDataException("Неверная нумерация строк.");
                    lastRow=number;
                    if((bool?)row.Attribute("hidden")==true) grid.HiddenRows.Add(number);
                    var data=new Dictionary<int,Cell>();
                    int lastCol=0;
                    foreach(var c in row.Elements(X+"c")) {
                        if(++count>(Lite?100000:410000)) throw new InvalidDataException("Слишком много ячеек. Сохрани нужный диапазон в отдельную книгу.");
                        var address=Address.Match((string)c.Attribute("r")??"");
                        int col=address.Success?ColumnNumber(address.Groups[1].Value):0;
                        if(col<=lastCol || Int32.Parse(address.Groups[2].Value)!=number)
                            throw new InvalidDataException("Ошибка в адресах ячеек.");
                        lastCol=col;
                        var cell=new Cell {Text=Value(c), Formula=c.Element(X+"f")!=null};
                        if(cell.Formula && c.Element(X+"f").Attribute("ref")!=null) {
                            var group=(string)c.Element(X+"f").Attribute("ref");
                            if(group.Contains(":")) {
                                if(grid.Merged.Count>=2048) throw new InvalidDataException("Слишком много групп формул.");
                                grid.Merged.Add(Bounds(group));
                            }
                        }
                        cell.Present=cell.Text.Length>0 || cell.Formula || c.Element(X+"is")!=null;
                        if(!cell.Present) continue;
                        string type=(string)c.Attribute("t")??"n";
                        cell.Numeric=type=="n" && Double.TryParse(cell.Text,NumberStyles.Float,CultureInfo.InvariantCulture,out cell.Value)
                            && !Double.IsNaN(cell.Value) && !Double.IsInfinity(cell.Value);
                        data.Add(col,cell);
                        grid.LastColumn=Math.Max(grid.LastColumn,col);
                        grid.LastRow=Math.Max(grid.LastRow,number);grid.FirstRow=Math.Min(grid.FirstRow,number);
                    }
                    if(data.Count>0) grid.Rows.Add(number,data);
                }
                if (sheet.Element(X+"mergeCells")!=null)
                    foreach(var group in sheet.Element(X+"mergeCells").Elements(X+"mergeCell")) {
                        if(grid.Merged.Count>=2048) throw new InvalidDataException("Слишком много объединённых ячеек.");
                        var rect=Bounds((string)group.Attribute("ref"));
                        grid.Merged.Add(rect);grid.LastColumn=Math.Max(grid.LastColumn,rect[2]);
                    }
                Suggest(grid,cancel);
                return grid;
            }
        }
    }
}
