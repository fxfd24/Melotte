using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;

namespace Orbit {
    // Limit memory across worksheets. Only recognized layouts enter the batch.
    // Unknown, hidden and protected worksheets remain untouched in the output.
    internal sealed class SheetBatch {
        internal readonly List<SheetReport> Reports=new List<SheetReport>();
        internal readonly List<string> Skipped=new List<string>();
        public int Cells {get{return Reports.Sum(s=>s.CellCount);}}
        public int Problems {get{return Reports.Sum(s=>s.Missing);}}
        public string Description {
            get {
                var lines=new List<string>();
                foreach(var s in Reports) {
                    lines.Add(s.Sheet.Name+"   ·   "+SheetTeam.Names[(int)s.Job]+"   ·   "+s.Range+" → "+s.Target+
                        (s.Missing>0?"   ·   Строк с пропусками: "+s.Missing:""));
                }
                if(Skipped.Count>0) lines.Add("\nЛисты без изменений\n"+String.Join("\n",Skipped));
                return String.Join("\n",lines);
            }
        }
        public static SheetBatch Calculate(WorkbookSource book,CancellationToken cancel,Action<string> progress=null) {
            var batch=new SheetBatch();
            if(book.Sheets.Count>12) throw new InvalidDataException("Для расчёта книги целиком доступно до 12 видимых листов. Обработай отдельно нужные листы.");
            int remaining=book.Lite?90000:300000;
            int writes=book.Lite?40000:200000;
            for(int i=0;i<book.Sheets.Count;i++) {
                cancel.ThrowIfCancellationRequested();
                if(progress!=null) progress("Лист "+(i+1)+" из "+book.Sheets.Count+"   ·   "+book.Sheets[i]);
                try {
                    var sheet=book.Load(i,cancel);
                    var job=SheetTeam.Recognize(sheet);
                    if(sheet.HasResults) {batch.Skipped.Add(sheet.Name+"   ·   Уже есть итоговые столбцы.");continue;}
                    if(sheet.HiddenRows.Count>0) {batch.Skipped.Add(sheet.Name+"   ·   Есть скрытые строки. Проверь диапазон вручную.");continue;}
                    if(!job.HasValue) {
                        batch.Skipped.Add(sheet.Name+"   ·   Выбери задачу вручную.");continue;
                    }
                    int cells=sheet.Rows.Values.Sum(row=>row.Count);
                    if(cells>remaining || writes<=0) throw new InvalidDataException("Превышен общий лимит. Открой лист отдельно.");
                    var result=SheetTeam.Calculate(book,sheet,job.Value,sheet.Range,"","",Plot.Auto,cancel);
                    if(result.CellCount>writes) throw new InvalidDataException("Превышен общий лимит. Открой лист отдельно.");
                    remaining-=cells;writes-=result.CellCount;
                    batch.Reports.Add(result);
                } catch(InvalidDataException ex){batch.Skipped.Add(book.Sheets[i]+"   ·   "+ex.Message);}
            }
            if(batch.Reports.Count==0) throw new InvalidDataException("Нет подходящих листов. Выбери задачу и диапазон для одного листа.");
            return batch;
        }
    }
}
