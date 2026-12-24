using System;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Orbit {
    internal enum SheetJob {Grades,Invoice,Readings,Sum,Average,Difference,Percent,Fill,Number}
    internal enum Plot {Auto,Bars,Lines,Surface,None}
    internal enum CellStyle {Keep,Header,Number,Money,Percent,TotalLabel,Total,TotalMoney}
    internal sealed class Change {
        public int Row,Col,Lane;
        public string Text,Formula;
        public double? Value;
        public CellStyle Style;
        public string Address {get{return WorkbookSource.Column(Col)+Row;}}
        public string Display {
            get {
                if(Text!=null) return Text;
                if(!Value.HasValue) return "—";
                return Value.Value.ToString(Style==CellStyle.Percent?"0.##%":Style==CellStyle.Money || Style==CellStyle.TotalMoney?"#,##0.00":"#,##0.##",SheetTeam.Ru);
            }
        }
    }
    internal sealed class SheetReport {
        public WorkbookSource.Grid Sheet;
        public SheetJob Job;
        public int Left,Top,Right,Bottom,Start,Workers,Lanes,Valid,Missing,CellCount,InputFormulas;
        public string[] Titles;
        public string[] Problems;
        public Change[][] Rows;
        public readonly List<Change> Summary=new List<Change>();
        public Plot Chart;
        public string Notice="";
        public bool Filling {get{return Job==SheetJob.Fill || Job==SheetJob.Number;}}
        public int Last {get{return Filling?Right:Start+Titles.Length-1;}}
        public int Series {get{return Job==SheetJob.Grades?1:0;}}
        public string PlotTitle {get{return Chart==Plot.Surface?"Поверхность по данным "+Range:Job==SheetJob.Invoice?"Стоимость по позициям":Job==SheetJob.Readings?"Среднее по замерам":
            Job==SheetJob.Grades?"Средний балл по студентам":Titles[Series];}}
        public int Count {get{return Bottom-Top+1;}}
        public IEnumerable<Change> Changes() {
            if(!Filling && Top>1) for(int i=0;i<Titles.Length;i++)
                yield return new Change{Row=Top-1,Col=Start+i,Text=Titles[i],Style=CellStyle.Header};
            foreach(var list in Rows) foreach(var item in list) yield return item;
            foreach(var item in Summary) yield return item;
        }
        public string Label(int i) {
            var name=Left>1?Sheet.Text(i+Top,Left-1):"";
            return String.IsNullOrWhiteSpace(name)?(i+Top).ToString():name;
        }
        public string SurfaceSeries(int i) {
            string text=Sheet.Text(Top-1,Left+i);
            if(String.IsNullOrWhiteSpace(text)) return "Столбец "+WorkbookSource.Column(Left+i);
            return text.Length<=64?text:text.Substring(0,Char.IsHighSurrogate(text[63])?63:64);
        }
        public string Range {get{return WorkbookSource.Column(Left)+Top+":"+WorkbookSource.Column(Right)+Bottom;}}
        public string Target {get{return WorkbookSource.Column(Start)+Top+":"+WorkbookSource.Column(Last)+Bottom;}}
        public string Total {
            get {
                if(Filling) return CellCount+" яч.";
                if(Summary.Count>1) return Summary[Summary.Count-1].Display;
                return Valid+" из "+Count;
            }
        }
        public string FirstIssue {get{return Problems.FirstOrDefault(p=>!String.IsNullOrEmpty(p))??"";}}
    }
    internal static class SheetTeam {
        public static readonly CultureInfo Ru=CultureInfo.GetCultureInfo("ru-RU");
        static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
        public static readonly string[] Names={"Ведомость","Счёт","Замеры","Сумма","Среднее","Разность","Доля, %","Пропуски","Нумерация"};
        public static readonly string[] Explanations={
            "По каждой строке посчитаю сумму и средний балл.",
            "Умножу количество на цену и посчитаю итог по счёту.",
            "Посчитаю среднее, минимум, максимум и размах измерений.",
            "Сложу числа в каждой строке выбранного диапазона.",
            "Найду среднее по каждой строке выбранного диапазона.",
            "Вычту второй столбец из первого. Выбери два столбца.",
            "Разделю первый столбец на второй и покажу результат в процентах.",
            "Вставлю значение только в пустые ячейки диапазона.",
            "Заполню пропуски в одном столбце числами по порядку."
        };
        public static readonly string[] ChartNames={"Авто","Столбцы","Линия","3D-рельеф","Без графика"};
        public static SheetJob Guess(WorkbookSource.Grid table) {
            return table.Rows.Count==0?SheetJob.Number:Recognize(table)??SheetJob.Sum;
        }
        public static SheetJob? Recognize(WorkbookSource.Grid table) {
            return table.Suggested;
        }
        static string[] Headers(SheetJob job) {
            switch(job) {
                case SheetJob.Grades:return new[]{"Сумма баллов","Средний балл"};
                case SheetJob.Invoice:return new[]{"Стоимость"};
                case SheetJob.Readings:return new[]{"Среднее","Минимум","Максимум","Размах"};
                case SheetJob.Sum:return new[]{"Сумма"};
                case SheetJob.Average:return new[]{"Среднее"};
                case SheetJob.Difference:return new[]{"Разность"};
                case SheetJob.Percent:return new[]{"Доля, %"};
                default:return new string[0];
            }
        }
        static bool Real(string text,out double n) {
            return Double.TryParse(text.Replace(',','.'),NumberStyles.AllowDecimalPoint|NumberStyles.AllowLeadingSign,Inv,out n) &&
                !Double.IsNaN(n) && !Double.IsInfinity(n) && Math.Abs(n)<1e15;
        }
        static bool Finite(double value) {return !Double.IsInfinity(value) && !Double.IsNaN(value) && Math.Abs(value)<1e300;}
        static string Cell(int c,int r) {return WorkbookSource.Column(c)+r;}
        static double RoundedMoney(double left,double right) {
            try {
                decimal result=(decimal)left*(decimal)right;
                return (double)Math.Round(result,2,MidpointRounding.AwayFromZero);
            } catch(OverflowException){return Double.NaN;}
        }
        // Each worker reads the same immutable snapshot and owns disjoint rows.
        // Changes are published as one reviewed plan. Only the writer touches the .xlsx package.
        public static SheetReport Calculate(WorkbookSource book,WorkbookSource.Grid grid,SheetJob job,string range,string target,
            string filling,Plot chart,CancellationToken cancel,Action<int,int> progress=null) {
            cancel.ThrowIfCancellationRequested();
            var b=WorkbookSource.Bounds(range);
            if(grid==null || grid.Owner!=book || !Enum.IsDefined(typeof(SheetJob),job) || !Enum.IsDefined(typeof(Plot),chart)) throw new InvalidDataException("Выбери задачу.");
            var report=new SheetReport {Sheet=grid,Left=b[0],Top=b[1],Right=b[2],Bottom=b[3],Titles=Headers(job),Job=job};
            int width=b[2]-b[0]+1,rows=report.Count;
            if(chart==Plot.Surface && !report.Filling && (width<2 || width>32 || rows<2 || rows>250))
                throw new InvalidDataException("Для 3D-рельефа выбери 2–32 столбца и 2–250 строк чисел.");
            if(rows>book.RowsLimit || width>128 || (long)rows*width>(book.Lite?90000:400000)) throw new InvalidDataException(
                "Уменьши диапазон. В этом режиме доступно до "+book.RowsLimit.ToString("N0",Ru)+" строк и 128 столбцов.");
            if((job==SheetJob.Invoice || job==SheetJob.Difference || job==SheetJob.Percent) && width!=2)
                throw new InvalidDataException("Выбери ровно два соседних столбца с числами, например B2:C13.");
            if(job==SheetJob.Number && width!=1) throw new InvalidDataException("Для нумерации укажи один столбец, например A2:A20.");
            if(rows*(report.Filling?width:report.Titles.Length)>(book.Lite?40000:200000)) throw new InvalidDataException("Разбей задачу на несколько диапазонов.");
            int dest=String.IsNullOrWhiteSpace(target)?Math.Max(grid.LastColumn,b[2])+1:WorkbookSource.ColumnNumber(target.Trim());
            report.Start=report.Filling?b[0]:dest;
            if(report.Start<1 || report.Last>16384) throw new InvalidDataException("Укажи свободный столбец латиницей.");
            if(!report.Filling && dest<=b[2] && report.Last>=b[0]) throw new InvalidDataException("Результат пересекается с исходными данными.");
            int first=report.Filling?b[1]:Math.Max(1,b[1]-1);
            if(grid.Overlap(report.Start,first,report.Last,b[3])) throw new InvalidDataException("В области записи есть объединённые ячейки или массив формул.");
            if(!report.Filling) {
                for(int r=first;r<=b[3];r++) {
                    if((r&511)==0) cancel.ThrowIfCancellationRequested();
                    for(int c=dest;c<=report.Last;c++) if(grid.Get(r,c)!=null)
                        throw new InvalidDataException(Cell(c,r)+" уже заполнена. Выбери другой столбец или оставь «Авто».");
                }
            }
            string literal=(filling??"").Trim();
            double seed;
            bool numeric=Real(literal,out seed) && !Regex.IsMatch(literal,@"^[-+]?0[0-9]");
            if(job==SheetJob.Fill && (literal.Length==0 || literal.Length>120 || Regex.IsMatch(literal,@"[\p{Cc}\p{Cf}]")))
                throw new InvalidDataException("Введи число или текст длиной до 120 символов.");
            var sequential=new int[rows];
            if(job==SheetJob.Number) {
                if(!numeric || seed!=Math.Truncate(seed) || Math.Abs(seed)>1000000000) throw new InvalidDataException("Укажи первое целое число, например 1.");
                int next=(int)seed;
                for(int i=0;i<rows;i++) if(grid.Get(i+b[1],b[0])==null) sequential[i]=next++;
            }
            report.Rows=new Change[rows][];report.Problems=new string[rows];
            report.Lanes=Math.Min(4,rows);
            report.Workers=Math.Min(report.Lanes,book.Lite?1:Math.Max(1,Math.Min(4,Environment.ProcessorCount-1)));
            int done=0,refs=0;
            var options=new ParallelOptions {MaxDegreeOfParallelism=report.Workers,CancellationToken=cancel};
            Parallel.For(0,report.Lanes,options,lane=>{
                for(int i=lane;i<rows;i+=report.Lanes) {
                    cancel.ThrowIfCancellationRequested();
                    int row=b[1]+i;
                    if(report.Filling) {
                        var cells=new List<Change>();
                        for(int col=b[0];col<=b[2];col++) if(grid.Get(row,col)==null) {
                            var value=new Change{Row=row,Col=col,Lane=lane,Style=CellStyle.Keep};
                            if(job==SheetJob.Number) value.Value=sequential[i];
                            else if(numeric) value.Value=seed;
                            else value.Text=literal;
                            cells.Add(value);
                        }
                        report.Rows[i]=cells.ToArray();
                    } else {
                        int formulas=0;
                        report.Rows[i]=CalculateRow(report,i,lane,ref formulas);
                        if(formulas>0) Interlocked.Add(ref refs,formulas);
                    }
                    int n=Interlocked.Increment(ref done);
                    if(progress!=null && (n==rows || (n%Math.Max(128,rows/30))==0)) progress(n,rows);
                }
            });
            report.InputFormulas=refs;
            // Validate boundaries and cached values independently of the workers.
            for(int i=0;i<rows;i++) {
                cancel.ThrowIfCancellationRequested();
                int prior=0;
                foreach(var item in report.Rows[i]) {
                    if(item.Row!=b[1]+i || item.Col<report.Start || item.Col>report.Last || item.Col<=prior || grid.Get(item.Row,item.Col)!=null
                        || item.Value.HasValue && !Finite(item.Value.Value))
                        throw new InvalidDataException("Не удалось проверить результат в строке "+(i+b[1])+".");
                    prior=item.Col;report.CellCount++;
                }
                if(report.Rows[i].Length>0 && report.Problems[i]==null) report.Valid++;
                else if(report.Problems[i]!=null) report.Missing++;
            }
            if(report.CellCount==0) throw new InvalidDataException("Нет пустых ячеек в этом диапазоне.");
            if(!report.Filling) {
                if(report.Valid==0) throw new InvalidDataException("Нет полных числовых строк. "+report.FirstIssue);
                Summarize(report);
            }
            bool canGraph=!report.Filling && rows>1 && report.Valid>=2 && !grid.HasChart && rows<=5000 && Math.Max(grid.LastColumn,report.Last)<16370 && report.Top<1048500;
            if(!report.Filling && chart==Plot.Surface) {
                if(report.Missing>0) throw new InvalidDataException("Для 3D нужна полная сетка чисел. "+report.FirstIssue);
                if(!canGraph) throw new InvalidDataException("Выбери лист без рисунков и диаграмм со свободным местом справа.");
            }
            report.Chart=canGraph?(chart==Plot.Auto?(job==SheetJob.Readings?Plot.Lines:Plot.Bars):chart):Plot.None;
            var info=new List<string>();
            if(report.Missing>0) info.Add("Проверь строки "+String.Join(", ",Enumerable.Range(0,rows).Where(i=>report.Problems[i]!=null).Take(5).Select(i=>i+report.Top))+
                (report.Missing>5?" и ещё "+(report.Missing-5):"")+". "+report.FirstIssue);
            if(refs>0) info.Add("Для предпросмотра взяты сохранённые результаты формул. Excel пересчитает их при открытии.");
            int hidden=grid.HiddenRows.Count(row=>row>=b[1] && row<=b[3]);
            if(hidden>0) info.Add("Скрытых строк в диапазоне — "+hidden+". Они тоже участвуют в расчёте.");
            if(!report.Filling && !canGraph && chart!=Plot.None) info.Add(grid.HasChart?"На листе уже есть рисунок или график. Сохраняю его.":"Для графика нужно от 2 до 5 000 строк с данными и место справа.");
            report.Notice=String.Join(" ",info);
            return report;
        }
        static Change[] CalculateRow(SheetReport report,int i,int lane,ref int refs) {
            var sheet=report.Sheet;
            int row=report.Top+i,width=report.Right-report.Left+1;
            var values=new double[width];
            string a=Cell(report.Left,row),z=Cell(report.Right,row),span=a+":"+z;
            for(int k=0;k<width;k++) {
                var cell=sheet.Get(row,report.Left+k);
                if(cell!=null && cell.Formula) refs++;
                if(cell==null || !cell.Numeric) {
                    if(report.Problems[i]==null) report.Problems[i]=Cell(report.Left+k,row)+(cell==null?" пуста.":cell.Formula?" без числового результата.":" не содержит числа.");
                } else values[k]=cell.Value;
            }
            var output=new Change[report.Titles.Length];
            string condition="COUNT("+span+")="+width;
            if(report.Job==SheetJob.Percent) {
                if(values[1]==0 && report.Problems[i]==null) report.Problems[i]="В "+z+" делитель равен нулю.";
                condition="AND("+condition+","+z+"<>0)";
            }
            string sum="SUM("+span+")",mean="AVERAGE("+span+")",min="MIN("+span+")",max="MAX("+span+")";
            Action<int,string,double,CellStyle> set=(k,expression,number,style)=>{
                if(!Finite(number) && report.Problems[i]==null) report.Problems[i]="Результат вне допустимого диапазона.";
                output[k]=new Change {Row=row,Col=report.Start+k,Lane=lane,Style=style,
                    Value=report.Problems[i]==null?(double?)number:null,
                    Formula="IFERROR(IF("+condition+","+expression+",\"\"),\"\")"};
            };
            switch(report.Job) {
                case SheetJob.Grades:
                    set(0,sum,values.Sum(),CellStyle.Number);set(1,mean,values.Average(),CellStyle.Number);break;
                case SheetJob.Invoice:
                    set(0,"ROUND("+a+"*"+z+",2)",RoundedMoney(values[0],values[1]),CellStyle.Money);break;
                case SheetJob.Readings:
                    set(0,mean,values.Average(),CellStyle.Number);set(1,min,values.Min(),CellStyle.Number);
                    set(2,max,values.Max(),CellStyle.Number);set(3,max+"-"+min,values.Max()-values.Min(),CellStyle.Number);break;
                case SheetJob.Sum:set(0,sum,values.Sum(),CellStyle.Number);break;
                case SheetJob.Average:set(0,mean,values.Average(),CellStyle.Number);break;
                case SheetJob.Difference:set(0,a+"-"+z,values[0]-values[1],CellStyle.Number);break;
                case SheetJob.Percent:set(0,a+"/"+z,values[1]==0?0:values[0]/values[1],CellStyle.Percent);break;
            }
            if(report.Problems[i]!=null) foreach(var change in output) change.Value=null;
            return output;
        }
        static void Summarize(SheetReport report) {
            var sheet=report.Sheet;
            int r=report.Bottom+1,c=report.Start+report.Series;
            bool invoice=report.Job==SheetJob.Invoice;
            bool add=invoice || report.Job==SheetJob.Sum;
            if(r>1048576 || c<=1 || sheet.Any(r) || sheet.Overlap(1,r,c,r) || report.Job==SheetJob.Percent) return;
            string span=Cell(c,report.Top)+":"+Cell(c,report.Bottom);
            string func=add?"SUM":"AVERAGE";
            var values=report.Rows.Where(row=>row[report.Series].Value.HasValue).Select(row=>row[report.Series].Value.Value).ToArray();
            double number=add?values.Sum():values.Average();
            if(!Finite(number)) throw new InvalidDataException("Итог слишком велик.");
            string expression=func+"("+span+")";
            if(invoice) {number=Math.Round(number,2,MidpointRounding.AwayFromZero);expression="ROUND("+expression+",2)";}
            report.Summary.Add(new Change {Row=r,Col=1,Text=add?"Итого":"Среднее",Style=CellStyle.TotalLabel});
            report.Summary.Add(new Change {Row=r,Col=c,Style=invoice?CellStyle.TotalMoney:CellStyle.Total,
                Value=report.Missing==0?(double?)number:null,
                Formula="IFERROR(IF(COUNT("+span+")="+report.Count+","+expression+",\"\"),\"\")"});
        }
    }
}
