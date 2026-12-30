using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Orbit {
    partial class Island {
        sealed partial class Center {
            // Common single-column controls. Keep visible titles and keyboard
            // names in sync, including the current choice.
            void Entry(int y,string icon,string name,string hint,Action open,Brush tint=null,int height=64) {
                var cell=UI.Box(null,0,0,358,height);
                cell.IsHitTestVisible=false;
                double mid=height/2.0;
                UI.Panel(cell,12,mid-18,36,36,13,UI.Tone("#252E40","#CBDDF4"));
                UI.Put(cell,UI.Icon(icon,20,tint??cyan),20,mid-10);
                UI.Text(cell,name,60,mid-22,255,15.5,UI.White,true);
                UI.Text(cell,hint,60,mid+1,261,13.2,UI.Grey);
                var arrow=UI.Put(cell,UI.Icon("down",16,UI.Dim),327,mid-8);
                arrow.RenderTransform=new RotateTransform(-90,8,8);
                UI.Button(body,0,y,360,height,cell,name+" · "+hint,open,card,17);
            }
            TextBox InputField(int x,int y,int w,int height,string label,int length,string text="",bool multiline=false,bool readOnly=false) {
                var box=UI.Panel(body,x,y,w,height,14,card);
                var input=new TextBox {Text=text,MaxLength=length,AcceptsReturn=multiline,IsReadOnly=readOnly,
                    TextWrapping=multiline?TextWrapping.Wrap:TextWrapping.NoWrap,
                    Foreground=UI.White,FontSize=15,Padding=new Thickness(13,9,10,8),Background=UI.Clear,
                    VerticalContentAlignment=multiline?VerticalAlignment.Top:VerticalAlignment.Center,
                    VerticalScrollBarVisibility=multiline?ScrollBarVisibility.Auto:ScrollBarVisibility.Disabled,
                    CaretBrush=cyan,BorderThickness=new Thickness(0),IsUndoEnabled=!readOnly};
                UI.Name(input,label);box.Child=input;
                input.GotKeyboardFocus+=delegate {box.BorderBrush=cyan;box.BorderThickness=new Thickness(1);};
                input.LostKeyboardFocus+=delegate {box.BorderThickness=new Thickness(0);};
                return input;
            }
            void Chips(int y,string name,string[] items,int selected,Action<int> apply) {
                double w=352.0/items.Length;
                UI.Panel(body,0,y,360,46,16,card);
                for(int i=0;i<items.Length;i++) {
                    int at=i;
                    var b=Btn(body,4+w*i,y+4,w-1,items[i],delegate {apply(at);},at==selected,null,38);
                    b.FontSize=13.5;
                    if(at!=selected) b.Background=UI.Clear;
                    UI.Name(b,name+" · "+items[at]+(selected==at?" · выбрано":""));
                }
            }
            void ToolsPage() {
                Heading("Виджеты",null);
                Entry(0,"history","Продолжить позже","Окна, папки и напоминания",delegate {Page(Section.Desk);},null,59);
                Entry(65,"device","Телефон","Передача, сканер и пульт",delegate {Page(Section.Phone);},null,59);
                Entry(130,"leaf","Сад целей","Отмечай шаги и выращивай росток",delegate {Page(Section.Goals);},green,59);
                Entry(195,"moon","Таймер сна","Плавно приглушить музыку",delegate {Page(Section.Sleep);},violet,59);
                Entry(260,"spark","Оформление","Живые фоны и ссылка на свой стиль",delegate {Page(Section.Studio);},amber,59);
                Entry(325,"game","Созвездие","Короткая игра в островке",delegate {Page(Section.Game);},violet,59);
                Entry(390,"key","Быстрые клавиши","Открывай нужное одним сочетанием",delegate {Page(Section.Shortcuts);},null,59);
                Entry(455,"cloud","Погода","Прогноз на пять дней",delegate {Page(Section.Forecast);},cyan,59);
            }
        }
    }
}
