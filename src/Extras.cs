using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Controls;
using System.Diagnostics;
using Forms=System.Windows.Forms;

namespace Orbit {
    partial class Island {
        Button noticeSwitch;
        TextBlock hint;
        void MakeOptions() {
            options.Children.Clear();
            UI.Panel(options,0,0,360,92,16,UI.Well);
            UI.Panel(options,0,102,360,92,16,UI.Well);
            UI.Panel(options,0,204,360,92,16,UI.Well);
            ToggleRow(0,"Открывать при наведении",prefs.Hover,delegate{prefs.Hover=!prefs.Hover;},
                "Открывать при наведении мыши");
            ToggleRow(46,"Анимации",!Lite && prefs.Animate,delegate{if(Lite) OpenCenter(Section.Performance);else {prefs.Animate=!prefs.Animate;RefreshFaces();}},
                Lite?"В Lite анимации отключены. Выбрать режим":"Учитываются эффекты Windows");
            ToggleRow(102,"Изменение громкости",prefs.ShowVolume,delegate{prefs.ShowVolume=!prefs.ShowVolume;},"Показывать изменение громкости");
            ToggleRow(148,"Название нового трека",prefs.ShowTrack,delegate{prefs.ShowTrack=!prefs.ShowTrack;},"Показывать смену трека");
            UI.Text(options,"Автозапуск",13,217,140,15,UI.White,true);
            UI.Button(options,166,209,182,35,"При запуске  ›","Настроить автозапуск и приветствие",delegate {OpenCenter(Section.Startup);},UI.Soft);
            ToggleRow(250,"Скрывать в играх",prefs.FullScreen,delegate{prefs.FullScreen=!prefs.FullScreen;},
                "Скрывать в полноэкранных играх и видео");
            UI.Panel(options,0,306,360,95,16,UI.Well);
            UI.Text(options,"Уведомления Windows",13,320,182,14,UI.White);
            noticeSwitch=UI.Button(options,195,313,153,35,notices.Status,"Включить или отключить доступ к новым уведомлениям",delegate{
                if (notices.Enabled) notices.Disable();
                else notices.Enable(true);
            },UI.Soft);
            UpdateNoticeSwitch();
            var privacy=UI.Button(options,6,354,348,38,prefs.Private?"Текст сообщений скрыт":"Показывать текст сообщений",
                "Изменить видимость содержимого уведомлений",delegate {
                    prefs.Private=!prefs.Private;ClearNotice();Save();MakeOptions();
                });
            privacy.Foreground=UI.Grey;
            hint=UI.Text(options,hotKey?"Ctrl + Alt + O    ·    Открыть Атлейру":"Сочетание Ctrl + Alt + O занято",6,423,348,13,UI.Grey,false,TextAlignment.Center);
            UI.Button(options,0,466,360,42,"Выйти из Атлейры","Завершить Атлейру",Close,UI.Soft,15);
        }
        void ToggleRow(double y,string label,bool active,Action toggle,string tip) {
            var c=UI.Box(null,0,0,360,46);
            c.IsHitTestVisible=false;
            UI.Text(c,label,14,12,282,15,UI.White);
            UI.Panel(c,305,12,40,22,11,active?Accent:Artwork.Ink("#404654"));
            UI.Panel(c,active?326:308,15,16,16,8,active?UI.Dark:UI.White);
            var b=UI.Button(options,0,y,360,46,c,tip,delegate{toggle();Save();MakeOptions();},null,14);
            UI.Name(b,tip+" · "+(active?"Вкл":"Выкл"));
        }
        void UpdateNoticeSwitch() {
            noticeSwitch.Content=notices.Status;
            noticeSwitch.Foreground=notices.Enabled?Accent:UI.White;
        }
        void Rebuild() {
            Save();
            FinishGesture(false);Place();
            MakeContent();
            Retarget();
            RefreshClock();
        }
        bool Save() {
            if(checking) return true;
            if(prefs.ReadFailed) return false;
            if(prefs.Save()) return true;
            Balloon("Настройки","Не удалось записать настройки в LocalAppData.");
            return false;
        }

