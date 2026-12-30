//! Windows Coach/ChatAnswers, with numeric and conversational consent kept separate.
//! Choice indices refer only to this turn. Never pass model or history text to answer().
use crate::{
    Settings, View,
    commands::{self, Command, Widget},
    mini,
    settings::{Cover, Look, Performance},
};
use regex::Regex;
use std::sync::LazyLock;

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Section {
    Models,
    Skills,
    Shield,
    Appearance,
    Player,
    Performance,
    Updates,
    About,
}
impl Section {
    pub const ALL: [Self; 8] = [
        Self::Models,
        Self::Skills,
        Self::Shield,
        Self::Appearance,
        Self::Player,
        Self::Performance,
        Self::Updates,
        Self::About,
    ];
    pub fn title(self) -> &'static str {
        match self {
            Self::Models => "Модели",
            Self::Skills => "Навыки",
            Self::Shield => "Защита эфира",
            Self::Appearance => "Внешний вид",
            Self::Player => "Музыка",
            Self::Performance => "Режим работы",
            Self::Updates => "Обновления",
            Self::About => "Об Atleyra",
        }
    }
}

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Switch {
    Hover,
    Motion,
    Face,
    FullScreen,
    Pin,
    Tracks,
    Volume,
    AutoStart,
    Learn,
    Updates,
    Private,
    Quick,
    KeepPaused,
    HoverTitle,
}
impl Switch {
    fn label(self) -> &'static str {
        match self {
            Self::Hover => "Открытие при наведении",
            Self::Motion => "Движение панелей",
            Self::Face => "Движение Айлби",
            Self::FullScreen => "Скрытие в играх",
            Self::Pin => "Закрепление чата",
            Self::Tracks => "Уведомление о новом треке",
            Self::Volume => "Оповещение о громкости",
            Self::AutoStart => "Запуск при входе в систему",
            Self::Learn => "Обучение",
            Self::Updates => "Автопроверка обновлений",
            Self::Private => "Скрытие текста уведомлений",
            Self::Quick => "Быстрые кнопки плеера",
            Self::KeepPaused => "Плеер на паузе",
            Self::HoverTitle => "Название при наведении",
        }
    }
    pub fn get(self, s: &Settings, env: Environment) -> bool {
        match self {
            Self::Hover => s.hover,
            Self::Motion => s.motion,
            Self::Face => s.face,
            Self::FullScreen => s.fullscreen,
            Self::Pin => env.pinned,
            Self::Tracks => s.music.show_track,
            Self::Volume => s.show_volume,
            Self::AutoStart => env.auto_start,
            Self::Learn => s.learn_skills,
            Self::Updates => s.auto_updates,
            Self::Private => s.private,
            Self::Quick => s.music.quick,
            Self::KeepPaused => s.music.keep_paused,
            Self::HoverTitle => s.music.hover_title,
        }
    }
    pub fn apply(self, s: &mut Settings, to: bool) -> Effect {
        match self {
            Self::Hover => s.hover = to,
            Self::Motion => s.motion = to,
            Self::Face => s.face = to,
            Self::FullScreen => s.fullscreen = to,
            Self::Pin => return Effect::Pin(to),
            Self::Tracks => s.music.show_track = to,
            Self::Volume => s.show_volume = to,
            Self::AutoStart => return Effect::AutoStart(to),
            Self::Learn => s.learn_skills = to,
            Self::Updates => s.auto_updates = to,
            Self::Private => s.private = to,
            Self::Quick => s.music.quick = to,
            Self::KeepPaused => s.music.keep_paused = to,
            Self::HoverTitle => s.music.hover_title = to,
        }
        Effect::None
    }
}

#[derive(Clone, Copy, Debug, PartialEq, Eq, Default)]
pub enum Menu {
    #[default]
    None,
    Welcome,
    Setup,
    Profile(bool),
    Details,
    Appearance,
    Design,
    Position,
    Scale,
    Colour,
    Size,
    Zoom,
    Monitor,
    Toggle(Switch),
    Motion,
    Skills,
    History,
    Music,
    Style,
    Cover,
    Intro,
    Dwell,
    Voice,
    Privacy,
    Updates,
    Lite,
    Weather,
    Notices,
    Creative,
    Example,
    Models,
    About,
}

