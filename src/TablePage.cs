using System;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Orbit {
    partial class Island {
        void OpenTables(SheetJob? job,Plot? graph=null) {
            OpenCenter(Section.Tables);
            if(center!=null && job.HasValue) center.SelectTemplate(job.Value,graph);
        }
        sealed partial class Center {
            WorkbookSource sheetBook;
            WorkbookSource.Grid sheetData;
            SheetReport results;
            SheetBatch batch;
            string nextTableTemplate;
            SheetView sheetView;
            CancellationTokenSource sheetTask;
            SheetJob job;
            Plot plot;
            int missingIndex;
            string savedFile;
            bool setting;
            Canvas bookPage,fields;
            TextBlock fileTitle,taskHelp,pageRange,tableStatus,notice,rowTitle,destinationTitle,chartTitle,hintOutput;
            Button sheetPicker,jobPicker,plotPicker,compute,export,playback,tableTab,graphTab,bookOpen,liveOpen,demo,prevRows,nextRows,issue,allSheets;
            Border fillBack,outputBack;
            TextBox addressBox,outputBox,fillBox;
            Popup tablePopup;
            readonly DispatcherTimer replay=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(42)};
            double replayStart;
            bool replayGraph;
            void ResetTables() {
                PauseTables();
                replay.Tick-=ReplayTick;
                sheetBook=null;sheetData=null;results=null;batch=null;savedFile=null;bookPage=null;
            }
            void CloseTables() {
                if(sheetTask!=null) sheetTask.Cancel();
                ResetTables();
            }
            void PauseTables() {
                if(tablePopup!=null) tablePopup.IsOpen=false;
                if(replay.IsEnabled) EndReplay();
            }
            Button PickerButton(Canvas parent,int x,int w,string caption,Action open) {
                var b=UI.Button(parent,x,20,w,35,"",caption,open,card,11);
                return b;
            }
            void OptionsText(Button button,string title) {
                var label=UI.Box(null,0,0,button.Width,35);
                label.IsHitTestVisible=false;
                UI.Text(label,title,10,7,button.Width-34,13.6,UI.White,true);
                UI.Put(label,UI.Icon("down",15,UI.Grey),button.Width-23,10);
                button.Content=label;
                UI.Name(button,title+"   ·   Выбрать");
            }
            void Choose(Button button,string[] items,int selected,Action<int> choose) {
                if(host.checking || items.Length==0 || sheetTask!=null) return;
                if(tablePopup!=null) tablePopup.IsOpen=false;
                double width=Math.Max(180,button.Width);
                var list=new StackPanel();
                var scroll=new ScrollViewer {Width=width+12,MaxHeight=298,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
                    HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Content=list};
                var popup=tablePopup=new Popup {PlacementTarget=button,Placement=PlacementMode.Bottom,VerticalOffset=5,
                    StaysOpen=false,AllowsTransparency=true,Child=new Border{Child=scroll,Padding=new Thickness(5),
                    Background=card,CornerRadius=new CornerRadius(14),BorderThickness=new Thickness(1),BorderBrush=Artwork.Ink("#404C5C")}};
                for(int i=0;i<items.Length;i++) {
                    int n=i;
                    var row=UI.Box(null,0,0,width-6,36);
                    var label=UI.Box(null,0,0,width-8,34);label.IsHitTestVisible=false;
                    UI.Text(label,items[i],10,7,width-44,13.5,selected==i?cyan:UI.White,true);
                    if(selected==i) UI.Put(label,UI.Icon("check",16,cyan),width-37,9);
                    var choice=UI.Button(row,0,0,width-8,34,label,items[i],delegate{
                        popup.IsOpen=false;choose(n);
                    },selected==i?line:UI.Clear,9);
                    choice.PreviewKeyDown+=delegate(object sender,KeyEventArgs e) {
                        if(e.Key==Key.Escape) {popup.IsOpen=false;button.Focus();e.Handled=true;}
                        if(e.Key==Key.Up || e.Key==Key.Down) {
                            int index=(n+items.Length+(e.Key==Key.Down?1:-1))%items.Length;
                            ((Canvas)list.Children[index]).Children[0].Focus();e.Handled=true;
                        }
                    };
                    list.Children.Add(row);
                }
                popup.Opened+=delegate {
                    if(selected>=0 && selected<items.Length) ((Canvas)list.Children[selected]).Children[0].Focus();
                };
                popup.IsOpen=true;
            }
            TextBox TableField(Canvas parent,int x,int width,int max,string description,out Border back) {
                var outline=back=UI.Panel(parent,x,20,width,35,10,card);
                outline.BorderThickness=new Thickness(1);outline.BorderBrush=line;
                var field=new TextBox {Background=UI.Clear,Foreground=UI.White,CaretBrush=cyan,FontSize=14,
                    BorderThickness=new Thickness(0),Padding=new Thickness(7,0,5,0),VerticalContentAlignment=VerticalAlignment.Center,MaxLength=max};
                field.GotKeyboardFocus+=delegate{outline.BorderBrush=cyan;};
                field.LostKeyboardFocus+=delegate{outline.BorderBrush=line;};
                field.PreviewKeyDown+=delegate(object sender,KeyEventArgs e){if(e.Key==Key.Return) {e.Handled=true;Compute();}};
                field.TextChanged+=delegate{if(!setting) InvalidateSheet();};
                UI.Name(field,description);
                outline.Child=field;
                return field;
            }
            void TablePage() {
                if(bookPage!=null) {body.Children.Add(bookPage);return;}
                bookPage=UI.Box(body,0,0,644,567);
                UI.Text(bookPage,"Таблицы",3,-40,400,25,UI.White,true);
                allSheets=Btn(bookPage,380,-42,184,"Обработать книгу",ProcessAll,false,green,35);
                UI.Name(allSheets,"Распознать ведомости, счета и замеры на всех видимых листах");
                UI.Text(bookPage,"Работаю с копией .xlsx на этом компьютере. Можешь перетащить файл сюда.",4,3,640,14,UI.Grey);
                var strip=UI.Box(bookPage,0,33,640,48);
                UI.Panel(strip,0,0,640,48,13,Artwork.Ink("#151D27"));
                UI.Put(strip,UI.Icon("grid",21,green),13,13);
                fileTitle=UI.Text(strip,"",45,13,225,14,UI.White,true);
                fileTitle.IsHitTestVisible=true;
                bookOpen=Btn(strip,271,6,129,"Открыть файл",PickFile,false,cyan);
                liveOpen=Btn(strip,406,6,118,"Из Excel",delegate{LoadTable(null,true);});
                UI.Name(liveOpen,"Прочитать сохранённый файл и выделенный диапазон из открытой книги Excel");
                demo=Btn(strip,530,6,103,"Пример",delegate{ExampleBook(job<=SheetJob.Readings?(int)job:0);},false,UI.Grey);
                fields=UI.Box(bookPage,0,90,640,56);
                UI.Text(fields,"Лист",3,-1,125,12,UI.Grey,true);
                UI.Text(fields,"Задача",146,-1,135,12,UI.Grey,true);
                UI.Text(fields,"Данные",292,-1,100,12,UI.Grey,true);
                destinationTitle=UI.Text(fields,"Результат",412,-1,160,12,UI.Grey,true);
                chartTitle=UI.Text(fields,"График",520,-1,112,12,UI.Grey,true);
                sheetPicker=PickerButton(fields,0,136,"Лист",delegate{
                    if(batch!=null) {
                        Choose(sheetPicker,batch.Reports.Select(r=>r.Sheet.Name).ToArray(),batch.Reports.IndexOf(results),i=>SelectReport(batch,i));
                    } else Choose(sheetPicker,sheetBook.Sheets.ToArray(),sheetData.Index,SelectSheet);
                });
                jobPicker=PickerButton(fields,143,139,"Задача",delegate{Choose(jobPicker,SheetTeam.Names,(int)job,n=>SelectJob((SheetJob)n));});
                Border addressBack;
                addressBox=TableField(fields,289,113,24,"Диапазон без заголовков, например B2:D13",out addressBack);
                outputBox=TableField(fields,409,101,3,"Первый столбец для результата. Пустое поле означает автоматический выбор.",out outputBack);
                hintOutput=UI.Text(fields,"Авто",418,28,83,13,UI.Dim);
                fillBox=TableField(fields,409,231,120,"Число или текст для заполнения",out fillBack);
                plotPicker=PickerButton(fields,517,123,"График",delegate{Choose(plotPicker,SheetTeam.ChartNames,(int)plot,n=>{
                    nextTableTemplate=null;plot=(Plot)n;InvalidateSheet();
                });});
                taskHelp=UI.Text(bookPage,"",4,153,636,13,UI.Grey);
                var frame=UI.Panel(bookPage,0,180,640,285,15,card);
                frame.BorderThickness=new Thickness(1);frame.BorderBrush=line;
                rowTitle=UI.Text(bookPage,"",15,191,326,13,UI.White,true);
                rowTitle.IsHitTestVisible=true;
                playback=Btn(bookPage,307,185,120,"Повторить",delegate{if(replay.IsEnabled) EndReplay();else PlayReport();},false,violet,30);
                playback.FontSize=12.5;
                tableTab=Btn(bookPage,434,185,95,"Таблица",delegate{ShowTable(false);},false,UI.White,30);
                graphTab=Btn(bookPage,536,185,94,"График",delegate{ShowTable(true);},false,UI.White,30);
                sheetView=UI.Put(bookPage,new SheetView(),1,220);
                sheetView.Scrolled=delegate {if(replay.IsEnabled) EndReplay();UpdateTableBar();};
                pageRange=UI.Text(bookPage,"",13,444,480,12,UI.Grey);
                prevRows=UI.Symbol(bookPage,568,441,24,"up","Предыдущие строки",delegate{sheetView.Scroll(-8);},UI.Grey,null,15);
                nextRows=UI.Symbol(bookPage,603,441,24,"down","Следующие строки",delegate{sheetView.Scroll(8);},UI.Grey,null,15);
                tableStatus=UI.Text(bookPage,"",3,475,500,14,UI.White,true);
                tableStatus.IsHitTestVisible=true;
                issue=Btn(bookPage,511,468,129,"Проверить",ViewIssues,false,amber,31);
                issue.FontSize=12.4;
                notice=UI.Text(bookPage,"",3,498,636,12.5,UI.Grey);
                notice.IsHitTestVisible=true;
                compute=Btn(bookPage,0,524,271,"Заполнить",Compute,true,null,42);
                export=Btn(bookPage,280,524,360,"Сохранить копию .xlsx",SaveBook,false,green,42);
                bookPage.AllowDrop=true;
                bookPage.DragOver+=delegate(object sender,DragEventArgs e) {
                    e.Effects=sheetTask==null && e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;
                };
                bookPage.Drop+=delegate(object sender,DragEventArgs e) {
                    e.Handled=true;
                    if(sheetTask!=null || !e.Data.GetDataPresent(DataFormats.FileDrop)) return;
                    string[] paths=e.Data.GetData(DataFormats.FileDrop) as string[];
                    if(paths==null || paths.Length!=1) {Status("Перетащи одну книгу .xlsx.",true);return;}
                    LoadTable(paths[0],false);
                };
                replay.Tick+=ReplayTick;
                ExampleBook(0);
            }
            internal void SelectTemplate(SheetJob task,Plot? graph=null) {
                if(bookPage==null) return;
                if(sheetTask!=null) {SetNote("Дождись завершения расчёта и повтори просьбу.");return;}
                if(sheetBook!=null && !sheetBook.Demo && results!=null && savedFile==null &&
                    !Confirm("Заменить текущий предпросмотр? Расчёт ещё не сохранён в копию.","Выбор задачи")) return;
                if(batch!=null) ShowSheet(sheetBook,sheetData,null);
                if(sheetBook==null || sheetBook.Demo) ExampleBook(task<=SheetJob.Readings?(int)task:0);
                if(sheetBook==null) return;
                if(graph.HasValue) plot=graph.Value;
                if(graph.HasValue || job!=task) {
                    if(sheetBook.Demo) {
                        if(task==SheetJob.Percent || task==SheetJob.Difference) addressBox.Text="B2:C13";
                        if(task==SheetJob.Fill || task==SheetJob.Number) addressBox.Text="E2:E13";
                    }
                    SelectJob(task);
                }
                if(sheetBook.Demo) {
                    nextTableTemplate=Skill.TableCode(task,graph??Plot.Auto);
                    SetNote("Открой свою книгу, чтобы применить эту задачу. Проверь лист и диапазон.");
                }
            }
            void LoadedSheet(WorkbookSource book,WorkbookSource.Grid data,string area) {
                string pending=nextTableTemplate;
                ShowSheet(book,data,area);
                SheetJob preset;Plot chart;
                if(Skill.TableStep(pending,out preset,out chart)) {
                    plot=chart;SelectJob(preset);
                    SetNote("Задача Орби выбрана. Проверь лист, диапазон и вид графика.");
                }
            }
            void SelectJob(SheetJob task) {
                nextTableTemplate=null;
                job=task;
                setting=true;
                fillBox.Text=task==SheetJob.Number?"1":"";
                setting=false;
                InvalidateSheet();
            }
            void ExampleBook(int index) {
                if(sheetTask!=null) return;
                try {
                    var book=WorkbookSource.Open(null,host.Lite);
                    var data=book.Load(index,CancellationToken.None);
                    ShowSheet(book,data,null);
                    var report=SheetTeam.Calculate(book,data,job,data.Range,"","",Plot.Auto,CancellationToken.None);
                    ShowReport(report,false);
                } catch(Exception ex){Status(Reason(ex),true);}
            }
            void ShowSheet(WorkbookSource book,WorkbookSource.Grid data,string area) {
                nextTableTemplate=null;
                batch=null;
                sheetBook=book;sheetData=data;job=SheetTeam.Guess(data);plot=Plot.Auto;
                setting=true;addressBox.Text=area??data.Range;outputBox.Text="";fillBox.Text=job==SheetJob.Number?"1":"";setting=false;
                fileTitle.Text=book.Name;
                fileTitle.ToolTip=book.SourcePath??"Учебная книга с вымышленными данными";
                OptionsText(sheetPicker,data.Name);
                InvalidateSheet();
            }
            void InvalidateSheet() {
                if(sheetData==null || setting) return;
                replay.Stop();results=null;savedFile=null;
                bool fill=job==SheetJob.Fill || job==SheetJob.Number;
                UI.Show(outputBack,!fill);UI.Show(fillBack,fill);UI.Show(hintOutput,!fill && outputBox.Text.Length==0);
                UI.Show(chartTitle,!fill);UI.Show(plotPicker,!fill);
                destinationTitle.Text=job==SheetJob.Number?"Первое число":fill?"Заполнить значением":"Результат";
                OptionsText(jobPicker,SheetTeam.Names[(int)job]);
                OptionsText(plotPicker,plot==Plot.None?"Нет":SheetTeam.ChartNames[(int)plot]);
                taskHelp.Text=SheetTeam.Explanations[(int)job];
                if(!fill && plot==Plot.Surface) taskHelp.Text="3D по исходным числам. Выбери 2–32 столбца и 2–250 строк без пропусков.";
                sheetView.Set(sheetData,null,addressBox.Text);
                Status("Проверь выделенный диапазон и выбери «Заполнить».",false);
                SetNote("Укажи диапазон без заголовка. Занятые ячейки останутся как есть.");
                SetTableButtons();UpdateTableBar();
            }
            void SetNote(string text) {notice.Text=text;notice.ToolTip=text;}
            void Status(string text,bool error) {
                tableStatus.Text=text;tableStatus.Foreground=error?amber:UI.White;tableStatus.ToolTip=text;
            }
            void SetTableButtons() {
                bool waiting=sheetTask!=null,ready=results!=null;
                fields.IsEnabled=!waiting;bookOpen.IsEnabled=demo.IsEnabled=liveOpen.IsEnabled=!waiting;
                allSheets.IsEnabled=!waiting && sheetBook!=null;
                allSheets.Content=batch==null?"Обработать книгу":"Обзор   ·   "+batch.Reports.Count+" из "+sheetBook.Sheets.Count;
                jobPicker.IsEnabled=addressBox.IsEnabled=outputBox.IsEnabled=fillBox.IsEnabled=plotPicker.IsEnabled=batch==null;
                compute.IsEnabled=waiting || sheetData!=null;
                compute.Content=waiting?"Остановить":batch!=null?"Вернуться к одному листу":ready?"Пересчитать":"Заполнить";
                compute.Background=ready||waiting?line:cyan;compute.Foreground=waiting?amber:ready?UI.White:UI.Dark;
                export.Content=savedFile!=null?"Показать копию в папке":batch==null?"Сохранить копию .xlsx":"Сохранить всю книгу .xlsx";
                export.Background=ready?cyan:line;export.Foreground=ready?UI.Dark:UI.Grey;
                export.IsEnabled=ready && !waiting;
                UI.Name(export,export.Content.ToString());UI.Name(compute,compute.Content.ToString());
                UI.Show(issue,ready && results.Notice.Length!=0);
                issue.Content=ready && results.Missing>0?"Проверить · "+results.Missing:"Подробнее";
                playback.IsEnabled=ready && !waiting;
            }
            void ShowReport(SheetReport report,bool animate) {
                results=report;savedFile=null;missingIndex=0;
                sheetView.Set(sheetData,results,results.Range);
                var total=report.Summary.Count>1 && report.Missing==0?"    ·    "+report.Summary[0].Text+"  "+report.Total:"";
                Status(report.CellCount.ToString("N0",SheetTeam.Ru)+" яч.    ·    "+report.Target+total,report.Missing>0);
                SetNote(report.Notice.Length>0?report.Notice:report.Filling?"Заполняются только пропуски. Исходная книга останется без изменений.":
                    "В копии будут формулы"+(report.Chart==Plot.None?"":" и редактируемый график")+". Исходный файл не изменится.");
                SetTableButtons();UpdateTableBar();
                if(animate && host.Motion && IsVisible && active==Section.Tables && !host.checking) PlayReport();
            }
            void ShowTable(bool chart) {
                replay.Stop();
                sheetView.Frame(chart);UpdateTableBar();
            }
            void UpdateTableBar() {
                bool graph=sheetView.Plotting,playing=replay.IsEnabled;
                bool chart=results!=null && results.Chart!=Plot.None;
                rowTitle.Text=results==null?"Предпросмотр":playing?"Повтор работы   ·   "+results.Lanes+" из "+results.Lanes:
                    "Рой   ·   "+results.Lanes+" "+(results.Lanes==1?"помощник":"помощника")+"    /    "+results.Workers+" "+(results.Workers==1?"поток":"потока");
                rowTitle.ToolTip="Помощники делят строки и проверяют результаты локально. Цвет показывает, кто обработал строку. Анимация повторяет расчёт.";
                playback.Content=playing?"К результату":"Повторить";
                UI.Name(playback,playing?"Пропустить анимацию":"Показать повтор работы помощников");
                UI.Show(playback,results!=null && SystemParameters.ClientAreaAnimation && host.prefs.Animate);
                graphTab.IsEnabled=chart;
                tableTab.Background=graph?UI.Clear:line;tableTab.Foreground=graph?UI.Grey:cyan;
                graphTab.Background=graph?line:UI.Clear;graphTab.Foreground=graph?cyan:UI.Grey;
                prevRows.IsEnabled=!graph && sheetView.Back;nextRows.IsEnabled=!graph && sheetView.More;
                UI.Show(prevRows,!graph);UI.Show(nextRows,!graph);
                if(graph && results.Chart==Plot.Surface) pageRange.Text="3D по исходным данным   ·   "+results.Range+(results.Count>64?"   ·   Показана выборка":"   ·   Наведи на узел сетки");
                else if(graph) pageRange.Text=results.Count>(results.Chart==Plot.Lines?235:65)?"Предпросмотр по выборке. В Excel попадёт весь диапазон.":"Диаграмма по результатам   ·   "+results.Target;
                else pageRange.Text="Строки "+sheetView.First+"–"+sheetView.End+"   ·   "+(sheetBook.Demo?"Учебные данные":"Наведи курсор на ячейку для подробностей");
            }
            void PlayReport() {
                if(results==null || sheetTask!=null || host.checking || !host.prefs.Animate || !SystemParameters.ClientAreaAnimation) return;
                replay.Stop();sheetView.Frame(false);sheetView.Go(results.Top);
                replayGraph=false;replayStart=Now;sheetView.Frame(false,0);
                replay.Interval=TimeSpan.FromMilliseconds(host.Lite?92:42);
                replay.Start();UpdateTableBar();
            }
            void ReplayTick(object sender,EventArgs e) {
                if(gone || active!=Section.Tables || !IsVisible || WindowState==WindowState.Minimized || results==null) {EndReplay();return;}
                double t=Now-replayStart;
                bool draw=t>3.9 && results.Chart!=Plot.None;
                if(t>5.3 || t>3.9 && !draw) {EndReplay();return;}
                sheetView.Frame(draw,draw?(t-3.9)/1.28:t/3.6);
                if(replayGraph!=draw){replayGraph=draw;UpdateTableBar();}
            }
            void EndReplay() {
                replay.Stop();
                if(sheetView!=null && results!=null) {sheetView.Frame(sheetView.Plotting);UpdateTableBar();}
            }
            void ViewIssues() {
                if(results==null || sheetTask!=null) return;
                if(results.Missing==0) {MessageBox.Show(this,results.Notice,"Таблицы");return;}
                ShowTable(false);
                for(int i=0;i<results.Count;i++) {
                    int row=(missingIndex+i)%results.Count;
                    if(results.Problems[row]==null) continue;
                    missingIndex=(row+1)%results.Count;
                    sheetView.Go(results.Top+row);
                    SetNote(results.Problems[row]+" Для следующей строки снова нажми «Проверить».");
                    return;
                }
            }
        }
    }
}
