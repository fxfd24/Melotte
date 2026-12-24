using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Text.RegularExpressions;

namespace Orbit {
    // Opt-in shortcut. No Excel activation, editing, macro calls, Save/SaveAs or automatic opening.
    // Only the saved local path, active sheet and selected range are requested through the running object table.
    sealed class ExcelSelection {
        public string File,Sheet,Range;
        public static async Task<ExcelSelection> Read(CancellationToken cancel) {
            var result=new TaskCompletionSource<ExcelSelection>(TaskCreationOptions.RunContinuationsAsynchronously);
            var worker=new Thread(delegate() {
                try {result.TrySetResult(ReadOnApartment());}
                catch(InvalidDataException ex){result.TrySetException(ex);}
                catch(Exception){result.TrySetException(new InvalidDataException("Открой сохранённую книгу в Excel или выбери файл вручную."));}
            }) {IsBackground=true};
            worker.SetApartmentState(ApartmentState.STA);
            worker.Start();
            if(await Task.WhenAny(result.Task,Task.Delay(7000,cancel)).ConfigureAwait(false)!=result.Task) {
                cancel.ThrowIfCancellationRequested();
                throw new InvalidDataException("Excel занят. Заверши редактирование ячейки или выбери .xlsx вручную.");
            }
            return await result.Task.ConfigureAwait(false);
        }
        static void Release(object obj) {if(obj!=null && Marshal.IsComObject(obj)) Marshal.ReleaseComObject(obj);}
        static ExcelSelection ReadOnApartment() {
            object app=Marshal.GetActiveObject("Excel.Application");
            try {return ReadWindow(app);}
            finally {Release(app);}
        }
        internal static ExcelSelection ReadWindow(object app) {
            object book=null,sheet=null,selection=null,current=null,active=null;
            try {
                if(!(bool)((dynamic)app).Visible) throw new InvalidDataException("Сначала открой окно Excel.");
                book=((dynamic)app).ActiveWorkbook;
                if(book==null || !(bool)((dynamic)book).Saved) throw new InvalidDataException("Сохрани изменения в Excel и попробуй снова.");
                string file=((dynamic)book).FullName;
                if(!Regex.IsMatch(file,@"^[A-Za-z]:\\") || !file.EndsWith(".xlsx",StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Сохрани локальную копию в формате .xlsx и выбери её.");
                sheet=((dynamic)book).ActiveSheet;
                string name=((dynamic)sheet).Name;
                string area=null;
                try {
                    selection=((dynamic)app).Selection;
                    string address=((dynamic)selection).Address[false,false,1,false,Type.Missing];
                    if(Regex.IsMatch(address,@"^[A-Z]{1,3}\d{1,7}:[A-Z]{1,3}\d{1,7}$")) area=address;
                    else if(!Regex.IsMatch(address,@"^[A-Z]{1,3}\d{1,7}$"))
                        throw new InvalidDataException("Выдели один прямоугольный диапазон без заголовков.");
                } catch(InvalidDataException) {throw;}
                catch(Exception) {throw new InvalidDataException("Выдели ячейки в Excel или открой книгу вручную.");}
                current=((dynamic)app).ActiveWorkbook;
                if(current==null || !(bool)((dynamic)current).Saved ||
                    !String.Equals(file,(string)((dynamic)current).FullName,StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Активная книга изменилась. Выбери диапазон ещё раз.");
                active=((dynamic)current).ActiveSheet;
                if(active==null || (string)((dynamic)active).Name!=name)
                    throw new InvalidDataException("Лист изменился. Выбери диапазон ещё раз.");
                return new ExcelSelection {File=file,Sheet=name,Range=area};
            } finally {Release(active);Release(current);Release(selection);Release(sheet);Release(book);}
        }
    }
}