#[derive(Clone, Copy, Debug, Default)]
pub struct Environment {
    pub pinned: bool,
    pub auto_start: bool,
    pub forced_lite: bool,
    pub lite: bool,
    pub neural: bool,
    pub monitors: usize,
}

#[derive(Clone, Debug, PartialEq, Eq, Default)]
pub enum Effect {
    #[default]
    None,
    Center(Section),
    Widget(Widget),
    Pin(bool),
    AutoStart(bool),
    History,
    SaveChats,
    CheckUpdates,
    ShowVoice,
    CheckSystem,
    ChooseCity,
    Website(&'static str),
    Review(Command),
    SuggestModel,
    ModelReply,
    OfferAction,
}

#[derive(Clone, Debug, PartialEq)]
enum Pick {
    Menu(Menu),
    Tour,
    Effect(Effect),
    Preset(bool),
    Set(Switch, bool),
    View(View),
    Scale(u16),
    Accent(usize),
    Size(usize),
    Zoom(u16),
    Performance(Performance),
    Move(i32, i32),
    NextMonitor,
    Look(Look),
    Cover(Cover),
    Intro(usize),
    Dwell(usize),
    Cancel,
}
#[derive(Clone, Debug)]
pub struct Choice {
    pub label: String,
    pick: Pick,
    yes: bool,
    button_only: bool,
}
impl Choice {
    fn new(label: impl Into<String>, pick: Pick) -> Self {
        Self {
            label: label.into(),
            pick,
            yes: false,
            button_only: false,
        }
    }
    fn button(label: &str, effect: Effect) -> Self {
        Self {
            button_only: true,
            ..Self::new(label, Pick::Effect(effect))
        }
    }
    fn menu(label: &str, menu: Menu) -> Self {
        Self::new(label, Pick::Menu(menu))
    }
    fn matches(&self, s: &str) -> bool {
        if mini::command(&self.label) == s {
            return true;
        }
        match self.pick {
            Pick::Menu(Menu::Profile(true)) => matches!(
                s,
                "учусь"
                    | "работаю"
                    | "для учебы"
                    | "для работы"
                    | "работа"
                    | "учеба"
                    | "я учусь"
                    | "я работаю"
                    | "студент"
                    | "студентка"
                    | "я студент"
                    | "я студентка"
            ),
            Pick::Menu(Menu::Profile(false)) => matches!(
                s,
                "играю" | "я играю" | "веду эфир" | "я стример" | "игры" | "стрим"
            ),
            Pick::Menu(Menu::Details) => matches!(s, "по пунктам" | "подробнее"),
            Pick::View(View::Planet) => matches!(
                s.strip_prefix("оставь ").unwrap_or(s),
                "планету"
                    | "планета"
                    | "планетку"
                    | "планетка"
                    | "только планету"
                    | "только планетку"
                    | "одну планету"
                    | "только орби"
                    | "без часов"
                    | "орби"
            ),
            Pick::View(View::Clock) => matches!(s, "часы" | "с часами" | "верни часы"),
            Pick::Set(_, false) => matches!(s, "выключи" | "отключи" | "выключить" | "выключай"),
            Pick::Set(_, true) => matches!(s, "включи" | "включай" | "включить"),
            Pick::Scale(n) => s == format!("{n} процентов"),
            Pick::Size(0) => matches!(s, "поуже" | "узкий чат" | "маленький"),
            Pick::Size(1) => matches!(s, "обычный чат" | "как было" | "стандартный"),
            Pick::Size(2) => matches!(s, "шире" | "пошире" | "широкий чат" | "большой"),
            Pick::Preset(_) => matches!(s, "так и сделай" | "применяй" | "да примени" | "подходит"),
            _ => false,
        }
    }
}
#[derive(Default, Debug)]
pub struct Answer {
    pub text: String,
    pub effect: Effect,
}
impl From<&str> for Answer {
    fn from(t: &str) -> Self {
        Self {
            text: t.into(),
            ..Default::default()
        }
    }
}
impl From<String> for Answer {
    fn from(text: String) -> Self {
        Self {
            text,
            ..Default::default()
        }
    }
}
impl From<Effect> for Answer {
    fn from(effect: Effect) -> Self {
        Self {
            effect,
            ..Default::default()
        }
    }
}

#[derive(Default)]
pub struct Chat {
    pub settings: Settings,
    pub menu: Menu,
    pub choices: Vec<Choice>,
    pub tour: Option<usize>,
}
impl Chat {
    pub fn clear(&mut self) {
        self.menu = Menu::None;
        self.choices.clear();
        self.interrupt();
    }
    pub fn open(&mut self, system_motion: bool) {
        if !self.settings.met_orbi && self.settings.motion && system_motion {
            self.start_tour();
        }
    }
    pub fn start_tour(&mut self) {
        self.settings.met_orbi = true;
        self.clear();
        self.tour = Some(0);
    }
    pub fn next_step(&mut self) {
        self.tour = self.tour.and_then(|i| (i < 5).then_some(i + 1));
    }
    pub fn interrupt(&mut self) {
        self.tour = None;
    }

