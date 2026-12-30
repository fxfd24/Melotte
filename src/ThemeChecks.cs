using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Orbit {
    partial class Island {
        static byte[] FramePixels(FrameworkElement scene,double t,int w,int h) {
            if(scene is IslandScene) ((IslandScene)scene).Frame(t);
            else ((ChatStarlight)scene).Frame(t);
            scene.Measure(new Size(w,h));scene.Arrange(new Rect(0,0,w,h));scene.UpdateLayout();
            var shot=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);shot.Render(scene);
            var data=new byte[w*h*4];shot.CopyPixels(data,w*4,0);
            return data;
        }
        void WelcomeProof() {
            var art=new ChatStarlight {Source=skyArt,Width=720,Height=224,IsHitTestVisible=false};
            if(welcomeSky.ActualHeight>0) Assert(Math.Abs(welcomeSky.ActualWidth/360-welcomeSky.ActualHeight/112)<.02,"Constellation keeps the full banner width");
            var still=FramePixels(art,0,720,224);
            Assert(!FramePixels(art,.48,720,224).SequenceEqual(FramePixels(art,1.12,720,224)),"Moving light crosses the mark");
            Assert(still.SequenceEqual(FramePixels(art,0,720,224)),"Static constellation returns on request");
            if(Environment.GetEnvironmentVariable("ATLEYRA_ART_PROOF")!="1") return;
            var folder=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"motion");
            Directory.CreateDirectory(folder);
            var stem=UI.Day?"dawn":"dusk";
            welcomeSky.Opacity=0;
            try {Snapshot("motion/"+stem);}
            finally {welcomeSky.Opacity=1;}
            var p=welcomeSky.TranslatePoint(new Point(0,0),surface);
            File.WriteAllText(Path.Combine(folder,stem+".txt"),Math.Round(2*p.X)+" "+Math.Round(2*p.Y)+" "+
                Math.Round(welcomeSky.ActualWidth*2)+" "+Math.Round(welcomeSky.ActualHeight*2));
            using(var output=File.Create(Path.Combine(folder,stem+".bgra"))) {
                for(int i=0;i<144;i++) {
                    var data=FramePixels(art,.001+i/30.0,720,224);
                    output.Write(data,0,data.Length);
                }
            }
        }
        void MotionProof(int wall,ThemeRecipe recipe,int index) {
            var scene=new IslandScene(true);scene.Size(360,204,wall,recipe);
            var still=FramePixels(scene,0,360,204);
            var first=FramePixels(scene,.25,360,204);
            var next=FramePixels(scene,1.89,360,204);
            Assert(first.SequenceEqual(next)==(recipe!=null && !recipe.Animated),"Expected time-dependent imagery "+index);
            Assert(still.SequenceEqual(FramePixels(scene,0,360,204)),"Static view after disabling motion "+index);
            if(Environment.GetEnvironmentVariable("ATLEYRA_ART_PROOF")!="1" || index>=15) return;
            var folder=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"motion");
            Directory.CreateDirectory(folder);
            // A small, uncompressed BGRA strip for ffmpeg. The host is never
            // captured. This is the same drawing surface as the native carousel.
            using(var output=File.Create(Path.Combine(folder,"sky-"+index+".bgra"))) {
                for(int i=0;i<72;i++) {
                    var data=FramePixels(scene,.63+i/15.0,360,204);
                    output.Write(data,0,data.Length);
                }
            }
        }
        void CheckArtStudio(IslandLook original) {
            Assert(Center.Order.Length==IslandLook.Skies.Length && Center.Order.OrderBy(i=>i).SequenceEqual(Enumerable.Range(0,IslandLook.Skies.Length)),"All artworks in the carousel");
            Assert(!ThemeRecipe.Wants("Отправь «Сделай тему»") && !ThemeRecipe.Wants("Не создавай тему") && ThemeRecipe.Wants("Айлби, создай светлую тему"),"A direct theme request only");
            Assert(ThemeRecipe.Keywords("city light blue rain")!="" && ThemeRecipe.Keywords("city run https://example.org")=="","No tool calls from the palette model");
            var model=ThemeRecipe.Design(original,"придумай тему",5632,"city light blue rain");
            Assert(model.Paint.Light && model.Paint.Kind==1 && model.Paint.Effect==2,"Constrained model keywords");
            var pink=ThemeRecipe.Design(original,"Светлая тема с розовым небом и медленными лепестками",1937);
            Assert(pink.Light && pink.Paint.First==33 && pink.Paint.Effect==4 && pink.Paint.Tempo==1,"Light pink with slow petals");
            Assert(!pink.Link.Contains("розов") && IslandLook.Read(pink.Link).Link==pink.Link && PhoneCode.Render(pink.Link)!=null,"Share appearance only");
            foreach(var bad in new[]{pink.Link+"!",pink.Link.Substring(0,pink.Link.Length-1),pink.Link.Replace(pink.Paint.Code,"80000000000000"),
                pink.Link.Replace("v3-","v2-"),pink.Link.Replace(pink.Paint.Code,"10007700000000")})
                Assert(IslandLook.Read(bad)==null,"Strict recipe validation");
            int n=15;
            foreach(var text in new[]{"Ночной лес со снегом","Светлые горы с золотом","Город и дождь","Закат в пустыне без движения","Планета с метеорами",
                "Волны и блики","Киберпанк и дождь","Огонь и вулкан","Розовые лепестки"}) {
                var shape=ThemeRecipe.Design(original,text,1701+n);
                Assert(IslandLook.Read(shape.Link).Paint.Code==shape.Paint.Code,"Recipe snapshot roundtrip");
                MotionProof(shape.Wall,shape.Paint,n++);
            }
            foreach(int id in Center.Order) MotionProof(id,null,id);
            ClickSetting("Предыдущая тема");ClickSetting("Следующая тема");
            Assert(!center.HandleKey(Key.Right,ModifierKeys.Control) && !center.HandleKey(Key.Left,ModifierKeys.Alt) &&
                center.HandleKey(Key.Right) && center.HandleKey(Key.Left),"Only plain arrows move the carousel");
            Assert(IslandLook.From(prefs).Link==original.Link,"No auto-apply on navigation");
            ClickSetting("Фоны · Игры");ClickSetting("Фон · Майами");Snapshot("style-games");
            ClickSetting("Фоны · Ещё");ClickSetting("Фон · Сакура");ClickSetting("Сбросить");
            ClickSetting("Создать с Айлби");CheckSettingsPage(Section.Studio);Snapshot("theme-create");
            ToolInput("Светлые горы, розовое небо и медленные лепестки");ClickSetting("Создать");
            CheckSettingsPage(Section.Studio);Snapshot("theme-generated");
            ClickSetting("Ещё вариант");ClickSetting("Отмена");
            Assert(IslandLook.From(prefs).Link==original.Link,"Discard artwork");
            ClickSetting("Создать с Айлби");ToolInput("Тёмный город с бирюзовым небом и дождём");ClickSetting("Создать");
            ClickSetting("К примерке");ClickSetting("Поделиться оформлением");
            var url=VisibleParts<TextBox>(center.shell).Single().Text;
            Assert(!url.Contains("город") && IslandLook.Read(url).Paint.Kind==1,"Local generation and share");
            center.HandleKey(Key.Escape);ClickSetting("Применить");
            Assert(IslandLook.From(prefs).Link==url,"Painted style applied");
            ClickSetting("Вернуть прошлый вид");
            Assert(IslandLook.From(prefs).Link==original.Link,"Undo generation");
        }
    }
}
