using System;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using Microsoft.Win32;

namespace Orbit {
    partial class Island {
        sealed partial class Center {
            static string Reason(Exception error) {
                if(error is AggregateException) error=error.GetBaseException();
                var msg=error is InvalidDataException?error.Message:"";
                if(error is OperationCanceledException) return "Остановлено.";
                if(msg.Length>0 && msg[0]>='А' && msg[0]<='я' || msg.Contains("уже заполнена")) return msg;
                if(error is UnauthorizedAccessException) return "Нет доступа к файлу. Проверь разрешения или выбери другую папку.";
                if(error is IOException && !(error is InvalidDataException)) return "Файл занят или недоступен. Выбери другое имя и повтори.";
                return "Проверь файл. Нужна сохранённая книга .xlsx без пароля и макросов.";
            }
            async Task DoTable(string task,Func<CancellationToken,Task> run) {
                if(sheetTask!=null || gone) return;
                EndReplay();
                var stop=sheetTask=new CancellationTokenSource();
                Status(task,false);SetTableButtons();
                try {await run(stop.Token);}
                catch(Exception e) {
                    if(!gone) {
                        Status(Reason(e),true);
                        if(results!=null) SetNote("Показан прежний расчёт для книги «"+sheetBook.Name+"».");
                    }
                } finally {
                    sheetTask=null;stop.Dispose();
                    if(!gone && bookPage!=null) {SetTableButtons();UpdateTableBar();}
                }
            }
            void PickFile() {
                if(host.checking || sheetTask!=null) return;
                var picker=new OpenFileDialog {Filter="Книги Excel (*.xlsx)|*.xlsx",DefaultExt=".xlsx",Multiselect=false,
                    CheckFileExists=true,Title="Выбери книгу для расчёта"};
                if(picker.ShowDialog(this)==true) LoadTable(picker.FileName,false);
            }
            async void LoadTable(string path,bool running) {
                if(host.checking || sheetTask!=null) return;
                bool lite=host.Lite;
                await DoTable(running?"Ищу открытую книгу Excel…":"Читаю книгу…",async token=>{
                    var pick=running?await ExcelSelection.Read(token):new ExcelSelection{File=path};
                    token.ThrowIfCancellationRequested();
                    WorkbookSource book=null;WorkbookSource.Grid data=null;
                    await Task.Run(delegate {
                        book=WorkbookSource.Open(pick.File,lite);
                        int index=pick.Sheet==null?0:book.Sheets.IndexOf(pick.Sheet);
                        if(index<0) throw new InvalidDataException("Выбери в Excel обычный видимый лист.");
                        data=pick.Sheet==null?book.Initial(token):book.Load(index,token);
                    },token);
                    token.ThrowIfCancellationRequested();
                    if(!gone) LoadedSheet(book,data,pick.Range);
                });
            }
            async void SelectSheet(int index) {
                if(sheetTask!=null || index==sheetData.Index) return;
                if(sheetBook.Demo){ExampleBook(index);return;}
                var book=sheetBook;
                await DoTable("Читаю лист…",async token=>{
                    var data=await Task.Run(()=>book.Load(index,token),token);
                    token.ThrowIfCancellationRequested();
                    if(!gone) ShowSheet(book,data,null);
                });
            }
            internal void SelectReport(SheetBatch group,int index) {
                var previous=group==batch?savedFile:null;
                var report=group.Reports[index];
                ShowSheet(sheetBook,report.Sheet,report.Range);
                batch=group;
                ShowReport(report,false);
                taskHelp.Text="Готово "+group.Cells+" яч. по книге. Для проверки переключай листы сверху.";
                if(group.Skipped.Count>0) SetNote("Пропущено листов   ·   "+group.Skipped.Count+". Подробности в «Обзоре».");
                savedFile=previous;
                SetTableButtons();
            }
            async void ProcessAll() {
                if(sheetTask!=null || sheetBook==null || host.checking) return;
                if(batch!=null) {MessageBox.Show(this,batch.Description,"Результаты по листам");return;}
                var source=sheetBook;
                SheetBatch group=null;
                await DoTable("Распознаю задачи на видимых листах…",async token=>{
                    IProgress<string> progress=new Progress<string>(message=>{
                        if(!gone && sheetTask!=null && sheetTask.Token==token) Status(message,false);
                    });
                    var completed=await Task.Run(()=>SheetBatch.Calculate(source,token,progress.Report),token);
                    token.ThrowIfCancellationRequested();
                    group=completed;
                });
                if(gone || group==null || source!=sheetBook) return;
                SelectReport(group,Math.Max(0,group.Reports.FindIndex(r=>r.Sheet==sheetData || r.Sheet.Index==sheetData.Index)));
                if(host.Motion && IsVisible && active==Section.Tables) PlayReport();
            }
            async void Compute() {
                if(sheetTask!=null){sheetTask.Cancel();return;}
                if(sheetData==null || host.checking) return;
                if(batch!=null) {ShowSheet(sheetBook,sheetData,null);return;}
                var source=sheetBook;
                var grid=sheetData;
                var task=job;
                var chart=plot;
                string area=addressBox.Text,dest=outputBox.Text,literal=fillBox.Text;
                SheetReport report=null;
                await DoTable("Раздаю строки помощникам…",async token=>{
                    IProgress<int> progress=new Progress<int>(p=>{
                        if(!gone && sheetTask!=null && sheetTask.Token==token && !token.IsCancellationRequested)
                            Status("Проверяю строки   ·   "+p+"%",false);
                    });
                    var completed=await Task.Run(()=>SheetTeam.Calculate(source,grid,task,area,dest,literal,chart,token,
                        (n,total)=>progress.Report(n*100/total)),token);
                    token.ThrowIfCancellationRequested();
                    report=completed;
                });
                if(!gone && sheetBook==source && sheetData==grid && report!=null) {
                    ShowReport(report,true);
                    // Only successful explicit calculations count. Never retain a path, range, cell or literal.
                    if(report.Filling || report.Missing==0) host.Learn(Skill.TableCode(task,chart));
                }
            }
            async void SaveBook() {
                if(results==null || sheetTask!=null || host.checking) return;
                EndReplay();
                if(savedFile!=null && File.Exists(savedFile)) {
                    try {
                        var explorer=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe");
                        Process.Start(new ProcessStartInfo(explorer,"/select,\""+savedFile+"\""){UseShellExecute=false});
                    } catch(Exception) {MessageBox.Show(this,savedFile,"Путь к копии");}
                    return;
                }
                if(batch!=null && !Confirm(batch.Description+"\n\nСохранить эти результаты в одной копии?","Обработка книги")) return;
                int missing=batch==null?results.Missing:batch.Problems;
                if(missing>0 && !Confirm("Неполных строк — "+missing+". В них будут формулы с пустым результатом. Общий итог появится после заполнения пропусков. Сохранить копию?","Проверить строки")) return;
                string stem=sheetBook.Demo?(batch==null?SheetTeam.Names[(int)job]:"Все примеры"):Path.GetFileNameWithoutExtension(sheetBook.Name);
                var picker=new SaveFileDialog {Filter="Книга Excel (*.xlsx)|*.xlsx",FileName=stem+" — Orbit.xlsx",DefaultExt=".xlsx",
                    AddExtension=true,OverwritePrompt=false,Title="Сохрани копию под новым именем"};
                if(picker.ShowDialog(this)!=true) return;
                var source=sheetBook;
                var reports=batch==null?new[]{results}:batch.Reports.ToArray();
                string target=picker.FileName;
                await DoTable("Собираю и проверяю копию…",async token=>{
                    await Task.Run(delegate {source.Save(reports,target,token);},token);
                    if(!gone) {
                        savedFile=target;
                        Status("Сохранено   ·   "+Path.GetFileName(target),false);
                        SetNote(target);
                    }
                });
            }
            bool TableKey(Key key) {
                if(active!=Section.Tables || bookPage==null) return false;
                if(key==Key.Escape && sheetTask!=null){sheetTask.Cancel();return true;}
                if(Keyboard.Modifiers==ModifierKeys.Control) {
                    if(key==Key.O) {PickFile();return true;}
                    if(key==Key.S) {SaveBook();return true;}
                }
                if(key==Key.PageDown || key==Key.PageUp) {sheetView.Scroll(key==Key.PageDown?8:-8);return true;}
                return false;
            }
        }
    }
}