    pub fn choose(&mut self, index: usize, env: Environment) -> Answer {
        let Some(choice) = self.choices.get(index).cloned() else {
            return "Этот выбор устарел.".into();
        };
        self.clear();
        let s = &mut self.settings;
        match choice.pick {
            Pick::Menu(m) => return self.show(m, env),
            Pick::Tour => {
                self.start_tour();
                return Answer::default();
            }
            Pick::Effect(e) => return e.into(),
            Pick::Cancel => return "Хорошо, оставим как есть.".into(),
            Pick::Set(k, on) => {
                let effect = k.apply(s, on);
                if effect != Effect::None {
                    return effect.into();
                }
                return format!(
                    "{} {}.",
                    k.label(),
                    if on {
                        "включено"
                    } else {
                        "выключено"
                    }
                )
                .into();
            }
            Pick::Preset(work) => {
                s.preset(work);
                return if work {
                    "Готово. Чтобы открыть чат, наведи мышь на планету. Ещё что-то поменять?"
                } else {
                    "Готово. Для трансляции отдельно выбери окно. Я покажу, что увидят зрители."
                }
                .into();
            }
            Pick::View(View::Weather) => return Effect::ChooseCity.into(),
            Pick::View(v) => {
                s.view = v;
                return if v == View::Planet {
                    "Готово. Сверни островок, чтобы увидеть планету без часов."
                } else {
                    "Вернул часы. Вид во время воспроизведения можно выбрать в разделе «Музыка»."
                }
                .into();
            }
            Pick::Scale(n) => s.layout.scale = n,
            Pick::Accent(n) => s.accent = n,
            Pick::Size(n) => s.layout.format(n),
            Pick::Zoom(n) => s.layout.zoom = n,
            Pick::Performance(p) => {
                if !env.forced_lite {
                    s.performance = p;
                } else {
                    return "Это отдельная сборка Lite.".into();
                }
            }
            Pick::NextMonitor => {
                s.layout.monitor = (s.layout.monitor + 1) % env.monitors.max(1);
                s.layout.dock(0.5, s.layout.y > 0.5);
            }
            Pick::Move(x, y) => {
                s.layout.dock(x as f64 / 2., y == 2);
                if y == 1 {
                    s.layout.floating = true;
                    s.layout.y = 0.5;
                }
            }
            Pick::Look(v) => s.music.look = v,
            Pick::Cover(v) => s.music.cover = v,
            Pick::Intro(n) => {
                s.music.intro = n;
                s.music.show_track = true;
            }
            Pick::Dwell(n) => s.music.dwell = n,
        }
        format!("Готово. Выбран вариант «{}».", choice.label).into()
    }

