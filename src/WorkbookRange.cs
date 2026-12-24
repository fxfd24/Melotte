using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

namespace Orbit {
    internal sealed partial class WorkbookSource {
        // Infer a rectangular block from short headings. Never treat its first row as the
        // definitive list of populated columns. It may contain the very gaps we want to find.
        static readonly Regex Units=new Regex(@"\b(количеств\w*|кол во|кол|шт|quantity|qty|units)\b");
        static readonly Regex Price=new Regex(@"\b(цена|цену|price|rate)\b");
        static readonly Regex Sensor=new Regex(@"\b(замер\w*|датчик\w*|измерен\w*|температур\w*|опыт\w*|sensor\w*|reading\w*)\b");
        static readonly Regex Grade=new Regex(@"\b(балл\w*|оценк\w*|задани\w*|экзамен\w*|контрольн\w*|лаб\w*|тест\w*|score\w*|grade\w*|exam\w*)\b");
        static readonly Regex Axis=new Regex(@"^(код|студент\w*|время|дата|номер|ид|id|time|date|student\w*|код студента|фио|п п|день|группа)( |$)");
        static readonly Regex Computed=new Regex(@"^(сумма|итого|среднее|средний балл|стоимость|итог|размах|максимум|минимум|total|amount|average)( |$)");
        static readonly Regex TotalLine=new Regex(@"^(итого|всего|итог|среднее|средний балл|total|subtotal|average)( |$)");
        static string Heading(Grid grid,int row,int col) {
            var c=grid.Get(row,col);
            if(c==null || c.Numeric || c.Formula || c.Text.Length>160) return "";
            return Mini.Clean(c.Text);
        }
        static void Suggest(Grid grid,CancellationToken cancel) {
            if(grid.Rows.Count==0) {grid.Range="A1:A10";return;}
            var rows=grid.Rows.Keys.OrderBy(n=>n).ToArray();
            int first=0,a=0,z=0;
            // A title, date or student ID above the header must not shift the calculation.
            foreach(int r in rows.Take(64)) {
                if(r==grid.LastRow) break;
                int quantity=0,price=0;
                var scores=new List<int>();
                var readings=new List<int>();
                foreach(int c in grid.Rows[r].Keys.OrderBy(c=>c).Take(256)) {
                    string label=Heading(grid,r,c);
                    if(label.Length==0 || Computed.IsMatch(label) || Axis.IsMatch(label)) continue;
                    if(Units.IsMatch(label)) quantity=c;
                    if(Price.IsMatch(label)) price=c;
                    if(Grade.IsMatch(label)) scores.Add(c);
                    if(Sensor.IsMatch(label)) readings.Add(c);
                }
                bool invoice=quantity>0 && price>0 && Math.Abs(quantity-price)==1;
                var hits=readings.Count>scores.Count?readings:scores;
                if(!invoice && hits.Count==0) continue;
                int left=invoice?Math.Min(quantity,price):hits.First(),right=invoice?Math.Max(quantity,price):hits.Last();
                if(right-left>=128 || !rows.Where(n=>n>r).Take(16).Any(n=>
                    grid.Rows[n].Any(p=>p.Key>=left && p.Key<=right && (p.Value.Numeric || p.Value.Formula)))) continue;
                if(!invoice && hits.Count==1 && grid.Rows[r].Count==1) continue;
                first=r+1;a=left;z=right;
                grid.Suggested=invoice?SheetJob.Invoice:hits==readings?SheetJob.Readings:SheetJob.Grades;
                break;
            }
            if(first==0) {
                first=rows.FirstOrDefault(r=>grid.Rows[r].Values.Any(c=>c.Numeric || c.Formula));
                if(first==0) {grid.Range="A"+rows[0]+":A"+rows.Last();return;}
                var columns=rows.Where(r=>r>=first).Take(24)
                    .SelectMany(r=>grid.Rows[r]).Where(p=>p.Value.Numeric || p.Value.Formula)
                    .Select(p=>p.Key).Distinct().OrderBy(c=>c).ToList();
                var used=columns.Where(c=>!Computed.IsMatch(Heading(grid,first-1,c)) && !Axis.IsMatch(Heading(grid,first-1,c))
                    && !grid.Text(first-1,c).Contains("№")).ToArray();
                if(used.Length==0) used=columns.ToArray();
                a=used.First();z=used.Last();
                string title=Mini.Clean(grid.Name+" "+String.Join(" ",Enumerable.Range(1,Math.Min(45,grid.LastColumn)).Select(c=>Heading(grid,first-1,c))));
                if(z-a==1 && Regex.IsMatch(title,@"\b(счет|invoice|цена|price|количество|qty)\b")) grid.Suggested=SheetJob.Invoice;
                else if(Sensor.IsMatch(title) || Regex.IsMatch(title,@"\b(время|time)\b")) grid.Suggested=SheetJob.Readings;
                else if(Grade.IsMatch(title) || Regex.IsMatch(title,@"\b(ведомост\w*|студент\w*|student\w*)\b")) grid.Suggested=SheetJob.Grades;
            }
            grid.HasResults=grid.Rows.ContainsKey(first-1) && grid.Rows[first-1].Keys.Any(c=>Computed.IsMatch(Heading(grid,first-1,c)));
            int end=first;
            foreach(int r in rows) {
                if(r<first) continue;
                if((r&511)==0) cancel.ThrowIfCancellationRequested();
                if(r>first && (TotalLine.IsMatch(Heading(grid,r,1)) || a>2 && TotalLine.IsMatch(Heading(grid,r,a-1)))) break;
                if(grid.Rows[r].Any(cell=>cell.Key>=a && cell.Key<=z || cell.Key==a-1 && !String.IsNullOrWhiteSpace(cell.Value.Text))) end=r;
            }
            grid.Range=Column(a)+first+":"+Column(z)+end;
        }
    }
}
