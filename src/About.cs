namespace Orbit {
    partial class Island {
        sealed partial class Center {
            const string repository="https://github.com/fxfd24/Melotte";
            void AboutPage() {
                Heading("Об Атлейре",host.ModeLabel+"   ·   Windows x64");
                UI.Panel(body,0,38,360,131,18,card);
                UI.Text(body,"Атлейра от Мелотт",15,50,315,17,UI.White,true);
                Paragraph(body,15,79,328,72,"Айлби Мини уже в островке. Для свободного диалога и голосового ввода можно скачать локальные модели.",14);
                Btn(body,0,182,174,"Сайт и блог ↗",delegate{Link("https://fxfd24.github.io/Melotte/");},true,null,40);
                Btn(body,185,182,175,"GitHub ↗",delegate{Link(repository);},false,null,40);
                UI.Text(body,"Приватность",5,243,340,16,UI.White,true);
                Paragraph(body,5,273,350,68,"Чаты остаются на ПК. Работу в окне разрешаешь ты. Для эфира используй только проверенное окно с масками.",14);
                Btn(body,0,349,173,"Защита данных ↗",delegate{Link(repository+"/blob/main/SECURITY.md");},false,cyan,38);
                Btn(body,183,349,177,"Уязвимости ↗",delegate{Link(repository+"/security/advisories/new");},false,cyan,38);
                Btn(body,0,397,360,"Компоненты и лицензии ↗",delegate{Link(repository+"/blob/main/THIRD_PARTY.md");},false,cyan,38);
                Btn(body,0,445,174,"Open-Meteo ↗",delegate{Link("https://open-meteo.com/");},false,UI.Grey,34);
                Btn(body,185,445,175,"GeoNames ↗",delegate{Link("https://www.geonames.org/");},false,UI.Grey,34);
                UI.Text(body,"© 2026 fxfd24    ·    Мелотт",6,494,348,13,UI.Grey,false,System.Windows.TextAlignment.Center);
            }
        }
    }
}
