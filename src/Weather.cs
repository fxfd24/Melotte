using System;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace Orbit {
    // A user-entered place only. No IP location, device coordinates or profile
    // are requested. Subsequent forecasts send rounded city coordinates.
    internal sealed class City {
        public string name {get;set;}
        public string country {get;set;}
        public string admin1 {get;set;}
        public double? latitude {get;set;}
        public double? longitude {get;set;}
        [ScriptIgnore] public string Label {
            get {
                return String.Join(", ",new[]{name,admin1,country}.Where(v=>!String.IsNullOrWhiteSpace(v)).Distinct());
            }
        }
        sealed class Result {public City[] results {get;set;}}
        sealed class Data {
            public Reading current {get;set;}
            public Outlook daily {get;set;}
        }
        internal sealed class Outlook {
            public string[] time {get;set;}
            public int?[] weather_code {get;set;}
            public double?[] temperature_2m_min {get;set;}
            public double?[] temperature_2m_max {get;set;}
            internal bool Valid {
                get {
                    if(time==null || time.Length!=5 || weather_code==null || weather_code.Length!=5 ||
                        temperature_2m_min==null || temperature_2m_min.Length!=5 ||
                        temperature_2m_max==null || temperature_2m_max.Length!=5) return false;
                    DateTime previous=DateTime.MinValue;
                    for(int i=0;i<5;i++) {
                        DateTime date;
                        if(!DateTime.TryParseExact(time[i],"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out date) ||
                            i>0 && date!=previous.AddDays(1) || !(weather_code[i]>=0 && weather_code[i]<=99) ||
                            !(temperature_2m_min[i]>=-100 && temperature_2m_min[i]<=temperature_2m_max[i] && temperature_2m_max[i]<=75)) return false;
                        previous=date;
                    }
                    return true;
                }
            }
            internal string DateLabel(int i) {
                var date=DateTime.ParseExact(time[i],"yyyy-MM-dd",CultureInfo.InvariantCulture);
                return date.ToString("ddd, d MMM",CultureInfo.GetCultureInfo("ru-RU")).TrimEnd('.');
            }
        }
        internal sealed class Reading {
            [ScriptIgnore] internal Outlook Days;
            public double? temperature_2m {get;set;}
            public int? weather_code {get;set;}
            public string Degrees {get{return Math.Round(temperature_2m.Value,MidpointRounding.AwayFromZero).ToString("0",CultureInfo.InvariantCulture)+"°";}}
            public string Sky {
                get {
                    int c=weather_code??-1;
                    if(c==0) return "Ясно";
                    if(c>=1 && c<=3) return "Облачно";
                    if(c==45 || c==48) return "Туман";
                    if(c>=51 && c<=67 || c>=80 && c<=82) return "Дождь";
                    if(c>=71 && c<=77 || c==85 || c==86) return "Снег";
                    if(c>=95 && c<=99) return "Гроза";
                    return "";
                }
            }
        }
        public static bool ValidQuery(string text) {
            return !String.IsNullOrWhiteSpace(text) && Regex.IsMatch(text,@"\A[\p{L}][\p{L}\p{M} .'\-’]{1,61}\z");
        }
        public static bool Coordinates(double? lat,double? lon) {
            return lat>=-90 && lat<=90 && lon>=-180 && lon<=180;
        }
        static readonly HttpClient http=new HttpClient(new HttpClientHandler {AllowAutoRedirect=false,UseCookies=false}) {
            Timeout=TimeSpan.FromSeconds(15),MaxResponseContentBufferSize=64*1024
        };
        static async Task<T> Read<T>(string uri,CancellationToken cancel) {
            using(var req=new HttpRequestMessage(HttpMethod.Get,uri)) {
                req.Headers.UserAgent.ParseAdd("Atleyra/"+ReleaseInfo.Version);
                using(var reply=await http.SendAsync(req,cancel).ConfigureAwait(false)) {
                    reply.EnsureSuccessStatusCode();
                    var body=await reply.Content.ReadAsStringAsync().ConfigureAwait(false);
                    cancel.ThrowIfCancellationRequested();
                    return new JavaScriptSerializer {MaxJsonLength=65536,RecursionLimit=10}.Deserialize<T>(body);
                }
            }
        }
        internal static async Task<City[]> Find(string text,CancellationToken stop) {
            if(!ValidQuery(text)) return new City[0];
            string url="https://geocoding-api.open-meteo.com/v1/search?name="+Uri.EscapeDataString(text)+"&count=5&language=ru&format=json";
            var found=await Read<Result>(url,stop).ConfigureAwait(false);
            if(found==null || found.results==null) return new City[0];
            return found.results.Where(c=>c!=null && Coordinates(c.latitude,c.longitude) && !String.IsNullOrWhiteSpace(c.name) &&
                c.Label.Length<=116 && !c.Label.Any(Char.IsControl)).Take(5).ToArray();
        }
        internal static async Task<Reading> Forecast(double lat,double lon,CancellationToken stop) {
            if(!Coordinates(lat,lon)) throw new InvalidDataException();
            var data=await Read<Data>(String.Format(CultureInfo.InvariantCulture,
                "https://api.open-meteo.com/v1/forecast?latitude={0:F2}&longitude={1:F2}&current=temperature_2m,weather_code"+
                "&daily=weather_code,temperature_2m_max,temperature_2m_min&timezone=auto&forecast_days=5",lat,lon),stop).ConfigureAwait(false);
            if(data==null || data.current==null || !(data.current.temperature_2m>=-100 && data.current.temperature_2m<=75))
                throw new InvalidDataException();
            if(data.daily!=null && data.daily.Valid) data.current.Days=data.daily;
            return data.current;
        }
    }

    partial class Island {
        CancellationTokenSource weatherFetch,cityQuery;
        double nextForecast;
        string temperature="…",sky="",weatherHint="";
        City.Outlook comingDays;
        string WeatherShort {get{return temperature;}}
        bool CityReady {get{return !String.IsNullOrWhiteSpace(prefs.WeatherCity) && City.Coordinates(prefs.Latitude,prefs.Longitude);}}
        void WeatherChanged() {
            if(weatherFetch!=null) weatherFetch.Cancel();
            weatherFetch=null;nextForecast=0;
            temperature="…";sky="";weatherHint="";
            comingDays=null;
            RefreshWeather();
        }
        void ApplyCity(City city) {
            if(city!=null) {
                prefs.WeatherCity=city.Label;
                prefs.Latitude=Math.Round(city.latitude.Value,2);prefs.Longitude=Math.Round(city.longitude.Value,2);
                prefs.Appearance=1;
            } else {
                prefs.WeatherCity="";prefs.Latitude=prefs.Longitude=0;
                if(prefs.Appearance==1) prefs.Appearance=0;
            }
            WeatherChanged();Rebuild();
        }
        async void RefreshWeather() {
            if(checking || prefs.Appearance!=1 || !CityReady || Now<nextForecast || weatherFetch!=null) return;
            var cts=weatherFetch=new CancellationTokenSource(TimeSpan.FromSeconds(17));
            try {
                var current=await City.Forecast(prefs.Latitude,prefs.Longitude,cts.Token);
                if(weatherFetch!=cts || prefs.Appearance!=1 || cts.IsCancellationRequested) return;
                temperature=current.Degrees;sky=current.Sky;
                comingDays=current.Days;
                weatherHint=prefs.WeatherCity+" · "+sky+" "+temperature+"C\n"+DateTime.Now.ToString("HH:mm")+" · Open-Meteo";
                nextForecast=Now+1800;
            } catch(Exception) {
                if(weatherFetch!=cts) return;
                temperature="—";sky="";weatherHint="Нет данных. Попробую снова через 10 минут.";
                comingDays=null;
                nextForecast=Now+600;
            } finally {
                if(weatherFetch==cts) {
                    weatherFetch=null;
                    if(compactText!=null && prefs.Appearance==1) {
                        compactText.Text=WeatherShort;compact.ToolTip=weatherHint;
                        if(center!=null) center.UpdateForecast();
                    }
                }
                cts.Dispose();
            }
        }

        void WeatherGuide() {
            var set=Pick("Указать город",delegate {
                Say("Напиши только город, например «Казань». Перед поиском я ещё раз покажу, что получит Open-Meteo.",
                    SectionButton("Выбрать в настройках",Section.Appearance));
                pendingCity=true;phraseBox.Focus();
            },false,true);
            if(CityReady) {
                Say("Сохранён город "+prefs.WeatherCity+". "+(prefs.Appearance==1?
                    (temperature=="—"?"Сейчас погода недоступна.":weatherHint):"Погода выключена.")+
                    "\n\nКогда погода включена, запрашиваю температуру у Open-Meteo раз в полчаса по координатам города.",
                    prefs.Appearance==1?ChangeButton("Скрыть погоду",delegate{prefs.Appearance=0;WeatherChanged();},"Обновление погоды остановлено.",true):
                    ChangeButton("Показывать погоду",delegate{prefs.Appearance=1;WeatherChanged();},"Погода появится рядом с планетой.",true,false),
                    set,Pick("Забыть город",delegate {ApplyCity(null);Say("Удалил город и остановил запросы погоды.");}));
            } else Say("Могу показывать температуру рядом с планетой. Найду город по названию через Open-Meteo. Потом буду запрашивать погоду раз в 30 минут. Твоё местоположение определять не буду.",
                set,SectionButton("Внешний вид",Section.Appearance));
        }
        void CancelChatCity() {
            if(cityQuery!=null) cityQuery.Cancel();
            cityQuery=null;
        }
        void ChatFindCity(string query) {
            Say("Отправить «"+query+"» сервису Open-Meteo для поиска города?",
                Pick("Найти город",delegate{SearchChatCity(query);}),
                Pick("Изменить город",WeatherGuide,true));
        }
        async void SearchChatCity(string query) {
            if(checking) return;
            int id=turn;
            var cts=cityQuery=new CancellationTokenSource();
            AssistantStatus("Ищу города…");
            try {
                var found=await City.Find(query,cts.Token);
                if(cts.IsCancellationRequested || turn!=id) return;
                if(found.Length==0) {Say("Не нашёл город. Попробуй другое написание.",Pick("Попробовать ещё раз",WeatherGuide,true));return;}
                Say("Для какого города показать прогноз?",found.Take(3).Select(c=>Pick(c.Label,delegate{
                    ApplyCity(c);Say("Включил погоду для города "+c.Label+". Температура появится у планеты. Источник данных — Open-Meteo и GeoNames.",
                        SectionButton("Настройки погоды",Section.Appearance));
                })).ToArray());
            } catch(Exception) {
                if(turn==id && !cts.IsCancellationRequested) Say("Не удалось связаться с Open-Meteo. Проверь интернет.",Pick("Повторить поиск",WeatherGuide,true));
            } finally {
                if(cityQuery==cts) cityQuery=null;
                cts.Dispose();
            }
        }
    }
}
