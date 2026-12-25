namespace Orbit {
    partial class Island {
        sealed partial class Center {
            const string repository="https://github.com/fxfd24/Melotte";
            void AboutPage() {
                Heading("Об Atleyra","© 2026 fxfd24   ·   "+host.ModeLabel+"   ·   Windows x64");
                var top=Card(body,35,147);
                var mascot=UI.Put(top,new Orbi(true),19,21);
                mascot.Set(false,Orbi.Mood.Ready,false);
                UI.Text(top,"Atleyra от Melotte  ·  Помощник Айлби",92,15,526,18,UI.White,true);
                Paragraph(top,92,44,522,53,"Aylbi Mini встроена в приложение. Модели для свободного чата и распознавание речи можно загрузить отдельно.");
                Btn(top,92,96,189,"Сайт и блог",delegate {Link("https://fxfd24.github.io/Melotte/");},true);
                Btn(top,293,96,171,"Проект на GitHub",delegate {Link(repository);});
                var data=Card(body,194,163);
                UI.Text(data,"Приватность",19,15,595,18,UI.White,true);
                Paragraph(data,19,48,600,62,"Чаты остаются на этом ПК. Для управления программами включи «Действия». Чтобы показать окно на стриме, сначала проверь маски. Оригинал окна и весь экран остаются без защиты.");
                Btn(data,19,113,216,"Как защищены данные",delegate {Link(repository+"/blob/main/SECURITY.md");});
                Btn(data,246,113,205,"Сообщить об уязвимости",delegate {Link(repository+"/security/advisories/new");});
                var rights=Card(body,369,187);
                UI.Text(rights,"Компоненты и лицензии",19,15,585,18,UI.White,true);
                Paragraph(rights,19,49,596,82,"У каждой модели свои условия. Их можно открыть в каталоге до загрузки. Локальный чат использует llama.cpp или Ollama, голос — Vosk. Данные погоды предоставляет Open-Meteo, названия городов — GeoNames.");
                Btn(rights,19,135,212,"Условия и источники",delegate {Link(repository+"/blob/main/THIRD_PARTY.md");});
                Btn(rights,244,135,153,"Open-Meteo",delegate {Link("https://open-meteo.com/");});
                Btn(rights,410,135,142,"GeoNames",delegate {Link("https://www.geonames.org/");});
            }
        }
    }
}
