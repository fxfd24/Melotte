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
            TextBlock forecast,degree,timeSample;
            internal void UpdateClock(string time) {
                if(timeSample!=null) timeSample.Text=time;
            }
            Canvas cityMatches;
            string cityDraft="";
            void CancelCitySearch() {
                if(findCity!=null) findCity.Cancel();
                findCity=null;
            }
            internal void UpdateForecast() {
                if(!gone && active==Section.Forecast) {Page(Section.Forecast,false);return;}
                if(gone || forecast==null) return;
                if((active==Section.Appearance || active==Section.Player) && host.prefs.Appearance==1 && degree!=null) {
                    degree.Text=host.WeatherShort;forecast.Text=host.sky;return;
                }
                if(active!=Section.Weather) return;
                forecast.Text=!host.CityReady?"Город не выбран":host.prefs.Appearance==1?
                    host.prefs.WeatherCity+"    "+host.temperature+"   "+host.sky:host.prefs.WeatherCity+"   ·   погода выключена";
                forecast.ToolTip=host.weatherHint;
            }
            void PickLook(int style) {
                if(style==1 && !host.CityReady) {Page(Section.Weather);return;}
                if(style==host.prefs.Appearance) return;
                host.prefs.Appearance=style;
                host.WeatherChanged();host.Rebuild();Page(Section.Appearance,false);
            }
            void Segment(Canvas parent,double x,double y,double w,string name,string[] items,int selected,Action<int> change,bool enabled=true,bool primary=false) {
                UI.Panel(parent,x,y,w,40,15,card);
                double step=(w-6)/items.Length;
                for(int i=0;i<items.Length;i++) {
                    int n=i;
                    var item=UI.Button(parent,x+3+i*step,y+3,step,34,items[i],
                        name+" · "+items[i]+(i==selected?" · выбрано":""),delegate {change(n);},
                        i==selected?(primary?cyan:line):UI.Clear,12);
                    item.Foreground=i==selected?(primary?UI.Dark:cyan):UI.Grey;
                    item.FontSize=step<60?12.4:13.5;
                    item.IsEnabled=enabled;
                }
            }
            void PreviewBackground() {
                var shade=new RadialGradientBrush(Artwork.ColorOf("#28304A"),Artwork.ColorOf("#121622"));
                shade.RadiusX=.63;shade.RadiusY=1.14;shade.Freeze();
                UI.Panel(body,0,0,360,81,19,shade);
            }
            void CompactSample() {
                var p=host.prefs;
                bool weather=p.Appearance==1,clock=p.Appearance==2;
                var preview=UI.Box(body,clock?100:weather?98:153,15,clock?160:weather?164:54,51);
                if(weather || clock) UI.Panel(preview,0,0,preview.Width,51,25,UI.Dark);
                if(weather) {
                    degree=UI.Text(preview,host.WeatherShort,10,3,80,17,UI.White,true,TextAlignment.Center);
                    forecast=UI.Text(preview,host.sky,8,26,87,12.5,UI.Grey,false,TextAlignment.Center);
                    forecast.ToolTip=host.weatherHint;
                } else if(clock) {
                    UI.Put(preview,UI.Icon("pulse",18,cyan),13,16);
                    timeSample=UI.Text(preview,DateTime.Now.ToString("HH:mm"),37,13,57,17,UI.White,true,TextAlignment.Center);
                }
                badge.Look=host.CursorDirection;
                PlaceAvatar(preview,(clock||weather)?preview.Width-62:0,2);
            }
            void AppearancePage() {
                Heading("Внешний вид",null);
                var p=host.prefs;
                PreviewBackground();CompactSample();
                Segment(body,0,99,360,"Вид островка",new[]{"Айлби","Погода","Часы"},p.Appearance,PickLook,true,true);
                UI.Panel(body,0,155,360,169,17,card);
                UI.Text(body,"Цвет",15,173,110,15,UI.White,true);
                for(int i=0;i<4;i++) {
                    int n=i;
                    var color=UI.Button(body,158+i*50,165,36,36,i==IslandLook.ColorIndex(p)?UI.Icon("check",18,UI.Carbon):null,
                        new[]{"Бирюза","Сирень","Мята","Персик"}[i]+(IslandLook.ColorIndex(p)==i?" · выбрано":""),
                        delegate{IslandLook.SetColor(p,n);host.Rebuild();Page(Section.Appearance,false);},UI.Colors[i]);
                    UI.Name(color,"Цвет · "+color.ToolTip);
                }
                UI.Text(body,"Масштаб",15,230,110,15,UI.White,true);
                Segment(body,125,221,222,"Масштаб",new[]{"85%","100%","115%"},p.Scale,
                    delegate(int n){p.Scale=n;host.Rebuild();Page(Section.Appearance,false);});
                UI.Text(body,"Положение",15,283,106,15,UI.White,true);
                host.dockButton=Btn(body,125,276,106,host.DockLabel,delegate{
                    host.DockAt(p.Anchor,p.Floating?false:!p.Bottom);host.Rebuild();Page(Section.Appearance,false);
                });
                UI.Name(host.dockButton,p.Floating?"Вернуть островок к верхнему краю":"Сменить край экрана");
                host.screenButton=Btn(body,238,276,109,"Экран "+(p.Monitor+1),delegate {
                    int count=System.Windows.Forms.Screen.AllScreens.Length;
                    if(count<2) return;
                    p.Monitor=(p.Monitor+1)%count;host.DockAt(.5,p.Bottom);host.Rebuild();Page(Section.Appearance,false);
                });
                UI.Name(host.screenButton,"Следующий экран и центровка");
                host.screenButton.IsEnabled=System.Windows.Forms.Screen.AllScreens.Length>1;
                bool on=host.Motion && p.AnimateOrbi;
                UI.Panel(body,0,335,360,76,17,card);
                UI.Text(body,"Движение Айлби",14,344,222,15,UI.White,true);
                string info=host.Lite?"В Lite анимации отключены":!p.Animate?"Включи анимации в основных настройках":
                    !SystemParameters.ClientAreaAnimation?"Анимации отключены в Windows":"Моргает и следит за курсором";
                UI.Text(body,info,14,378,331,13,UI.Grey);
                var move=Btn(body,230,342,117,on?"Включено":"Выключено",delegate{
                    p.AnimateOrbi=!p.AnimateOrbi;host.Save();host.RefreshFaces();Page(Section.Appearance,false);
                },on,null,33);
                move.IsEnabled=host.Motion;
                UI.Name(move,on?"Выключить движение Айлби":"Включить движение Айлби");
                UI.Panel(body,0,423,360,94,16,card);
                HomeLink(423,Section.Weather,"cloud","Город для погоды",host.CityReady?p.WeatherCity:"Выбрать",false,47);
                HomeLink(470,Section.Studio,"spark","Оформление","Темы и кнопки",true,47);

            }
            void ExplainCity(string message) {
                cityMatches.Children.Clear();cityMatches.Height=143;
                Paragraph(cityMatches,3,9,318,114,message);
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
                    if(cts.IsCancellationRequested || gone || findCity!=cts || active!=Section.Weather) return;
                    if(found.Length==0) {ExplainCity("Не нашёл город. Проверь название или попробуй другой язык.");return;}
                    cityMatches.Children.Clear();
                    int y=0;
                    cityMatches.Height=43*Math.Min(4,found.Length);
                    foreach(var city in found) {
                        string label=city.Label;
                        var b=UI.Button(cityMatches,0,y,320,40,new TextBlock {Text=label,Width=296,Foreground=cyan,TextTrimming=TextTrimming.CharacterEllipsis,FontSize=14},label,delegate {
                            if(!IsVisible) return;
                            cityDraft="";host.ApplyCity(city);ReturnAfterCity();
                        },line,12);
                        UI.Name(b,"Показывать погоду · "+label);
                        y+=43;
                        if(y>=172) break;
                    }
                } catch(Exception) {
                    if(findCity==cts && !cts.IsCancellationRequested) ExplainCity("Не удалось получить ответ от Open-Meteo. Проверь подключение и повтори поиск.");
                } finally {
                    if(findCity==cts) findCity=null;
                    cts.Dispose();
                }
            }
            void ReturnAfterCity() {
                if(trail.Count>0 && trail.Peek()==Section.Appearance) Back();
                else Page(Section.Appearance,false);
            }
            void WeatherPage() {
                CancelCitySearch();
                Heading("Погода",null);
                var panel=UI.Box(body,0,0,360,374);
                UI.Panel(panel,0,0,360,374,18,card);
                forecast=UI.Text(panel,"",15,19,host.CityReady?203:325,14,UI.White,true);
                UpdateForecast();
                if(host.CityReady) Btn(panel,217,10,131,"Забыть город",delegate {
                    host.ApplyCity(null);cityDraft="";Page(Section.Weather,false);
                },false,UI.Grey,36);
                var frame=UI.Panel(panel,12,63,234,43,12,bg);
                frame.BorderBrush=Artwork.Ink("#647189");frame.BorderThickness=new Thickness(1);
                cityBox=new TextBox {Text=cityDraft,FontSize=15.5,Foreground=UI.White,CaretBrush=cyan,BorderThickness=new Thickness(0),
                    Background=UI.Clear,VerticalContentAlignment=VerticalAlignment.Center,MaxLength=62,Padding=new Thickness(11,2,10,3)};
                frame.Child=cityBox;UI.Name(cityBox,"Город для погоды");
                var hint=UI.Text(panel,"Название города",24,74,210,15,UI.Grey);
                UI.Show(hint,cityBox.Text.Length==0);
                cityBox.TextChanged+=delegate{CancelCitySearch();cityDraft=cityBox.Text;UI.Show(hint,cityBox.Text.Length==0);cityMatches.Children.Clear();};
                cityBox.GotKeyboardFocus+=delegate{frame.BorderBrush=cyan;};
                cityBox.LostKeyboardFocus+=delegate{frame.BorderBrush=Artwork.Ink("#647189");};
                cityBox.PreviewKeyDown+=delegate(object o,KeyEventArgs e){if(e.Key==Key.Return) {e.Handled=true;if(!e.IsRepeat) FindCity();}};
                Btn(panel,254,63,94,"Найти",FindCity,true,null,43);
                Paragraph(panel,16,119,330,66,"При поиске Open-Meteo получит название города. Выбери город, чтобы включить погоду. Обновление каждые 30 минут.",13.5);
                cityMatches=UI.Box(null,0,0,323,172);
                UI.ScrollRail(UI.Put(panel,new ScrollViewer {Width=334,Height=171,Content=cityMatches,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
                    HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,CanContentScroll=false},13,192));
                if(host.CityReady && host.prefs.Appearance==1) {
                    Btn(cityMatches,4,4,312,"Прогноз на пять дней",delegate {Page(Section.Forecast);},false,cyan,42);
                    Paragraph(cityMatches,8,60,302,84,"Выбери «Айлби» или «Часы», чтобы отключить обновления погоды.",14);
                } else ExplainCity("Введи город, например Казань. Геолокация не нужна.");
                Btn(body,0,389,174,"Open-Meteo ↗",delegate{Link("https://open-meteo.com/en/terms");},false,cyan,39);
                Btn(body,185,389,175,"GeoNames ↗",delegate{Link("https://www.geonames.org/");},false,cyan,39);
                Paragraph(body,5,446,350,68,"Данные по CC BY 4.0, температура округлена. Бесплатный сервис для некоммерческого использования.",13.1);
            }
        }
    }
}
