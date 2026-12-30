using System;
using System.Windows;
using System.Windows.Controls;

namespace Orbit {
    partial class Island {
        sealed partial class Center {
            void ForecastPage() {
                Heading("Прогноз",null);
                if(!host.CityReady || host.prefs.Appearance!=1) {
                    UI.Put(body,UI.Icon("cloud",60,cyan),150,64);
                    UI.Text(body,"Погода выключена",0,160,360,21,UI.White,true,TextAlignment.Center);
                    Paragraph(body,10,212,340,101,"Выбери город, чтобы получать прогноз от Open-Meteo каждые 30 минут. Геолокация Windows не нужна.",15).TextAlignment=TextAlignment.Center;
                    Btn(body,0,334,360,"Настроить погоду",delegate {Page(Section.Weather);},true,null,45);
                    return;
                }
                UI.Panel(body,0,0,360,111,21,UI.Tone("#112942","#E0ECFF"));
                UI.Text(body,host.prefs.WeatherCity,16,13,323,15.5,UI.White,true).ToolTip=host.prefs.WeatherCity;
                UI.Text(body,host.temperature,15,38,162,40,UI.White,true);
                UI.Text(body,host.sky,146,55,192,17,cyan,true,TextAlignment.Right);
                var list=host.comingDays;
                if(list==null) {
                    string help=host.temperature=="…"?"Получаю прогноз…":host.temperature=="—"?
                        "Нет связи с сервисом. Попробую снова через 10 минут.":"Сейчас доступна только текущая погода.";
                    Paragraph(body,15,184,326,106,help,15,UI.Grey).TextAlignment=TextAlignment.Center;
                } else {
                    UI.Text(body,"Время в городе",8,130,176,13,UI.Grey);
                    UI.Text(body,"Мин.        Макс.",201,130,148,13,UI.Grey,false,TextAlignment.Right);
                    UI.Panel(body,0,157,360,236,18,card);
                    for(int i=0;i<list.time.Length;i++) {
                        int y=170+46*i;
                        var reading=new City.Reading {weather_code=list.weather_code[i],temperature_2m=list.temperature_2m_min[i]};
                        UI.Text(body,list.DateLabel(i),12,y,107,14,UI.White,true);
                        UI.Text(body,reading.Sky,117,y,101,14,UI.Grey);
                        UI.Text(body,reading.Degrees,216,y,54,15,cyan,true,TextAlignment.Right);
                        reading.temperature_2m=list.temperature_2m_max[i];
                        UI.Text(body,reading.Degrees,284,y,59,15,amber,true,TextAlignment.Right);
                        if(i<4) UI.Panel(body,11,y+32,338,1,0,line);
                    }
                }
                Btn(body,0,410,360,"Настройки погоды",delegate {Page(Section.Weather);},false,cyan,43);
                Btn(body,0,464,360,"Open-Meteo ↗  ·  CC BY 4.0  ·  °C",delegate{Link("https://open-meteo.com/en/terms");},false,UI.Grey,39);
            }
        }
        void CheckForecastPage() {
            var before=prefs.Appearance;string city=prefs.WeatherCity,level=temperature,summary=sky;
            var old=comingDays;
            prefs.Appearance=0;ClickSetting("Погода");CheckSettingsPage(Section.Forecast);
            Assert(weatherFetch==null,"No automatic request from a disabled forecast");
            center.HandleKey(System.Windows.Input.Key.Escape);
            prefs.Appearance=1;prefs.WeatherCity="Казань";temperature="−3°";sky="Снег";
            comingDays=new City.Outlook{time=new[]{"2026-12-29","2026-12-30","2026-12-31","2027-01-01","2027-01-02"},
                weather_code=new int?[]{73,45,0,2,77},temperature_2m_min=new double?[]{-8,-14,-16,-11,-7},
                temperature_2m_max=new double?[]{-2,-9,-11,-5,0}};
            Assert(comingDays.Valid,"Valid calendar boundary");
            ClickSetting("Погода");CheckSettingsPage(Section.Forecast);Snapshot("forecast");
            comingDays.time[1]="2026-13-01";Assert(!comingDays.Valid,"Reject invalid forecast");
            comingDays=null;temperature="—";center.UpdateForecast();CheckSettingsPage(Section.Forecast);
            center.HandleKey(System.Windows.Input.Key.Escape);CheckSettingsPage(Section.Tools);
            prefs.Appearance=before;prefs.WeatherCity=city;temperature=level;sky=summary;comingDays=old;
        }
    }
}
