using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Orbit {
    partial class Island {
        void SetupHome() {
            Say("Как ты обычно работаешь за компьютером? Предложу настройки и покажу, что поменяется. Скажи «Учусь», «Играю» или «По пунктам». Можно и нажать кнопку.",
                NextChoice("Учусь или работаю",delegate{Profile(0);}),
                NextChoice("Играю или веду эфир",delegate{Profile(1);}),
                NextChoice("Хочу настроить по пунктам",delegate{SettingsList(0);}));
        }
        void SettingsList(int part) {
            switch(part) {
                case 0:
                    Say("Что настроим в первую очередь?",NextChoice("Вид и положение",delegate{SettingsList(1);}),
                        NextChoice("Модель, голос и навыки",delegate{SettingsList(2);}),
                        NextChoice("Windows, приватность и обновления",delegate{SettingsList(3);}));return;
                case 1:
                    Say("Что изменить во внешнем виде? Можешь также попросить «Айлби, не следи за курсором».",
                        Menu("Планета, часы или погода","design"),Menu("Место на экране","position"),Menu("Размер чата и текст","chatSize"),Menu("Масштаб островка","scale"),Menu("Цвет","colour"));return;
                case 2:
                    Say("Выбери, чему меня научить.",NextChoice("Модель для общения",delegate {SuggestModel("");}),
                        NextChoice("Речь на русском",delegate{Request("Настрой голос");}),Menu("Навыки","skills"),Menu("Сохранение чатов","history"));return;
                case 3:
                    Say("Можно попросить «включи при наведении» или «скрой текст сообщений».",
                        Menu("Уведомления","notices"),Menu("Автозапуск","start"),Menu("Обновления","updates"),
                        NextChoice("Защита эфира",ShieldGuide),NextChoice("Другие настройки",delegate{SettingsList(4);}));return;
                case 4:
                    Say("Как островок должен вести себя, пока ты работаешь? Можно также написать «показывай названия треков», «скрывайся в игре» или «закрепи чат».",
                        Menu("Режим работы","lite"),Menu("Появление при наведении","hover"),
                        Menu("Анимации","motion"),Menu("Экран","monitor"),Menu("Полный экран","games"));return;
            }
        }
        Choice Menu(string title,string topic) {return NextChoice(title,delegate{Setting(topic,"");});}
        void Profile(int profile) {
            bool work=profile==0;
            Say((work?"Для работы предлагаю оставить планету справа внизу. Открывать чат будем наведением. Масштаб 85%. Текст уведомлений скрою.":
                "Для эфира оставлю маленькую планету внизу справа. Скрою текст уведомлений, отключу показ треков, громкости и открытие по наведению. Масштаб 85%.\n\nЗахват окна включается отдельно.")+
                "\n\nВыбранная модель и навыки останутся как сейчас. Применить?",
                Pick("Применить",delegate{
                        prefs.Scale=0;prefs.Appearance=0;DockAt(1,true);
                    prefs.Hover=work;prefs.Private=true;ClearNotice();
                    if(!work) {prefs.ShowVolume=prefs.ShowTrack=prefs.HoverTitle=prefs.KeepPaused=false;prefs.MusicLook=3;ClearBanner();}
                    WeatherChanged();Rebuild();
                    if(work) Say("Готово. Чтобы открыть чат, наведи мышь на планету. Ещё что-то поменять?",
                        Menu("Погода вместо часов","weather"),Menu("Цвет","colour"),Menu("Режим работы","lite"));
                    else Say("Готово. Для трансляции отдельно выбери окно. Я покажу, что увидят зрители.",
                        NextChoice("Настроить защиту эфира",ShieldGuide));
                },false,true,true),NextChoice("Изменить по пунктам",delegate {SettingsList(0);}));
        }
        void Changed(string message,bool rebuild=false) {
            if(rebuild) Rebuild();else {Save();MakeOptions();}
            Say(message,NextChoice("Что ещё настроить?",delegate{SettingsList(0);}));
        }
        Choice ChangeButton(string text,Action save,string result,bool rebuild=false,bool canAnswer=true) {
            return Pick(text,delegate{save();Changed(result,rebuild);},false,canAnswer);
        }
        static bool? Desired(string clean) {
            if(Regex.IsMatch(clean,@"\b(отключ\w*|отключи|выключ\w*|убери|убрать|без|не надо|не нужно|не хочу|не показывай|скрой|запрети|не двигай|не следи|не смотри|не моргай|открепи\w*|перестань)\b")) return false;
            if(Regex.IsMatch(clean,@"\b(включи\w*|покаж\w*|показывай\w*|закрепи\w*|активируй|хочу|разреши|верни)\b")) return true;
            return null;
        }
        void Tweak(string feature,string explanation,bool enabled,Action<bool> apply,string clean="") {
            string label=enabled?"Выключить":"Включить";
            string message=feature+(enabled?" включено. ":" выключено. ")+explanation;
            if(Desired(clean)==enabled) {
                Say(message,NextChoice("Другие настройки",delegate{SettingsList(0);}));return;
            }
            Say(message+" "+label+"?",
                Pick(label,delegate {apply(!enabled);Changed(enabled?"Выключил.":"Включил.");},false,true,true),
                Pick("Оставить как есть",delegate {Say("Хорошо, ничего не меняю.");},false,true));
        }
        void Setting(string topic,string clean) {
            switch(topic) {
                case "design":
                    Say("Что показывать, когда чат закрыт? Если часы уже есть на панели задач, можно оставить одну планету.",
                        ChangeButton("Только Айлби",delegate{prefs.Appearance=0;WeatherChanged();},"Готово. Сверни островок, чтобы увидеть планету без часов.",true),
                        NextChoice("Айлби и погода",WeatherGuide),
                        ChangeButton("Часы и плеер",delegate{prefs.Appearance=2;WeatherChanged();},"Вернул часы. Вид во время воспроизведения можно выбрать в разделе «Музыка».",true));
                    break;
                case "weather":WeatherGuide();break;
                case "chatSize":ChatSizeGuide(clean);break;
                case "chatZoom":ChatTextGuide(clean);break;
                case "position":
                    bool left=Regex.IsMatch(clean,"слева|лев");
                    double anchor=left?0:Regex.IsMatch(clean,"справа|прав")?1:.5;
                    if(Regex.IsMatch(clean,"верх|сверху|вверху|снизу|внизу|нижн|вниз")) {
                        bool bottom=Regex.IsMatch(clean,"вниз|нижн|снизу");
                        Say("Переместить островок "+PositionName(anchor,bottom)+"? Весь чат останется в пределах рабочего стола.",
                            PlaceButton(anchor,bottom),Menu("Другое место","position"));
                    } else if(Regex.IsMatch(clean,"центр|посередине")) {
                        Say("Поставить островок в центр рабочего стола? Потом можно перетащить его за шапку чата или планету.",CenterButton(),Menu("Другое место","position"));
                    } else {
                        Say("Потяни за шапку чата, плеера или за саму планету в любую сторону. Запомню новое место. Чтобы отменить движение, нажми Esc до отпускания мыши.",
                            PlaceButton(1,true),CenterButton(),PlaceButton(.5,false),PlaceButton(0,true),
                            NextChoice("Остальные позиции",delegate {Say("Выбери место.",PlaceButton(1,false),PlaceButton(.5,true),PlaceButton(0,false),Menu("Сменить монитор","monitor"));}));
                    }
                    break;
                case "monitor":
                    int count=System.Windows.Forms.Screen.AllScreens.Length;
                    int next=(prefs.Monitor+1)%count;
                    if(count<2) Say("Windows видит один экран. На этом экране можно выбрать положение.",Menu("Выбрать место","position"));
                    else Say("Сейчас я на экране "+(prefs.Monitor+1)+" из "+count+". Переместить?",
                        ChangeButton("На экран "+(next+1),delegate{prefs.Monitor=next;},"Переместил на экран "+(next+1)+".",true));
                    break;
                case "colour":
                    string[] names={"Бирюза","Сирень","Мята","Персик"};
                    Say("Выбери цвет кнопок и подсветки. Сейчас выбран оттенок «"+IslandLook.Palettes[IslandLook.ColorIndex(prefs)]+"».",
                        names.Select((n,i)=>ChangeButton(n,delegate {IslandLook.SetColor(prefs,i);},"Готово. Выбран цвет «"+n+"».",true)).ToArray());
                    break;
                case "scale":
                    var sizes=new[]{"85%","100%","115%"};
                    Say("Сейчас масштаб "+sizes[prefs.Scale]+". Для небольшого экрана подойдёт 85%. Для крупного текста попробуй 115%.",
                        sizes.Select((n,i)=>ChangeButton(n,delegate{prefs.Scale=i;},"Выбран масштаб "+n+".",true)).ToArray());
                    break;
                case "skills":
                    bool learn=prefs.LearnSkills;
                    Say((learn?"Обучение включено. ":"Обучение выключено. ")+
                        "После трёх повторов я запоминаю короткие действия внутри Atleyra. Ты сможешь проверить шаги и удалить навык. Окна других программ в фоне не читаю.",
                        SectionButton("Мои навыки",Section.Skills),
                        ChangeButton(learn?"Приостановить обучение":"Включить обучение",delegate {
                            if(learn && writing!=null) writing.Cancel();
                            Book.BreakChain();prefs.LearnSkills=!learn;
                        },learn?"Приостановил обучение. Готовые навыки остались.":"Теперь запоминаю повторы в Atleyra.",false,false));
                    break;
                case "history":
                    Say(prefs.SaveChats?"История сохраняется в твоём профиле Windows. При выключении удалю сохранённые чаты с диска.":
                        "Сейчас чаты живут до выхода из Atleyra. Могу сохранять их на этом компьютере с защитой профиля Windows.",
                        NextChoice("Показать историю",delegate{ShowHistory(true);}),
                        Pick(prefs.SaveChats?"Выключить сохранение":"Включить сохранение",delegate{
                            bool before=prefs.SaveChats;ToggleChatStorage();
                            if(before!=prefs.SaveChats) Say(before?"Сохранение отключено.":"Сохранение включено.");
                        },true));break;
                case "hover":Tweak("Открытие при наведении","По щелчку чат открывается всегда.",prefs.Hover,v=>prefs.Hover=v,clean);break;
                case "motion":
                    if(Lite) {Say("Для экономии ресурсов Lite показывает статичные экраны.",Menu("Настроить режим","lite"));break;}
                    Tweak("Движение панелей","Учитываю также настройку анимаций Windows.",prefs.Animate,delegate(bool v){prefs.Animate=v;RefreshFaces();},clean);break;
                case "face":
                    if(Lite) {Say("В Lite я остаюсь неподвижным, чтобы беречь ресурсы компьютера.",Menu("Режим работы","lite"));break;}
                    if(!Motion) {
                        if(!prefs.Animate) Say("Сейчас все анимации Atleyra выключены.",Menu("Настроить анимации","motion"));
                        else Say("Сейчас в Windows отключены анимации. Буду оставаться неподвижным.");
                        break;
                    }
                    Tweak("Движение Айлби","Я моргаю и поворачиваюсь за мышью. Координаты курсора не сохраняются.",prefs.AnimateOrbi,delegate(bool v){prefs.AnimateOrbi=v;RefreshFaces();},clean);break;
                case "games":Tweak("Скрытие в играх","Это касается и полноэкранного видео.",prefs.FullScreen,v=>prefs.FullScreen=v,clean);break;
                case "tracks":Tweak("Уведомление о новом треке","Отображает в островке название и исполнителя.",prefs.ShowTrack,v=>prefs.ShowTrack=v,clean);break;
                case "level":Tweak("Оповещение о громкости","Показывает новое значение, когда меняется громкость.",prefs.ShowVolume,v=>prefs.ShowVolume=v,clean);break;
                case "pin":Tweak("Закрепление чата","Закреплённый чат останется открытым при работе в другом окне.",pinned,delegate(bool v){pinned=v;UpdatePin();},clean);break;
                case "greeting":
                    Tweak("Приветствие Айлби","При запуске и после сна могу поздороваться без звука.",prefs.Greeting,v=>prefs.Greeting=v,clean);break;
                case "start": {
                    bool? registration=StartupChoice;
                    if(!registration.HasValue) {
                        Say(Distribution.Preview?"Пробная сборка не меняет автозапуск.":"Проверь автозагрузку в параметрах Windows.",
                            SectionButton("При запуске",Section.Startup));break;
                    }
                    bool enabled=registration.Value;
                    if(Desired(clean)==enabled) {
                        Say(enabled?"Автозапуск уже включён. Если островок не появился, проверь разрешение в Windows.":"Автозапуск уже выключен.",
                            SectionButton("При запуске",Section.Startup));break;
                    }
                    Say(enabled?"Отключить автозапуск при входе в Windows?":"Открывать Атлейру при входе в Windows? Запущусь свёрнутым.",
                        Pick(enabled?"Отключить автозапуск":"Включить автозапуск",delegate{
                            if(!checking && Preferences.SetAutoStart(!enabled)) Changed(enabled?"Автозапуск отключён.":"Автозапуск включён.");
                            else Say("Не удалось изменить автозапуск. Проверь разрешения Windows.");
                        }),Pick("Оставить как есть",delegate {Say("Хорошо, ничего не меняю.");},false,true));break;
                }
                case "notices":
                    bool on=notices.Enabled,hide=prefs.Private;
                    Say((on?"Доступ к новым уведомлениям включён. ":"Получение уведомлений выключено. Для включения понадобится разрешение Windows. ")+
                        (hide?"Содержание скрыто.":"Сейчас показываю текст сообщений."),
                        ChangeButton(hide?"Показывать текст":"Скрыть текст",delegate{prefs.Private=!hide;ClearNotice();},
                            hide?"При включённых уведомлениях будет виден текст.":"Текст сообщений больше не показываю.",false,!hide),
                        Pick(on?"Отключить уведомления":"Запросить доступ",delegate{
                            if(checking) return;
                            if(on) notices.Disable();else notices.Enable(true);
                            Say(on?"Отключил получение уведомлений.":"Проверь запрос Windows. Состояние доступа видно в настройках.",
                                Pick("Проверить настройки",delegate{Switch(Page.Options);},true));
                        }));break;
                case "updates":
                    if(Distribution.Store) {
                        Say("Эту копию обновляет Microsoft Store. Открой библиотеку магазина, чтобы проверить версию.",
                            SectionButton("Обновления",Section.Updates));break;
                    }
                    bool automatic=prefs.AutoUpdates;
                    Say("Сейчас установлена "+ModeLabel+". "+(automatic?"Проверяю новые версии автоматически.":"Автопроверка отключена.")+" Установку всегда запускаешь ты.",
                        Pick("Проверить и показать обновления",delegate{OpenCenter(Section.Updates);CheckUpdate(true);},true),
                        SectionButton("Настроить автозагрузку",Section.Updates),
                        ChangeButton(automatic?"Отключить автопроверку":"Включить автопроверку",delegate{
                            AllowChecks(!automatic);
                        },automatic?"Автопроверка выключена.":"Автопроверка включена.",false,false));
                    break;
                case "lite":
                    if(forcedLite) {Say("Это отдельная сборка Lite. Для больших моделей понадобится обычная версия.",SectionButton("Режим работы",Section.Performance));break;}
                    Say((Lite?"Сейчас активен Lite. ":"Сейчас работает обычный режим. ")+
                        "В Lite оставлю голос, навыки и простые команды. Выключу анимацию и большие модели. В автоматическом режиме сам учту объём памяти и процессор.",
                        PerformanceButton("Автоматически",0),PerformanceButton("Lite",1),PerformanceButton("Обычный режим",2));break;
            }
        }
        static string PositionName(double anchor,bool bottom) {
            return (bottom?"внизу":"вверху")+(anchor==.5?" по центру":anchor>0?" справа":" слева");
        }
        Choice PlaceButton(double anchor,bool bottom) {
            string name=PositionName(anchor,bottom);
            return ChangeButton("Поставить "+name,delegate{DockAt(anchor,bottom);},"Теперь я "+name+".",true);
        }
        Choice PerformanceButton(string title,int value) {
            return Pick(title,delegate{ChoosePerformance(value);Say("Настроил режим. Сейчас работает "+ModeLabel+".");});
        }
    }
}
