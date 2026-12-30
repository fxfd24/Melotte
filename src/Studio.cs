using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Orbit {
    partial class Island {
        sealed partial class Center {
            enum StudioTab {Edit,Share,Import,Inspect,Themes,Keys,Arrange,Saved,Create}
            StudioTab studio;
            IslandLook draft,previous,restoreDraft;
            int editGroup,confirmSlot=-1,skyGroup=-1;
            IslandScene sampleScene;
            string styleHint,stylePaste;
            internal bool SceneAnimating {get{return active==Section.Studio && sampleScene!=null && draft!=null && (draft.Paint==null || draft.Paint.Animated);}}
            internal void ShowScene(double t) {if(SceneAnimating) sampleScene.Frame(t);}
            void ResetStudio() {StopPainter();skyGroup=-1;themeRequest=null;artDescription=null;beforePainting=null;draft=previous=restoreDraft=null;confirmSlot=-1;editGroup=0;sampleScene=null;studio=StudioTab.Edit;styleHint=stylePaste=null;}
            void StyleTab(StudioTab tab,string hint=null) {
                studio=tab;styleHint=hint;Page(Section.Studio,false);
            }
            bool StudioBack() {
                if(studio==StudioTab.Edit) return false;
                if(studio==StudioTab.Create) {CancelDesign();return true;}
                if(studio==StudioTab.Inspect) {draft=restoreDraft;StyleTab(StudioTab.Import);return true;}
                if(studio==StudioTab.Saved && confirmSlot!=-1) {confirmSlot=-1;StyleTab(StudioTab.Saved);return true;}
                if(studio==StudioTab.Saved) {StyleTab(StudioTab.Themes);return true;}
                stylePaste=null;
                StyleTab(StudioTab.Edit);return true;
            }
            void StudioPage() {
                sampleScene=null;
                if(draft==null) {
                    draft=IslandLook.From(host.prefs);previous=IslandLook.Read(host.prefs.PreviousLook);
                }
                if(studio==StudioTab.Create) {PaintPage();return;}
                if(studio==StudioTab.Themes) {ThemesPage();return;}
                if(studio==StudioTab.Saved) {SavedPage();return;}
                if(studio==StudioTab.Keys) {KeysPage();return;}
                if(studio==StudioTab.Arrange) {ArrangePage();return;}
                if(studio==StudioTab.Share) {ShareStyle();return;}
                if(studio==StudioTab.Import) {PasteStyle();return;}
                Heading(studio==StudioTab.Inspect?"Примерка":"Оформление",null);
                if(studio==StudioTab.Edit) Carousel();else StyleSample();
                if(studio==StudioTab.Inspect) {ReviewStyle();return;}
                Btn(body,0,152,106,"Темы",delegate {StyleTab(StudioTab.Themes);},false,cyan,40);
                Btn(body,114,152,112,"Кнопки",delegate {StyleTab(StudioTab.Keys);},false,null,40);
                Btn(body,234,152,126,"Раскладка",delegate {StyleTab(StudioTab.Arrange);},false,null,40);
                if(skyGroup<0) skyGroup=ShelfFor(draft.Wall);
                string[] filters={"База","Игры","Ещё"};
                for(int i=0;i<filters.Length;i++) {
                    int index=i;
                    var choice=Btn(body,i*66,201,62,filters[i],delegate {skyGroup=index;StyleTab(StudioTab.Edit);},
                        skyGroup==i,null,35);
                    choice.FontSize=13;
                    UI.Name(choice,"Фоны · "+filters[i]+(skyGroup==i?" · выбрано":""));
                }
                MakeBrushButton(202,201,158,35);
                for(int i=0;i<skies[skyGroup].Length;i++) SkyChoice(skies[skyGroup][i],i);
                if(skyGroup==2) Btn(body,0,299,360,"Все темы",delegate {StyleTab(StudioTab.Themes);},false,cyan,47);
                for(int i=0;i<IslandLook.Palettes.Length;i++) {
                    int at=i;
                    bool picked=draft.Palette==i;
                    var b=UI.Button(body,3+i*36,362,30,30,picked?UI.Icon("check",16,UI.Carbon):null,
                        IslandLook.Palettes[i]+(picked?" · выбрано":""),delegate {draft.Palette=at;StyleTab(StudioTab.Edit);},IslandLook.Fill(i),16);
                    b.ToolTip=IslandLook.Palettes[i];
                }
                bool dirty=draft.Link!=IslandLook.From(host.prefs).Link;
                if(dirty) {
                    Btn(body,0,401,162,"Сбросить",delegate {draft=IslandLook.From(host.prefs);skyGroup=ShelfFor(draft.Wall);StyleTab(StudioTab.Edit);},false,null,45);
                    Btn(body,171,401,189,"Применить",delegate {ApplyStyle(false);},true,null,45);
                } else if(previous!=null) {
                    Btn(body,0,401,360,"Вернуть прошлый вид",delegate {draft=previous;ApplyStyle(true);},false,cyan,45);
                } else {
                    Btn(body,0,401,360,"Мои стили",delegate {StyleTab(StudioTab.Saved);},false,cyan,45);
                }
                var share=Btn(body,0,456,172,"Поделиться",delegate {StyleTab(StudioTab.Share);},false,cyan,46);
                UI.Name(share,"Поделиться оформлением");
                Btn(body,180,456,180,"Вставить ссылку",delegate {stylePaste="";StyleTab(StudioTab.Import);},false,null,46);
            }
            void SkyChoice(int index,int at) {
                bool selected=draft.Paint==null && draft.Wall==index;
                var sample=UI.Box(null,0,0,116,49);
                sample.IsHitTestVisible=false;
                sample.Clip=new RectangleGeometry(new Rect(0,0,116,49),13,13);
                var sky=UI.Put(sample,new IslandScene(true),0,0);
                sky.Size(116,49,index);
                var shade=new LinearGradientBrush(Artwork.ColorOf("#DD080B18"),Artwork.ColorOf("#00080B18"),0);
                shade.GradientStops.Add(new GradientStop(Artwork.ColorOf("#AB080B18"),.55));
                shade.Freeze();
                UI.Panel(sample,0,0,116,49,13,shade);
                UI.Text(sample,IslandLook.Skies[index],9,15,88,13.4,UI.Paper,true);
                if(selected) {
                    var dot=UI.Panel(sample,94,5,17,17,9,IslandLook.Ink(draft.Palette));
                    dot.Child=UI.Icon("check",13,UI.Carbon);
                }
                var button=UI.Button(body,at%3*122,244+at/3*54,116,49,sample,
                    "Фон · "+IslandLook.Skies[index]+(selected?" · выбрано":""),delegate {draft.Wall=index;draft.Paint=null;StyleTab(StudioTab.Edit);},card,13);
                PictureEdge(button,sample,116,49,13,selected?IslandLook.Ink(draft.Palette):null);
            }
            void ShareStyle() {
                Heading("Мой стиль",null);
                string link=draft.Link;
                var qr=UI.Panel(body,79,4,202,202,14,Brushes.White);
                var image=new Image {Source=PhoneCode.Render(link),Width=196,Height=196,SnapsToDevicePixels=true};
                RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.NearestNeighbor);qr.Child=image;
                Paragraph(body,8,219,344,64,"Ссылка бессрочная. Чтобы примерить этот вид, вставь её в «Оформление» в Атлейре.",14.4).TextAlignment=TextAlignment.Center;
                InputField(0,287,360,74,"Ссылка на оформление",120,link,true,true);
                Btn(body,0,375,360,"Скопировать ссылку",delegate {
                    try {
                        if(!host.checking) Clipboard.SetText(link);
                        StyleTab(StudioTab.Share,"Ссылка скопирована.");
                    } catch(Exception) {StyleTab(StudioTab.Share,"Буфер занят. Выдели и скопируй ссылку вручную.");}
                },true,null,45);
                Paragraph(body,4,435,352,76,styleHint??"В ссылке только внешний вид. Город, чаты, команды, файлы и разрешения останутся на ПК.",14,styleHint==null?UI.Grey:cyan);
            }
            void PasteStyle() {
                Heading("Примерить",null);
                UI.Text(body,"Ссылка на оформление",3,27,352,19,UI.White,true);
                var input=InputField(0,74,360,96,"Вставь ссылку на стиль",150,stylePaste??"",true);
                input.TextChanged+=delegate {stylePaste=input.Text;};
                Paragraph(body,5,190,350,77,"Сначала покажу, как будет выглядеть островок. Ссылку проверю на этом компьютере.",15);
                Btn(body,0,286,140,"Отмена",delegate {StudioBack();},false,null,43);
                Btn(body,149,286,211,"Посмотреть",delegate {
                    var style=IslandLook.Read(input.Text.Trim());
                    if(style==null) {StyleTab(StudioTab.Import,"Проверь ссылку. Подойдёт только ссылка на оформление из Атлейры.");return;}
                    restoreDraft=draft;draft=style;StyleTab(StudioTab.Inspect);
                },true,null,43);
                if(styleHint!=null) Paragraph(body,5,349,350,109,styleHint,14,amber);
            }
            void StyleLine(int y,string label,string value) {
                UI.Text(body,label,14,y,115,14,UI.Grey);
                UI.Text(body,value,124,y,219,14,UI.White,true,TextAlignment.Right);
            }
            void ReviewStyle() {
                UI.Panel(body,0,157,360,184,17,card);
                StyleLine(175,"Островок",IslandLook.Views[draft.View]+"  ·  "+IslandLook.Scales[draft.Size]);
                StyleLine(209,"Фон",draft.Backdrop);
                StyleLine(243,"Цвет",IslandLook.Palettes[draft.Palette]);
                StyleLine(277,"Плеер",MusicLooks[draft.Player]+(draft.Player==0?"  ·  "+CoverNames[draft.Cover]:""));
                bool keep=!draft.CanSetView(host.prefs);
                StyleLine(309,"Кнопки",LayoutSummary(draft));
                Paragraph(body,5,351,350,90,keep?
                    "У автора включена погода. Сохраню твой вид островка. Включить прогноз можно отдельно в настройках.":
                    "Изменятся вид и порядок кнопок. Прошлый стиль можно вернуть в оформлении.",14.6,keep?amber:UI.Grey);
                Btn(body,0,447,152,"Отмена",delegate {draft=restoreDraft;stylePaste=null;StyleTab(StudioTab.Edit);},false,null,46);
                Btn(body,161,447,199,"Применить",delegate {ApplyStyle(false);},true,null,46);
            }
            void ApplyStyle(bool undo) {
                var old=IslandLook.From(host.prefs);
                previous=undo?null:old;
                host.prefs.PreviousLook=undo?null:old.Link;
                draft.Apply(host.prefs);skyGroup=ShelfFor(draft.Wall);
                // Only restoring this user's own view may resume their already configured forecast.
                if(undo && draft.View==1 && host.CityReady) host.prefs.Appearance=1;
                if(old.View!=host.prefs.Appearance) host.WeatherChanged();
                draft=IslandLook.From(host.prefs);
                host.Rebuild();stylePaste=null;StyleTab(StudioTab.Edit);
            }
        }
    }
}