    pub fn answer(&mut self, input: &str, env: Environment) -> Answer {
        self.interrupt();
        let t = mini::command(input);
        let s = t.as_str();
        if !self.choices.is_empty() {
            if is_no(s) {
                self.clear();
                return "Хорошо, оставим как есть.".into();
            }
            let yes = matches!(
                s,
                "да" | "давай"
                    | "да давай"
                    | "согласен"
                    | "согласна"
                    | "примени"
                    | "подтверждаю"
                    | "хорошо"
                    | "ок"
                    | "ага"
            );
            let index = if yes {
                let mut valid = self
                    .choices
                    .iter()
                    .enumerate()
                    .filter(|(_, c)| c.yes && !c.button_only);
                valid
                    .next()
                    .map(|(i, _)| i)
                    .filter(|_| valid.next().is_none())
            } else {
                self.choices.iter().position(|c| c.matches(s)).or_else(|| {
                    if mini::ambiguous(input) {
                        None
                    } else {
                        slot(s)
                    }
                })
            };
            if let Some(i) = index
                && let Some(c) = self.choices.get(i)
            {
                if c.button_only {
                    return format!("Подтверди этот выбор кнопкой «{}».", c.label).into();
                }
                return self.choose(i, env);
            }
            if yes {
                self.clear();
                return "Уточни вариант. Можно снова попросить показать настройки.".into();
            }
        }
        self.clear();
        if wants_tour(s) {
            self.start_tour();
            return Answer::default();
        }
        if let Some(menu) = classify(input, s, env.neural) {
            return self.show(menu, env);
        }
        if !env.neural && matches!(s, "спасибо" | "благодарю" | "спасибо орби")
        {
            return "Рад помочь!".into();
        }
        if !env.neural
            && (s.contains("тормоз")
                || s.contains("лагает")
                || s.contains("зависает")
                || mini::predict(input) == "lag")
        {
            return Effect::CheckSystem.into();
        }
        if let Some(command) = commands::local(input, env.neural) {
            return Effect::Review(command).into();
        }
        if commands::is_task(input) {
            return Effect::OfferAction.into();
        }
        if env.neural {
            Effect::ModelReply.into()
        } else {
            Effect::SuggestModel.into()
        }
    }
    pub fn show(&mut self, menu: Menu, env: Environment) -> Answer {
        use Choice as C;
        use Menu as M;
        use Pick as P;
        use Section as S;
        self.clear();
        self.menu = menu;
        let s = &self.settings;
        let toggle = |k: Switch| {
            let on = k.get(s, env);
            C::new(
                if on {
                    "Выключить"
                } else {
                    "Включить"
                },
                P::Set(k, !on),
            )
        };
        let open = |title: &str, section| C::new(title, P::Effect(Effect::Center(section)));
        let (text, mut choices): (String, Vec<Choice>) = match menu {
            M::None => return Answer::default(),
            M::Welcome => ("Привет! Я Айлби. Могу настроить островок, проверить нагрузку на ПК и подсказать модель для разговоров. С чего начнём?".into(), vec![C::menu("Настрой всё под меня", M::Setup), C::new("Покажи возможности", P::Tour), open("Подобрать модель", S::Models)]),
            M::Setup => ("Как ты обычно работаешь за компьютером? Предложу настройки и покажу, что поменяется. Скажи «Учусь», «Играю» или «По пунктам». Можно и нажать кнопку.".into(), vec![C::menu("Учусь или работаю", M::Profile(true)), C::menu("Играю или веду эфир", M::Profile(false)), C::menu("Хочу настроить по пунктам", M::Details)]),
            M::Profile(work) => (
                format!(
                    "{}\n\nВыбранная модель и навыки останутся как сейчас. Применить?",
                    if work {
                        "Для работы предлагаю оставить планету справа внизу. Открывать чат будем наведением. Масштаб 85%. Текст уведомлений скрою."
                    } else {
                        "Для эфира оставлю маленькую планету внизу справа. Скрою текст уведомлений, отключу показ треков, громкости и открытие по наведению. Масштаб 85%."
                    }
                ),
                vec![
                    C {
                        yes: true,
                        ..C::new("Применить", P::Preset(work))
                    },
                    C::menu("Изменить по пунктам", M::Details),
                ],
            ),
            M::Details => ("Что настроим в первую очередь?".into(), vec![C::menu("Вид и положение", M::Appearance), open("Модель и голос", S::Models), C::menu("Навыки", M::Skills), C::new("Настройки Atleyra", P::Effect(Effect::Widget(Widget::Settings)))]),
            M::Appearance => ("Что изменить во внешнем виде?".into(), vec![C::menu("Планета, часы или погода", M::Design), C::menu("Место на экране", M::Position), C::menu("Размер чата и текст", M::Size), C::menu("Масштаб островка", M::Scale), C::menu("Цвет", M::Colour)]),
            M::Design => ("Что показывать, когда чат закрыт? Если часы уже есть на панели задач, можно оставить одну планету.".into(), vec![C::new("Только Айлби", P::View(View::Planet)), C::menu("Айлби и погода", M::Weather), C::new("Часы и плеер", P::View(View::Clock))]),
            M::Position => (
                "Потяни за шапку чата, плеера или за саму планету в любую сторону. Чтобы отменить движение, нажми Esc до отпускания мыши.".into(),
                ["Вверху слева", "Вверху по центру", "Вверху справа", "Внизу слева", "Внизу по центру", "Внизу справа", "В центр экрана"]
                    .into_iter()
                    .enumerate()
                    .map(|(i, v)| {
                        C::new(
                            v,
                            if i == 6 {
                                P::Move(1, 1)
                            } else {
                                P::Move(
                                    (i % 3) as i32,
                                    if i < 3 {
                                        0
                                    } else {
                                        2
                                    },
                                )
                            },
                        )
                    })
                    .collect(),
            ),
            M::Monitor => (
                format!("Сейчас я на экране {} из {}.", s.layout.monitor + 1, env.monitors.max(1)),
                if env.monitors > 1 {
                    vec![C::new("Следующий экран", P::NextMonitor)]
                } else {
                    vec![C::menu("Выбрать место", M::Position)]
                },
            ),
            M::Colour => ("Выбери цвет кнопок и подсветки.".into(), ["Бирюза", "Сирень", "Мята", "Персик"].into_iter().enumerate().map(|(i, v)| C::new(v, P::Accent(i))).collect()),
            M::Scale => (format!("Сейчас масштаб {}%. Для небольшого экрана подойдёт 85%. Для крупного текста попробуй 115%.", s.layout.scale), crate::layout::SCALES.into_iter().map(|n| C::new(format!("{n}%"), P::Scale(n))).collect()),
            M::Size => (format!("Сейчас окно {} × {}. Потяни за угол с тремя точками для точной настройки или выбери готовый размер в меню «…».", s.layout.width, s.layout.height), vec![C::new("Узкий", P::Size(0)), C::new("Обычный", P::Size(1)), C::new("Широкий", P::Size(2)), C::menu("Размер текста", M::Zoom)]),
            M::Zoom => (format!("Текст чата сейчас {}%. Меняй его с Ctrl и колесом мыши. Ctrl + 0 вернёт 100%.", s.layout.zoom), (80..=160).step_by(10).map(|n| C::new(format!("{n}%"), P::Zoom(n))).collect()),
            M::Motion | M::Toggle(Switch::Face) if env.lite => ("В Lite я остаюсь неподвижным, чтобы беречь ресурсы компьютера.".into(), vec![open("Режим работы", S::Performance)]),
            M::Motion => ("Движение панелей. Учитываю также настройку анимаций GNOME.".into(), vec![toggle(Switch::Motion)]),
            M::Toggle(k) => (
                format!(
                    "{} сейчас {}.",
                    k.label(),
                    if k.get(s, env) {
                        "включено"
                    } else {
                        "выключено"
                    }
                ),
                vec![toggle(k)],
            ),
            M::Skills => (
                format!(
                    "Обучение {}. После трёх повторов я запоминаю короткие действия внутри Atleyra. Ты сможешь проверить шаги и удалить навык.",
                    if s.learn_skills {
                        "включено"
                    } else {
                        "выключено"
                    }
                ),
                vec![
                    open("Мои навыки", S::Skills),
                    C::new(
                        if s.learn_skills {
                            "Приостановить обучение"
                        } else {
                            "Включить обучение"
                        },
                        P::Set(Switch::Learn, !s.learn_skills),
                    ),
                ],
            ),
            M::History => (
                (if s.save_chats {
                    "При выключении удалю сохранённые чаты с диска."
                } else {
                    "Сейчас чаты живут до выхода из Atleyra. Можно сохранять до 24 разговоров по 80 сообщений с защитой профиля Linux."
                })
                .into(),
                vec![
                    C::new("Показать историю", P::Effect(Effect::History)),
                    C::button(
                        if s.save_chats {
                            "Выключить сохранение"
                        } else {
                            "Включить сохранение"
                        },
                        Effect::SaveChats,
                    ),
                ],
            ),
            M::Music => ("Что изменить в музыкальном островке?".into(), vec![C::menu("Вид музыки", M::Style), C::menu("Внутри круга", M::Cover), C::menu("Название трека", M::Intro), C::menu("Задержка", M::Dwell), open("Все настройки музыки", S::Player)]),
            M::Style => ("Выбери вид свёрнутого плеера.".into(), [("Круг", Look::Circle), ("Волна", Look::Wave), ("Строка", Look::Line), ("Обычный вид", Look::Normal)].map(|(t, v)| C::new(t, P::Look(v))).to_vec()),
            M::Cover => ("Что показывать внутри круга?".into(), [("Обложка", Cover::Art), ("Винил", Cover::Vinyl), ("Айлби", Cover::Aylbi)].map(|(t, v)| C::new(t, P::Cover(v))).to_vec()),
            M::Intro => ("Сколько времени показывать название нового трека?".into(), vec![C::new("2 с", P::Intro(0)), C::new("4 с", P::Intro(1)), C::new("6 с", P::Intro(2)), C::new("Не показывать", P::Set(Switch::Tracks, false))]),
            M::Dwell => ("Сколько удерживать указатель на обложке для открытия плеера?".into(), ["0,5 с", "0,9 с", "1,5 с", "По клику"].into_iter().enumerate().map(|(i, v)| C::new(v, P::Dwell(i))).collect()),
            M::Voice => ("Диктовка распознаёт русскую речь на этом ПК. Запись включается только по нажатию, до 12 секунд.".into(), vec![C::button("Настроить голос", Effect::ShowVoice)]),
            M::Privacy => ("Сначала проверь маски на примере. Для OBS выбирай только окно «Orbit — Эфир». Исходное окно и монитор не защищены.".into(), vec![open("Защита эфира", S::Shield)]),
            M::Updates => (
                "Установку всегда запускаешь ты. Для проверки версий Atleyra обращается к GitHub.".into(),
                vec![
                    C::button("Проверить обновления", Effect::CheckUpdates),
                    C {
                        button_only: true,
                        ..C::new(
                            if s.auto_updates {
                                "Отключить автопроверку"
                            } else {
                                "Включить автопроверку"
                            },
                            P::Set(Switch::Updates, !s.auto_updates),
                        )
                    },
                ],
            ),
            M::Lite if env.forced_lite => ("Это отдельная сборка Lite. Для больших моделей понадобится обычная версия.".into(), vec![open("Режим работы", S::Performance)]),
            M::Lite => ("В Lite остаются голос, навыки и простые команды. Анимации и большие модели выключаются.".into(), [("Автоматически", Performance::Auto), ("Lite", Performance::Lite), ("Обычный режим", Performance::Full)].map(|(t, v)| C::new(t, P::Performance(v))).to_vec()),
            M::Weather => ("При поиске Open-Meteo получит название города. Выбери результат, чтобы обновлять погоду раз в 30 минут. Чтобы остановить обновления, верни часы или планету.".into(), vec![C::new("Выбрать город", P::Effect(Effect::ChooseCity)), C::menu("Вид островка", M::Design)]),
            M::Notices => ("Уведомления других программ по умолчанию выключены. Видимость текста настраивается отдельно.".into(), vec![C::new("Проверить настройки", P::Effect(Effect::Widget(Widget::Settings)))]),
            M::Creative => ("Для 3D попробуй Blender. В Linux он работает локально. Baku для Windows помогает собрать сцену в Blender по заданию. Могу показать пример.".into(), vec![C::button("Blender для Linux ↗", Effect::Website("https://www.blender.org/download/")), C::button("Baku для Windows ↗", Effect::Website("https://anoma.ly/baku/")), C::menu("Пример задания", M::Example)]),
            M::Example => ("Попробуй так. «Сделай настольный светильник в форме Сатурна. Радиус шара 9 см, под ним устойчивая подставка. Покажи вид сбоку».".into(), vec![]),
            M::Models => ("Для длинных задач и общения нужна локальная модель. Перед загрузкой покажу её размер.".into(), vec![open("Все модели", S::Models)]),
            M::About => ("Atleyra выпускает fxfd24. Сведения о компонентах и условиях моделей собраны в разделе «Об Atleyra».".into(), vec![open("Об Atleyra", S::About)]),
        };
        if !choices.is_empty() {
            choices.push(C::new("Оставить как есть", P::Cancel));
        }
        self.choices = choices;
        text.into()
    }
}

pub fn is_no(s: &str) -> bool {
    matches!(
        s,
        "нет"
            | "отмена"
            | "отмени"
            | "не надо"
            | "потом"
            | "хватит"
            | "отбой"
            | "не сейчас"
            | "оставь как есть"
            | "не меняй"
    )
}
fn slot(text: &str) -> Option<usize> {
    let s = text
        .strip_prefix("вариант ")
        .or_else(|| text.strip_prefix("пункт "))
        .unwrap_or(text);
    match s {
        "первый" | "первую" => Some(0),
        "второй" | "вторую" => Some(1),
        "третий" | "третью" => Some(2),
        "четвертый" => Some(3),
        "пятый" => Some(4),
        _ => s.parse::<usize>().ok()?.checked_sub(1),
    }
}
fn wants_tour(s: &str) -> bool {
    static TOUR: LazyLock<Regex> = LazyLock::new(|| {
        Regex::new(concat!(r"^(?:орби )?(?:пожалуйста )?(?:(?:покажи|расскажи) (?:мне )?(?:что (?:ты )?умеешь|возможности(?: орби| orbit| приложения)?)|", r"(?:(?:включи|покажи|запусти|открой|начни|повтори|проведи|хочу посмотреть) (?:мне )?)?(?:обзор|демо|экскурсию|знакомство)(?: приложения| орби| orbit| по (?:чату|приложению|орби|orbit)| с орби)?|", r"(?:покажи|открой|запусти|повтори) (?:обучение|подсказки (?:орби|orbit)))(?: пожалуйста)?$")).unwrap()
    });
    s.chars().count() <= 100 && TOUR.is_match(s)
}
fn classify(input: &str, s: &str, neural: bool) -> Option<Menu> {
    use Menu::*;
    use Switch as S;
    if s.is_empty() || input.encode_utf16().count() > 170 {
        return std::option::Option::None;
    }
    if neural
        && (commands::can_offer_task(input)
            || input.contains('?')
            || s.split_whitespace().count() > 6
            || s.starts_with("как ")
            || s.starts_with("почему "))
    {
        return std::option::Option::None;
    }
    if !neural
        && matches!(
            s,
            "привет"
                | "здравствуй"
                | "приветик"
                | "помоги"
                | "помощь"
                | "что умеешь"
                | "как начать"
                | "привет орби"
                | "орби привет"
                | "здравствуйте"
        )
    {
        return Some(Welcome);
    }
    if s.split_whitespace().any(|w| {
        matches!(
            w,
            "пиши"
                | "напиши"
                | "составь"
                | "переведи"
                | "сочини"
                | "прочитай"
                | "отправь"
                | "перешли"
        )
    }) {
        return std::option::Option::None;
    }
    let any = |words: &[&str]| words.iter().any(|p| s.contains(p));
    if neural
        && !any(&[
            "орби",
            "orbit",
            "остров",
            "чат",
            "планет",
            "навык",
            "обзор",
            "настрой",
            "масштаб",
            "анимаци",
            "автозапуск",
            "история",
            "модели",
            "плеер",
            "лайт",
            "lite",
        ])
    {
        return std::option::Option::None;
    }
    if any(&["об orbit", "об орби", "лицензи", "авторские права"]) {
        return Some(About);
    }
    if any(&["3d", "3д", "3 д", "блендер", "blender", "baku", "трехмерн"]) {
        return Some(Creative);
    }
    if any(&["стрим", "эфир", "трансляци", "защит", "obs"]) {
        return Some(Privacy);
    }
    if any(&["погод", "температур на улице"]) {
        return Some(Weather);
    }
    if any(&["винил", "обложк", "внутри круж"]) {
        return Some(Cover);
    }
    if any(&["плеер", "музык", "трек", "песн"])
        && any(&[
            "наведен",
            "стиль",
            "показыв",
            "назван",
            "удерж",
            "вид ",
            "настро",
            "дизайн",
            "круг",
            "при пауз",
            "после пауз",
        ])
    {
        return Some(Music);
    }
    if any(&["голос", "микрофон", "диктовк"]) {
        return Some(Voice);
    }
    if any(&[
        "шрифт",
        "размер текста",
        "крупнее текст",
        "увеличь текст",
        "уменьши текст",
        "масштаб текста",
    ]) {
        return Some(Zoom);
    }
    if any(&["чат", "диалог", "переписк"])
        && any(&[
            "размер",
            "больше",
            "меньше",
            "шир",
            "узк",
            "увелич",
            "уменьш",
            "масштаб",
        ])
    {
        return Some(Size);
    }
    if any(&["моргай", "моргани", "движение орби", "глаз", "следи за"])
    {
        return Some(Toggle(S::Face));
    }
    if any(&[
        "внизу",
        "вверху",
        "сверху",
        "снизу",
        "справа",
        "слева",
        "перемест",
        "положение",
        "в центр",
        "угол экрана",
    ]) {
        return Some(Position);
    }
    if any(&["монитор", "другой экран", "экран 2"]) && !s.contains("мониторинг")
    {
        return Some(Monitor);
    }
    if any(&["цвет", "бирюз", "сирень", "акцент"]) {
        return Some(Colour);
    }
    if any(&["масштаб", "уменьши остров", "увеличь остров"]) {
        return Some(Scale);
    }
    if any(&["автозапуск", "при входе", "при старте"]) {
        return Some(Toggle(S::AutoStart));
    }
    if any(&["наведен", "наводишь мыш"]) {
        return Some(Toggle(S::Hover));
    }
    if any(&["полноэкран", "в игре", "в играх"]) {
        return Some(Toggle(S::FullScreen));
    }
    if any(&["анимаци", "движение панелей"]) {
        return Some(Motion);
    }
    if any(&["громкост", "звук"]) && any(&["индикатор", "показыв", "баннер", "уведомлен"])
    {
        return Some(Toggle(S::Volume));
    }
    if any(&["уведомлен", "текст сообщен"]) {
        return Some(Notices);
    }
    if any(&["истори", "сохраняй чаты", "сохранение чатов"]) {
        return Some(History);
    }
    if any(&["навык", "обучени", "повторах"]) {
        return Some(Skills);
    }
    if any(&["обновлени", "обнови орби", "обнови orbit", "новая версия"])
    {
        return Some(Updates);
    }
    if any(&["закреп", "откреп", "поверх окон"]) {
        return Some(Toggle(S::Pin));
    }
    if any(&[
        "lite",
        "лайт",
        "слабый пк",
        "режим работы",
        "режим производительности",
    ]) {
        return Some(Lite);
    }
    if any(&[
        "выбор модел",
        "нейросет",
        "модели",
        "модель выбрать",
        "каталог",
        "подбери модель",
        "подключи модель",
        "хочу общаться",
    ]) {
        return Some(Models);
    }
    if any(&[
        "настрой ",
        "настроить",
        "под меня",
        "помоги начать",
        "первый раз",
    ]) {
        return Some(Setup);
    }
    if mini::ambiguous(input) && s != "часы и плеер" {
        return std::option::Option::None;
    }
    if !s.bytes().any(|b| b.is_ascii_digit())
        && any(&[
            "планет",
            "часы",
            "без часов",
            "внешний вид",
            "свернутый вид",
            "только орби",
            "убери время",
        ])
    {
        return Some(Design);
    }
    if neural
        || s.split_whitespace().count() > 6
        || input.contains('?')
        || s.bytes().any(|b| b.is_ascii_digit())
    {
        return std::option::Option::None;
    }
    match mini::predict(input) {
        "setup" => Some(Setup),
        "design" => Some(Design),
        "privacy" => Some(Privacy),
        "weather" => Some(Weather),
        "creative" => Some(Creative),
        "voice" => Some(Voice),
        "skills" => Some(Skills),
        "updates" => Some(Updates),
        "models" => Some(Models),
        _ => std::option::Option::None,
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn no_change_before_confirmation() {
        let mut c = Chat::default();
        for input in ["Настрой всё под меня", "Я учусь", "Нет"] {
            c.answer(input, Environment::default());
        }
        assert_eq!(c.settings, Settings::default());
        for input in ["Настрой всё под меня", "Я учусь", "Да"] {
            c.answer(input, Environment::default());
        }
        assert!(c.settings.hover && c.settings.private);
        assert_eq!(c.settings.layout.x, 1.);
        assert_eq!(c.settings.layout.y, 1.);
        assert!(!c.settings.layout.floating);
    }
    #[test]
    fn chat_is_not_an_authority() {
        let mut c = Chat::default();
        let env = Environment {
            neural: true,
            ..Default::default()
        };
        for input in [
            "Да",
            "Расскажи о сыре",
            "Можешь заполнить документ в программе?",
            "Как мне написать историю про планету?",
        ] {
            assert_eq!(c.answer(input, env).effect, Effect::ModelReply);
        }
        assert!(!c.settings.save_chats);
        c.answer("История", env);
        assert_ne!(
            c.answer("Включить сохранение", env).effect,
            Effect::SaveChats
        );
        assert_ne!(c.answer("да", env).effect, Effect::SaveChats);
        assert_eq!(
            c.answer("Открой программу", env).effect,
            Effect::OfferAction
        );
    }
}
