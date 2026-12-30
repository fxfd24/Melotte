using System;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Orbit {
    partial class Island {
        static int ArtSeed() {return (int)(unchecked((uint)Guid.NewGuid().GetHashCode())%1000000u);}
        bool OfferTheme(string input,bool keepDraft) {
            if(!ThemeRecipe.Wants(input)) return false;
            Ask(input,keepDraft);
            var idea=ThemeRecipe.Design(IslandLook.From(prefs),input,ArtSeed());
            Say("Вот идея для островка. "+idea.Backdrop+", "+IslandLook.Palettes[idea.Palette].ToLowerInvariant()+
                (idea.Paint.Animated && Motion?", "+ThemeRecipe.Effects[idea.Paint.Effect].ToLowerInvariant():"")+
                ". Можешь примерить её или описать другой вариант.",
                NextChoice("Примерить тему",delegate {
                    OpenCenter(Section.Studio);
                    if(InSettings && center.Current==Section.Studio) center.NewDesign(input,idea);
                }));
            return true;
        }
        sealed partial class Center {
            CancellationTokenSource painter;
            string themeRequest,artMessage,artDescription;
            IslandLook beforePainting;
            void MakeBrushButton(int x,int y,int w,int h) {
                var label=UI.Box(null,0,0,143,28);
                UI.Put(label,UI.Icon("spark",18,cyan),2,5);
                UI.Text(label,"Создать с Айлби",25,4,118,13.5,UI.White,true);
                UI.Button(body,x,y,w,h,label,"Создать с Айлби",delegate {NewDesign(themeRequest,null);},card,13);
            }
            internal void NewDesign(string text,IslandLook idea) {
                StopPainter();beforePainting=draft;artMessage=null;
                themeRequest=text??"";artDescription=idea==null?null:themeRequest;
                if(idea!=null) draft=idea;
                StyleTab(StudioTab.Create);
            }
            void StopPainter() {
                var request=painter;
                painter=null;
                if(request!=null) request.Cancel();
            }
            void CancelDesign() {
                StopPainter();draft=beforePainting;beforePainting=null;
                StyleTab(StudioTab.Edit);
            }
            void DrawDesign(string words,string hints,string status) {
                themeRequest=words;artDescription=themeRequest.Trim();
                draft=ThemeRecipe.Design(beforePainting,artDescription,ArtSeed(),hints);
                skyGroup=ShelfFor(draft.Wall);
                artMessage=status;
                StyleTab(StudioTab.Create);
            }
            async void ModelDesign(string key,string words) {
                if(painter!=null || host.checking || gone || !Model.Neural(key) || host.Lite) return;
                string hints="";
                using(var request=new CancellationTokenSource()) {
                    painter=request;
                    request.CancelAfter(TimeSpan.FromSeconds(42));
                    StyleTab(StudioTab.Create);
                    try {
                        string reply=await host.Brain.Ask(key,ThemeRecipe.Prompt,words,"theme",new Progress<string>(delegate {}),request.Token);
                        hints=ThemeRecipe.Keywords(reply);
                    } catch(Exception) {
                        // A missing file, malformed response or a busy local runtime
                        // must never initiate a model download or an online request.
                        hints="";
                    }
                    if(gone || painter!=request || studio!=StudioTab.Create || active!=Section.Studio) return;
                    painter=null;
                    DrawDesign(words,hints,hints.Length==0?"Модель не ответила по формату. Вариант собрал Айлби Мини.":"Палитру и настроение подсказала "+Model.Display(key)+".");
                }
            }
            void PaintPage() {
                Heading("Своя тема",null);
                bool busy=painter!=null;
                var sky=PreviewSky(0,202);
                UI.Panel(sky,0,128,360,74,0,CaptionShade);
                UI.Text(sky,draft.Backdrop,15,161,191,20,UI.Paper,true);
                string status=draft.Paint!=null && draft.Paint.Animated && host.Motion?ThemeRecipe.Effects[draft.Paint.Effect]:"Без анимации";
                UI.Text(sky,draft.Paint==null?"":status,198,170,146,13.5,UI.Paper,true,TextAlignment.Right);
                UI.Text(body,"Опиши свою тему",3,214,221,16,UI.White,true);
                UI.Text(body,"На этом ПК",221,216,136,13.5,cyan,true,TextAlignment.Right);
                var text=InputField(0,243,360,76,"Цвет, пейзаж, движение",320,themeRequest,true,busy);
                if(busy) {
                    Paragraph(body,4,340,350,71,"Подбираю цвета и детали с помощью локальной модели. Можно остановить и оставить прежний стиль.",14.6);
                    Btn(body,0,455,360,"Остановить",delegate {StopPainter();StyleTab(StudioTab.Create);},false,cyan,45);
                    return;
                }
                string key=host.BrainKey;
                bool extra=!host.Lite && Model.Neural(key) && (Model.Ollama(key) || host.Models.Ready(Model.Find(key)));
                var caption=Paragraph(body,4,332,352,52,artMessage??"Например, «Светлые горы, розовое небо и медленные лепестки».",14.3);
                var again=Btn(body,0,393,extra?174:360,"Создать",delegate {DrawDesign(text.Text.Trim(),"","");},false,cyan,44);
                Button model=null;
                if(extra) {
                    model=Btn(body,182,393,178,"С моей моделью",delegate {ModelDesign(key,text.Text.Trim());},false,null,44);
                    model.ToolTip=Model.Display(key)+" · локально";
                }
                Btn(body,0,447,142,"Отмена",CancelDesign,false,null,46);
                var accept=Btn(body,151,447,209,"К примерке",delegate {
                    beforePainting=null;
                    StyleTab(StudioTab.Edit);
                },true,null,46);
                Action refresh=delegate {
                    themeRequest=text.Text;
                    string typed=themeRequest.Trim();
                    bool current=typed.Length>0 && artDescription==typed && draft.Paint!=null;
                    again.IsEnabled=typed.Length>0;
                    if(model!=null) model.IsEnabled=again.IsEnabled;
                    again.Content=current?"Ещё вариант":"Создать";UI.Name(again,again.Content.ToString());
                    accept.IsEnabled=current;
                    caption.Text=current ?
                        (!String.IsNullOrEmpty(artMessage)?artMessage:"Готово. Цвет кнопок и раскладку можно поменять на примерке.") :
                        "Например, «Светлые горы, розовое небо и медленные лепестки».";
                };
                text.TextChanged+=delegate {refresh();};refresh();
                if(!host.checking && themeRequest.Length==0) text.Focus();
            }
        }
    }
}
