using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Threading;

namespace Orbit {
    partial class Island {
        sealed partial class Center {
            CancellationTokenSource findCity;
            TextBox cityBox;
            TextBlock forecast;
            Canvas cityMatches;
            string cityDraft="";
            void CancelCitySearch() {
                if(findCity!=null) findCity.Cancel();
                findCity=null;
            }
            internal void UpdateForecast() {
                if(active!=Section.Appearance || gone || forecast==null) return;
                forecast.Text=!host.CityReady?"Город не выбран":host.prefs.Appearance==1?
                    host.prefs.WeatherCity+"    "+host.temperature+"   "+host.sky:host.prefs.WeatherCity+"   ·   погода выключена";
                forecast.ToolTip=host.weatherHint;
            }
            void PickLook(int style) {
                if(style==1 && !host.CityReady) {
                    cityBox.Focus();
                    ExplainCity("Укажи название города и нажми «Найти».");
                    return;
                }
                host.prefs.Appearance=style;
                host.WeatherChanged();host.Rebuild();
                Page(Section.Appearance,false);
            }
            void Look(int style,string title,string hint) {
                int x=style*216;
                bool selected=style==host.prefs.Appearance;
                var preview=UI.Box(null,0,0,208,128);
                preview.IsHitTestVisible=false;
                var frame=UI.Panel(preview,0,0,208,128,17,selected?Artwork.Ink("#152F39"):card);
                frame.BorderThickness=new Thickness(selected?1.5:1);
                frame.BorderBrush=selected?cyan:line;
                if(style==0 || style==1) {
                    if(style==1) UI.Panel(preview,34,16,140,48,24,UI.Dark);
                    var planet=UI.Put(preview,new Orbi(true),style==0?74:111,18);
                    planet.Set(Model.Neural(host.BrainKey),Orbi.Mood.Ready,false);
                    if(style==1) {
                        UI.Text(preview,"+18°",45,20,60,16.5,UI.White,true,TextAlignment.Center);
                        UI.Text(preview,"Ясно",45,42,60,12,UI.Grey,true,TextAlignment.Center);
                    }
                } else {
                    UI.Panel(preview,26,19,156,42,21,UI.Dark);
                    var clockOrbi=UI.Put(preview,new Orbi(true),126,22);
                    clockOrbi.RenderTransform=new ScaleTransform(.83,.83);
                    clockOrbi.Set(Model.Neural(host.BrainKey),Orbi.Mood.Ready,false);
                    UI.Text(preview,"15:47",63,28,62,16,UI.White,true,TextAlignment.Center);
                    UI.Put(preview,UI.Icon("pulse",20,cyan),39,30);
                }
                UI.Text(preview,title,12,71,184,16,selected?cyan:UI.White,true,TextAlignment.Center);
                UI.Text(preview,hint,8,98,192,13,UI.Grey,false,TextAlignment.Center);
                if(selected) UI.Put(preview,UI.Icon("check",16,cyan),181,9);
                UI.Button(body,x,35,208,128,preview,title+(selected?" · выбран":""),delegate {PickLook(style);},UI.Clear,17);
            }
            void ExplainCity(string message) {
                cityMatches.Children.Clear();cityMatches.Height=83;
                Paragraph(cityMatches,3,7,586,60,message);
            }
            async void FindCity() {
                CancelCitySearch();
                string name=cityBox.Text.Trim();
                if(!City.ValidQuery(name)) {ExplainCity("Введи название города буквами. Например, Казань.");return;}
                if(host.checking) return;
                var cts=findCity=new CancellationTokenSource();
                ExplainCity("Ищу города…");
                try {
                    var found=await City.Find(name,cts.Token);
                    if(cts.IsCancellationRequested || gone || findCity!=cts || active!=Section.Appearance) return;
                    if(found.Length==0) {ExplainCity("Не нашёл город. Проверь название или попробуй другой язык.");return;}
                    cityMatches.Children.Clear();
                    int y=0;
                    cityMatches.Height=33*Math.Min(4,found.Length);
                    foreach(var city in found) {
                        string label=city.Label;
                        var b=Btn(cityMatches,0,y,596,label.Length>62?label.Substring(0,61)+"…":label,delegate {
                            if(!IsVisible) return;
                            cityDraft="";host.ApplyCity(city);Page(Section.Appearance,false);
                        },false,cyan,31);
                        UI.Name(b,"Показывать погоду · "+label);
                        y+=33;
                        if(y>=132) break;
                    }
                } catch(Exception) {
                    if(findCity==cts && !cts.IsCancellationRequested) ExplainCity("Не удалось получить ответ от Open-Meteo. Проверь подключение и повтори поиск.");
                } finally {
                    if(findCity==cts) findCity=null;
                    cts.Dispose();
                }
            }
            void AppearancePage() {
                CancelCitySearch();
                Heading("Внешний вид","Выбери вид свёрнутого островка. Нажатие на любой из них открывает чат.");
                Look(0,"Только Айлби","Без часов и текста");
                Look(1,"Погода","Город выбираешь ты");
                Look(2,"Классика","Часы, таймер и трек");
                bool on=host.Motion && host.prefs.AnimateOrbi;
                var face=Card(body,174,55);
                var sample=UI.Put(face,new Orbi(true),11,6);
                sample.Look=host.CursorDirection;
                sample.Set(Model.Neural(host.BrainKey),Orbi.Mood.Ready,host.FaceMotion);
                UI.Text(face,"Движение Айлби",84,6,350,15.2,UI.White,true);
                string info=host.Lite?"В Lite Айлби всегда неподвижен.":!host.prefs.Animate?"Включи анимации в настройках островка.":
                    !SystemParameters.ClientAreaAnimation?"Анимации отключены в Windows.":"Моргает и следит глазами за мышью.";
                UI.Text(face,info,84,28,400,13,UI.Grey);
                var move=Btn(face,492,9,135,on?"Включено":"Выключено",delegate{
                    host.prefs.AnimateOrbi=!host.prefs.AnimateOrbi;host.Save();host.RefreshFaces();Page(Section.Appearance,false);
                },on,null,37);
                move.IsEnabled=host.Motion;
                UI.Name(move,on?"Выключить движение Айлби":"Включить движение Айлби");
                var panel=Card(body,240,258);
                UI.Put(panel,UI.Icon("cloud",22,cyan),19,15);
                UI.Text(panel,"Погода",49,13,129,17,UI.White,true);
                forecast=UI.Text(panel,"",157,17,343,13.5,UI.Grey,true);
                UpdateForecast();
                if(host.CityReady) Btn(panel,501,9,126,"Забыть город",delegate {
                    host.ApplyCity(null);cityDraft="";Page(Section.Appearance,false);
                },false,UI.Grey,33);
                var frame=UI.Panel(panel,21,55,462,43,12,bg);
                frame.BorderBrush=Artwork.Ink("#647189");frame.BorderThickness=new Thickness(1);
                cityBox=new TextBox {Text=cityDraft,FontSize=15.5,Foreground=UI.White,CaretBrush=cyan,BorderThickness=new Thickness(0),
                    Background=UI.Clear,VerticalContentAlignment=VerticalAlignment.Center,MaxLength=62,Padding=new Thickness(11,2,10,3)};
                frame.Child=cityBox;UI.Name(cityBox,"Город для погоды");
                var hint=UI.Text(panel,"Название города",35,66,368,15,UI.Grey);
                UI.Show(hint,cityBox.Text.Length==0);
                cityBox.TextChanged+=delegate{CancelCitySearch();cityDraft=cityBox.Text;UI.Show(hint,cityBox.Text.Length==0);cityMatches.Children.Clear();};
                cityBox.GotKeyboardFocus+=delegate{frame.BorderBrush=cyan;};
                cityBox.LostKeyboardFocus+=delegate{frame.BorderBrush=Artwork.Ink("#647189");};
                cityBox.PreviewKeyDown+=delegate(object o,KeyEventArgs e){if(e.Key==Key.Return) {e.Handled=true;FindCity();}};
                Btn(panel,494,55,123,"Найти",FindCity,true,null,43);
                Paragraph(panel,23,108,592,46,"При поиске Open-Meteo получит название города. Выбери результат, чтобы показывать погоду и обновлять её каждые 30 минут по координатам города.",13.5);
                cityMatches=UI.Box(null,0,0,598,138);
                UI.ScrollRail(UI.Put(panel,new ScrollViewer {Width=620,Height=99,Content=cityMatches,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
                    HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,CanContentScroll=false},19,151));
                ExplainCity(host.CityReady?"При переключении на планету или часы обновления погоды остановятся.":
                    "Например, введи «Казань». Геолокация Windows не требуется.");
                Btn(body,0,511,152,"Open-Meteo ↗",delegate{Link("https://open-meteo.com/en/terms");},false,cyan,39);
                Btn(body,164,511,138,"GeoNames ↗",delegate{Link("https://www.geonames.org/");},false,cyan,39);
                Paragraph(body,316,506,319,56,"Данные по CC BY 4.0, температура округлена. Бесплатный сервис для некоммерческого использования.",12.7);
            }
        }
    }
}
