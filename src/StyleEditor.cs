using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Orbit {
    partial class Island {
        sealed partial class Center {
            static readonly string[][] styleChoices={
                new[]{"Снизу","Сверху"},new[]{"Всё","Значки","Текст"},
                new[]{"Центр","Слева","Справа"},new[]{"Кнопки","Трек"},new[]{"Пилюли","Плитки","Без фона"}
            };
            static readonly string[] styleFields={"Вкладки","Подписи","Плеер","При наведении","Панель"};
            static string LayoutSummary(IslandLook look) {
                int off=0;
                for(int g=0;g<4;g++) off+=IslandLayout.Items[g].Length-look.Layout.Visible(g).Length;
                return (look.Layout.AtTop?"Вкладки сверху":"Вкладки снизу")+(off==0?"":" · скрыто "+off);
            }
            Canvas PreviewSky(int y,int h) {
                var c=UI.Box(body,0,y,360,h);c.IsHitTestVisible=false;
                c.Clip=new RectangleGeometry(new Rect(0,0,360,h),18,18);
                sampleScene=UI.Put(c,new IslandScene(true),0,0);
                sampleScene.Size(360,h,draft.Wall,draft.Paint);
                return c;
            }
            void DockSample(Canvas parent,int y) {
                var bar=UI.Box(parent,0,y,360,43);
                var layout=draft.Layout;
                NavigationBase(bar,layout,draft.Light);
                int[] keys=layout.Visible(IslandLayout.Dock);
                double cell=352.0/keys.Length;
                for(int i=0;i<keys.Length;i++) {
                    Brush fill;
                    var view=TabFace(keys[i],i==0,layout,IslandLook.TextInk(draft.Palette,draft.Light),out fill,draft.Light);
                    view.HorizontalAlignment=HorizontalAlignment.Center;
                    view.VerticalAlignment=VerticalAlignment.Center;
                    var button=UI.Panel(bar,4+cell*i,4,cell,35,layout.Surface==1?9:18,fill);
                    button.Child=view;
                }
            }
            void PlayerSample(Canvas parent,int y,bool quick) {
                var layout=draft.Layout;
                var ink=IslandLook.TextInk(draft.Palette,draft.Light);
                int[] order=layout.Visible(IslandLayout.Player);
                double x=layout.MusicX(order.Length)+29,step=75;
                if(quick) {
                    double width=IslandLayout.TransportWidth(order.Length);
                    x=layout.SongFirst?360-width+12:32;step=46;
                    int left=layout.SongFirst?12:170;
                    UI.Put(parent,UI.Icon("music",24,ink),left,y-12);
                    UI.Text(parent,"Тихий вечер",left+34,y-12,127,15.5,UI.MainInk(draft.Light),true);
                }
                foreach(int key in order) {
                    double d=key==1?(quick?40:46):34;
                    var panel=UI.Panel(parent,x-d/2,y-d/2,d,d,draft.Palette==8?13:d/2,key==1?IslandLook.ButtonFill(draft.Palette,draft.Light):UI.Clear);
                    panel.Child=UI.Icon(key==1?"play":key==0?"prev":"next",key==1?21:19,key==1?(draft.Light?Brushes.White:UI.Carbon):UI.MainInk(draft.Light));
                    x+=step;
                }
            }
            void StyleSample() {
                var sky=PreviewSky(0,144);
                UI.Panel(sky,0,0,360,144,0,Artwork.Ink(draft.Light?"#B2F8FCFF":"#A6070B1B"));
                bool above=draft.Layout.AtTop;
                var ink=IslandLook.TextInk(draft.Palette,draft.Light);
                UI.Text(sky,IslandTheme.Label(draft),15,above?51:9,190,15,UI.MainInk(draft.Light),true);
                UI.Text(sky,IslandLook.Palettes[draft.Palette],205,above?51:9,138,14,ink,true,TextAlignment.Right);
                PlayerSample(sky,above?106:62,false);
                DockSample(sky,above?0:101);
            }
            double galleryOffset;
            void ThemesPage() {
                Heading("Темы",null);
                // Two columns with different crops. Keep the horizon and the
                // focal point in view, with the caption on the bottom scrim.
                int[] ids={9,8,10,7,4,11,2,12,13,14,1,3,5,6,0};
                int[] heights={121,168,161,160,165,133,163,152,122,153,145,161,132,147,108};
                int[] tops=new int[ids.Length],columns=new int[2];
                for(int i=0;i<ids.Length;i++) {tops[i]=columns[i%2];columns[i%2]+=heights[i]+10;}
                var gallery=UI.Box(null,0,0,350,Math.Max(columns[0],columns[1])-10);
                gallery.HorizontalAlignment=HorizontalAlignment.Left;
                var scroll=new ScrollViewer {Width=360,Height=440,Content=gallery,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden,
                    HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,CanContentScroll=false,Background=UI.Clear,PanningMode=PanningMode.VerticalOnly};
                var rail=UI.Panel(body,356,0,3,110,1.5,Artwork.Ink("#627189"));
                scroll.ScrollChanged+=delegate {
                    rail.Height=440*440/Math.Max(440,scroll.ExtentHeight);
                    Canvas.SetTop(rail,(440-rail.Height)*scroll.VerticalOffset/Math.Max(1,scroll.ScrollableHeight));
                    if(scroll.ScrollableHeight>0) galleryOffset=scroll.VerticalOffset;
                };
                UI.Put(body,scroll,0,2);
                scroll.ScrollToVerticalOffset(galleryOffset);
                for(int i=0;i<ids.Length;i++) {
                    var theme=IslandTheme.All[ids[i]];
                    int h=heights[i];
                    const int w=170;
                    var view=UI.Box(null,0,0,w,h);
                    view.Clip=new RectangleGeometry(new Rect(0,0,w,h),17,17);
                    view.IsHitTestVisible=false;
                    var picture=UI.Put(view,new IslandScene(true),0,0);picture.Size(w,h,theme.Wall);
                    var ink=IslandLook.Ink(theme.Palette);
                    UI.Panel(view,0,h-64,w,64,0,CaptionShade);
                    UI.Text(view,theme.Name,12,h-35,139,15.5,UI.Paper,true);
                    UI.Panel(view,145,h-27,10,10,5,IslandLook.Fill(theme.Palette));
                    bool selected=theme.Matches(draft);
                    if(selected) {
                        var icon=UI.Panel(view,133,10,27,27,14,ink);
                        icon.Child=UI.Icon("check",16,UI.Carbon);
                    }
                    var button=UI.Button(gallery,i%2*180,tops[i],w,h,view,"Тема · "+theme.Name+(selected?" · выбрано":""),
                        delegate {SetPreset(theme);},card,17);
                    PictureEdge(button,view,w,h,17,selected?ink:null);
                }
                Entry(455,"folder","Мои стили","Сохрани до трёх вариантов",delegate {StyleTab(StudioTab.Saved);},null,58);
            }
            static readonly Brush CaptionShade=CaptionGradient();
            static Brush CaptionGradient() {
                var shade=new LinearGradientBrush(Artwork.ColorOf("#00020916"),Artwork.ColorOf("#ED030711"),90);
                shade.GradientStops.Add(new GradientStop(Artwork.ColorOf("#AA030711"),.52));
                shade.Freeze();return shade;
            }
            static void PictureEdge(Button button,Canvas image,double w,double h,double r,Brush selected) {
                var edge=UI.Panel(image,1,1,w-2,h-2,r-1,UI.Clear);
                var normal=selected??Artwork.Ink("#30D7EEFF");
                Action update=delegate {
                    bool focused=button.IsKeyboardFocused || button.IsMouseOver;
                    edge.BorderBrush=focused?UI.White:normal;
                    edge.BorderThickness=new Thickness(focused || selected!=null?2:1);
                };
                button.MouseEnter+=delegate {update();};button.MouseLeave+=delegate {update();};
                button.GotKeyboardFocus+=delegate {update();};button.LostKeyboardFocus+=delegate {update();};
                update();
            }
            void SavedPage() {
                Heading("Мои стили",null);
                string[] slots=host.prefs.SavedLooks;
                if(confirmSlot>=0) {
                    int slot=confirmSlot%3;bool erase=confirmSlot>=3;
                    UI.Text(body,(erase?"Удалить":"Заменить")+" стиль "+(slot+1)+"?",3,44,352,22,UI.White,true);
                    Paragraph(body,4,98,351,80,erase?"Исчезнет только сохранённый вариант. Островок останется как есть.":
                        "Сохраню здесь стиль из примерки. Старый вариант останется доступен только по прежней ссылке.",15);
                    Btn(body,0,201,166,"Отмена",delegate {confirmSlot=-1;StyleTab(StudioTab.Saved);},false,null,43);
                    Btn(body,175,201,185,erase?"Удалить":"Заменить",delegate {SaveLook(slot,erase);},true,null,43);
                    return;
                }
                Paragraph(body,4,2,350,53,"Сохраняй варианты на этом ПК. Примерь любой из них перед применением.",14.6);
                for(int i=0;i<slots.Length;i++) {
                    int idx=i;var entry=IslandLook.Read(slots[i]);var box=UI.Box(body,0,65+i*119,360,110);
                    UI.Panel(box,0,0,360,110,16,card);
                    UI.Panel(box,13,14,20,20,10,entry==null?line:IslandLook.Ink(entry.Palette));
                    UI.Text(box,"Стиль "+(i+1),43,12,98,16,UI.White,true);
                    UI.Text(box,entry==null?"Свободно":entry.Backdrop+" · "+IslandLook.Palettes[entry.Palette],130,14,214,14,UI.Grey,false,TextAlignment.Right);
                    if(entry==null) {
                        Btn(box,11,51,338,"Сохранить сюда",delegate {SaveLook(idx,false);},false,cyan,43);
                    } else {
                        Btn(box,11,51,119,"Примерить",delegate {draft=entry;StyleTab(StudioTab.Edit);},false,cyan,43);
                        Btn(box,136,51,111,"Заменить",delegate {confirmSlot=idx;StyleTab(StudioTab.Saved);},false,null,43);
                        Btn(box,253,51,96,"Удалить",delegate {confirmSlot=3+idx;StyleTab(StudioTab.Saved);},false,null,43);
                    }
                }
                if(styleHint!=null) UI.Text(body,styleHint,6,425,353,14,cyan);
                Btn(body,0,467,360,"К оформлению",delegate {StyleTab(StudioTab.Edit);},false,null,44);
            }
            void SaveLook(int slot,bool erase) {
                var saved=host.prefs.SavedLooks;
                saved[slot]=erase?null:draft.Link;
                bool written=host.Save();confirmSlot=-1;
                StyleTab(StudioTab.Saved,!written?"Не записано. Проверь доступ к папке настроек.":erase?"Стиль удалён":"Стиль "+(slot+1)+" сохранён");
            }
            void ArrangePage() {
                Heading("Раскладка",null);
                StyleSample();
                for(int i=0;i<styleFields.Length;i++) {
                    int field=i,y=157+51*i;
                    UI.Text(body,styleFields[i],3,y+10,112,13.3,UI.White,true);
                    int size=styleChoices[i].Length;
                    double x=114,cell=(360-x)/size;
                    for(int j=0;j<size;j++) {
                        int to=j;
                        string value=styleChoices[i][j];
                        var key=Btn(body,x+cell*j,y,cell-4,value,delegate {draft.Layout=draft.Layout.Change(field,to);StyleTab(StudioTab.Arrange);},draft.Layout.Option(i)==j,null,39);
                        key.FontSize=13;
                        UI.Name(key,styleFields[i]+" · "+value+(draft.Layout.Option(i)==j?" · выбрано":""));
                    }
                }
                Paragraph(body,4,411,353,44,draft.Layout.SongFirst?"При наведении сначала идёт название трека, за ним кнопки плеера.":"При наведении слева будут кнопки плеера, за ними название трека.",13.7);
                LayoutFooter();
            }
            void LayoutFooter() {
                Btn(body,0,468,147,"По умолчанию",delegate {draft.Layout=IslandLayout.Load(null);StyleTab(studio);},false,null,44);
                Btn(body,155,468,205,"К примерке",delegate {StyleTab(StudioTab.Edit);},true,null,44);
            }
            void KeysPage() {
                Heading("Кнопки",null);
                Chips(0,"Группа",IslandLayout.Groups,editGroup,delegate(int i){editGroup=i;StyleTab(StudioTab.Keys);});
                var layout=draft.Layout;
                var c=PreviewSky(60,61);
                UI.Panel(c,0,0,360,61,0,Artwork.Ink(draft.Light?"#BFF8FCFF":"#AD050812"));
                if(editGroup==IslandLayout.Dock) DockSample(c,9);
                else if(editGroup==IslandLayout.Player) PlayerSample(c,30,true);
                else {
                    int[] keys=layout.Visible(editGroup);
                    int pos=16;
                    if(editGroup==IslandLayout.Chat) {UI.Text(c,"Айлби",pos,17,115,18,UI.MainInk(draft.Light),true);pos=274-keys.Length*43;}
                    foreach(int k in keys) {
                        if(editGroup==IslandLayout.Chat) {
                            UI.Put(c,UI.Icon(k==0?"history":k==1?"plus":"pin",19,UI.MainInk(draft.Light)),pos,20);
                            pos+=43;
                        } else if(k==3) {UI.Put(c,UI.Icon("pin",18,UI.MainInk(draft.Light)),pos,21);pos+=36;}
                        else {
                            int width=k==0?63:k==1?93:69;
                            UI.Text(c,k==0?DateTime.Now.ToString("HH:mm"):k==1?DateTime.Now.ToString("ddd, d MMM",Russian).TrimEnd('.'):"80%",pos,20,width,15,k==2?IslandLook.TextInk(draft.Palette,draft.Light):UI.MainInk(draft.Light),true);
                            pos+=width;
                        }
                    }
                    if(editGroup==IslandLayout.Header) UI.Put(c,UI.Icon("gear",20,UI.Secondary(draft.Light)),312,20);
                    else {UI.Put(c,UI.Icon("more",20,UI.Grey),274,20);UI.Put(c,UI.Icon("up",19,UI.Grey),316,20);}
                }
                int count=IslandLayout.Items[editGroup].Length;
                for(int k=0;k<count;k++) {
                    int slot=k,y=136+k*60;
                    string name=IslandLayout.Items[editGroup][layout.At(editGroup,k)];
                    bool show=layout.Shown(editGroup,k);
                    UI.Panel(body,0,y,360,54,15,card);
                    UI.Text(body,name,14,y+15,137,15,show?UI.White:UI.Grey,true);
                    for(int j=0;j<2;j++) {
                        int by=j==0?-1:1;
                        var move=UI.Symbol(body,150+j*45,y+7,40,j==0?"up":"down",(j==0?"Поднять":"Опустить")+" · "+name,
                            delegate {draft.Layout=draft.Layout.Move(editGroup,slot,by);StyleTab(StudioTab.Keys);},UI.White,line);
                        move.IsEnabled=k+by>=0 && k+by<count;
                        if(!move.IsEnabled) move.Opacity=.35;
                    }
                    bool required=layout.Toggle(editGroup,k)==layout;
                    string action=required?"Оставить":show?"Скрыть":"Показать";
                    var button=Btn(body,247,y+7,103,action,delegate {draft.Layout=draft.Layout.Toggle(editGroup,slot);StyleTab(StudioTab.Keys);},false,show?UI.Grey:cyan,40);
                    UI.Name(button,action+" · "+name);
                    button.IsEnabled=!required;
                    if(required) button.Opacity=.65;
                }
                string hint=editGroup==IslandLayout.Dock?"Виджеты откроются на доступной вкладке. Оставь хотя бы одну.":
                    editGroup==IslandLayout.Player?"Кнопки изменятся и в плеере, и при наведении. Оставь хотя бы одну.":
                    editGroup==IslandLayout.Chat?"Меню и сворачивание всегда под рукой. Команды Айлби останутся доступны.":
                    "Скрытые элементы можно вернуть здесь. Настройки и чат всегда доступны.";
                Paragraph(body,4,386,350,67,hint,14);
                LayoutFooter();
            }
        }
    }
}
