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
            UI.Symbol(options,0,0,32,"back","Назад",delegate{OpenAssistant(false);});
            UI.Text(options,"Настройки",40,1,135,20,UI.White,true);
            UI.Button(options,150,1,67,30,Lite?"Lite":"Режим","Режим работы",delegate{OpenCenter(Section.Performance);},UI.Soft).Foreground=Lite?Accent:UI.Grey;
            for (int i=0;i<4;i++) {
                int index=i;
                UI.Button(options,226+i*35,1,29,29,i==prefs.Accent?UI.Icon("check",16,UI.Dark):null,
                    new[]{"Бирюза","Сирень","Мята","Персик"}[i],delegate{prefs.Accent=index;Rebuild();},UI.Colors[i]);
            }
            UI.Panel(options,0,43,360,87,16,UI.Well);
            UI.Text(options,"Масштаб",13,55,96,14,UI.White);
            for (int i=0;i<3;i++) {
                int index=i;
                string scale=new[]{"85%","100%","115%"}[i];
                var b=UI.Button(options,136+i*70,50,68,31,scale,"Масштаб "+scale,delegate{
                    prefs.Scale=index;Rebuild();
                },prefs.Scale==i?UI.Soft:UI.Clear);
                b.Foreground=prefs.Scale==i?Accent:UI.Grey;
            }
            UI.Text(options,"Положение",13,96,105,14,UI.White);
            dockButton=UI.Button(options,126,91,107,30,DockLabel,prefs.Floating?"Вернуть островок к верхнему краю":"Сменить край экрана",delegate {
                DockAt(prefs.Anchor,prefs.Floating?false:!prefs.Bottom);Rebuild();
            },UI.Soft);
            screenButton=UI.Button(options,238,91,110,30,"Экран "+(prefs.Monitor+1),"Следующий экран и центровка",delegate{
                prefs.Monitor=(prefs.Monitor+1)%Forms.Screen.AllScreens.Length;DockAt(.5,prefs.Bottom);Rebuild();
            },UI.Soft);
            ToggleRow(137,"При наведении",prefs.Hover,delegate{prefs.Hover=!prefs.Hover;},
                "Открывать при наведении мыши");
            ToggleRow(137,"Анимации",!Lite && prefs.Animate,delegate{if(Lite) OpenCenter(Section.Performance);else {prefs.Animate=!prefs.Animate;RefreshFaces();}},
                Lite?"В Lite анимации отключены. Выбрать режим":"Учитываются эффекты Windows",true);
            ToggleRow(178,"Громкость",prefs.ShowVolume,delegate{prefs.ShowVolume=!prefs.ShowVolume;},"Показывать изменение громкости");
            ToggleRow(178,"Новый трек",prefs.ShowTrack,delegate{prefs.ShowTrack=!prefs.ShowTrack;},"Показывать смену трека",true);
            ToggleRow(219,"Автозапуск",autoStart,delegate {
                if (Preferences.SetAutoStart(!autoStart)) autoStart=!autoStart;
                else Balloon("Автозапуск","Windows не разрешила изменить автозапуск.");
            },"Запускать при входе в Windows");
            ToggleRow(219,"Скрыть в игре",prefs.FullScreen,delegate{prefs.FullScreen=!prefs.FullScreen;},
                "Скрывать в полноэкранных играх и видео",true);
            UI.Panel(options,0,267,360,84,16,UI.Well);
            UI.Text(options,"Уведомления Windows",13,279,182,14,UI.White);
            noticeSwitch=UI.Button(options,195,274,153,31,notices.Status,"Включить или отключить доступ к новым уведомлениям",delegate{
                if (notices.Enabled) notices.Disable();
                else notices.Enable(true);
            },UI.Soft);
            UpdateNoticeSwitch();
            var privacy=UI.Button(options,6,309,348,34,prefs.Private?"Текст сообщений скрыт":"Показывать текст сообщений",
                "Изменить видимость содержимого уведомлений",delegate {
                    prefs.Private=!prefs.Private;ClearNotice();Save();MakeOptions();
                });
            privacy.Foreground=UI.Grey;
            hint=UI.Text(options,hotKey?"Ctrl + Alt + O    ·    Открыть Atleyra":"Atleyra   ·   Ctrl + Alt + O занято",6,401,334,13,UI.Grey);
            UI.Button(options,0,360,90,34,"Вид","Внешний вид и погода",delegate{OpenCenter(Section.Appearance);},UI.Soft).Foreground=Accent;
            UI.Button(options,96,360,83,34,"Модели","Модели и навыки",delegate{OpenCenter(Section.Models);},UI.Well);
            UI.Button(options,185,360,104,34,"Обновления","Проверить обновления",delegate{OpenCenter(Section.Updates);},UI.Well);
            UI.Button(options,295,360,65,34,"Выйти","Завершить Atleyra",Close,UI.Soft);
        }
        void ToggleRow(double y,string label,bool active,Action toggle,string tip,bool right=false) {
            var c=UI.Box(null,0,0,170,36);
            c.IsHitTestVisible=false;
            UI.Text(c,label,6,8,121,13,UI.White);
            UI.Panel(c,130,8,35,20,10,active?Accent:UI.Soft);
            UI.Panel(c,active?147:133,11,14,14,7,active?UI.Dark:UI.White);
            var b=UI.Button(options,right?183:0,y,177,38,c,tip,delegate{toggle();Save();MakeOptions();},null,12);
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
        void Save() {
            if (!checking && !prefs.Save()) Balloon("Настройки","Не удалось записать настройки в LocalAppData.");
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
                UI.Button(filePage,95,119,170,36,"Выбрать файлы","Добавить на полку",ChooseFiles,UI.Soft);
                return;
            }
            UI.Text(filePage,"На полке  ·  "+shelf.Items.Count+" / 30",5,6,173,15,UI.White,true);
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