        readonly Shelf shelf=new Shelf();
        bool draggingOut,dragOpened;
        void RefreshFiles() {
            filePage.Children.Clear();
            if (shelf.Items.Count==0) {
                var drop=UI.Panel(filePage,0,0,360,172,18,UI.Well);
                drop.BorderBrush=UI.Soft;drop.BorderThickness=new Thickness(1);
                UI.Put(filePage,UI.Icon("drop",33,Accent),164,19);
                UI.Text(filePage,"Перетащи файлы на островок",0,61,360,17,UI.White,true,TextAlignment.Center);
                UI.Text(filePage,"Потом перетащи их отсюда в чат или папку.",0,91,360,13,UI.Grey,false,TextAlignment.Center);
                UI.Button(filePage,19,119,158,36,"Выбрать файлы","Добавить на полку",ChooseFiles,UI.Soft);
                UI.Button(filePage,184,119,157,36,"Телефон","Связать с телефоном",delegate{OpenCenter(Section.Phone);},UI.Soft).Foreground=Accent;
                return;
            }
            UI.Text(filePage,"На полке  ·  "+shelf.Items.Count+" / 30",5,6,173,15,UI.White,true);
            UI.Symbol(filePage,174,0,32,"device","Связать с телефоном",delegate {OpenCenter(Section.Phone);},Accent,UI.Soft);
            UI.Button(filePage,212,1,105,31,"Очистить","Убрать все с полки, сохранив оригиналы",delegate{
                shelf.Items.Clear();RefreshFiles();
            },UI.Well);
            UI.Symbol(filePage,326,0,32,"plus","Добавить файлы",ChooseFiles,UI.Dark,Accent);
            var list=new StackPanel();
            var scroll=new ScrollViewer {Width=360,Height=130,Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden,
                HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,CanContentScroll=false,Background=UI.Clear};
            UI.Put(filePage,scroll,0,42);
            scroll.PreviewMouseWheel+=delegate(object sender,MouseWheelEventArgs e) {
                scroll.ScrollToVerticalOffset(scroll.VerticalOffset-Math.Sign(e.Delta)*45); e.Handled=true;
            };
            foreach(string path in shelf.Items) {
                string file=path;
                var row=UI.Box(null,0,0,360,45);list.Children.Add(row);
                UI.Panel(row,0,0,360,41,12,UI.Well);
                UI.Put(row,UI.Icon("file",19,Accent),10,11);
                UI.Text(row,Path.GetFileName(file.TrimEnd('\\')),40,10,271,14,UI.White);
                var drag=UI.Button(row,0,0,318,41,null,"Перетащить в другое окно или показать в папке\n"+file,
                    delegate {Reveal(file);},null,12);
                drag.Cursor=Cursors.SizeAll;
                Point origin=new Point();
                drag.PreviewMouseLeftButtonDown+=delegate(object s,MouseButtonEventArgs e) {origin=e.GetPosition(drag);};
                drag.PreviewMouseMove+=delegate(object s,MouseEventArgs e) {
                    if (e.LeftButton!=MouseButtonState.Pressed || !drag.IsMouseCaptured || draggingOut ||
                        (e.GetPosition(drag)-origin).Length<7) return;
                    drag.ReleaseMouseCapture();
                    draggingOut=true;
                    try {
                        var data=new DataObject(DataFormats.FileDrop,new string[]{file});
                        DragDrop.DoDragDrop(drag,data,DragDropEffects.Copy);
                    } catch (Exception) {Balloon("Файлы","Не удалось передать файл.");}
                    finally {draggingOut=false;}
                };
                UI.Symbol(row,321,4,33,"close","Убрать с полки",delegate{shelf.Items.Remove(file);RefreshFiles();},UI.Grey);
            }
        }
        void ChooseFiles() {
            dialog=true;
            try {
                var picker=new Microsoft.Win32.OpenFileDialog {Multiselect=true,Title="Добавить на полку Atleyra"};
                if (picker.ShowDialog(this)==true) AddFiles(picker.FileNames);
            } finally {dialog=false;}
        }
        void Reveal(string path) {
            if (!File.Exists(path) && !Directory.Exists(path)) {Balloon("Файл не найден","Возможно, файл перемещён или удалён.");return;}
            try {
                Process.Start(new ProcessStartInfo("explorer.exe","/select,\""+path+"\""){UseShellExecute=false});
            } catch (Exception) {Balloon("Файлы","Не удалось открыть папку.");}
        }
        void AddFiles(string[] paths) {
            int n=shelf.Add(paths);
            if (n<paths.Length && shelf.Items.Count==30) Balloon("Полка заполнена","На полке помещается до 30 файлов.");
            RefreshFiles();OpenPanel(Page.Files);
        }
        void FileDrag(object sender,DragEventArgs e) {
            bool accept=!draggingOut && e.Data.GetDataPresent(DataFormats.FileDrop) && (e.AllowedEffects&DragDropEffects.Copy)!=0;
            e.Effects=accept?DragDropEffects.Copy:DragDropEffects.None;
            e.Handled=true;
            if (accept && !expanded) {OpenPanel(Page.Files);dragOpened=true;}
            if (accept && dragOpened) leaveDeadline=0;
        }
        void FileDrop(object sender,DragEventArgs e) {
            FileDrag(sender,e);
            if (e.Effects==DragDropEffects.None) return;
            var files=e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files!=null) AddFiles(files);
        }
    }
}
