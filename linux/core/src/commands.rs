//! Recognition is separate from execution. Model labels never contribute numeric arguments.
use crate::{mini, skills::Step};
use regex::Regex;
use std::sync::LazyLock;

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum MediaCommand {
    Previous,
    Play,
    Pause,
    Toggle,
    Next,
}

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Widget {
    Player,
    Timer,
    Stopwatch,
    Shelf,
    System,
    Settings,
}

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Command {
    Step(Step),
    TimerPause,
    TimerResume,
    TimerReset,
    Widget(Widget),
    VolumeBy(i8),
    Media(MediaCommand),
    Time,
}

impl Command {
    pub fn description(self) -> String {
        match self {
            Self::Step(s) => return s.label(),
            Self::TimerPause => "Приостановить таймер",
            Self::TimerResume => "Продолжить отсчёт",
            Self::TimerReset => "Сбросить таймер",
            Self::Widget(w) => match w {
                Widget::Player => "Открыть плеер",
                Widget::Timer => "Показать таймер",
                Widget::Stopwatch => "Показать секундомер",
                Widget::Shelf => "Показать полку файлов",
                Widget::System => "Показать загрузку процессора и памяти",
                Widget::Settings => "Настройки островка",
            },
            Self::VolumeBy(n) if n > 0 => "Увеличить громкость на 5%",
            Self::VolumeBy(_) => "Уменьшить громкость на 5%",
            Self::Media(m) => match m {
                MediaCommand::Next => "Следующий трек",
                MediaCommand::Previous => "Предыдущий трек",
                MediaCommand::Play => "Продолжить воспроизведение",
                MediaCommand::Pause => "Приостановить воспроизведение",
                MediaCommand::Toggle => "Воспроизведение или пауза",
            },
            Self::Time => "Текущее время",
        }
        .into()
    }
}
const SMALL: [&str; 20] = [
    "ноль",
    "один",
    "два",
    "три",
    "четыре",
    "пять",
    "шесть",
    "семь",
    "восемь",
    "девять",
    "десять",
    "одиннадцать",
    "двенадцать",
    "тринадцать",
    "четырнадцать",
    "пятнадцать",
    "шестнадцать",
    "семнадцать",
    "восемнадцать",
    "девятнадцать",
];
const TENS: [&str; 8] = [
    "двадцать",
    "тридцать",
    "сорок",
    "пятьдесят",
    "шестьдесят",
    "семьдесят",
    "восемьдесят",
    "девяносто",
];
fn small(word: &str) -> Option<u16> {
    let s = match word {
        "одна" | "одну" => "один",
        "две" => "два",
        w => w,
    };
    SMALL.iter().position(|v| *v == s).map(|v| v as u16)
}
fn number(text: &str) -> Result<Option<u16>, ()> {
    static BAD: LazyLock<Regex> = LazyLock::new(|| {
        Regex::new(r"\b(час\w*|секунд\w*|дн\w*|половин\w*|раз\w*|плюс|минус|тысяч\w*|миллион\w*|\w+сот|двести|триста|четыреста)\b").unwrap()
    });
    if BAD.is_match(text) {
        return Err(());
    }
    let mut parts = text.split_whitespace().peekable();
    let mut value = None;
    while let Some(word) = parts.next() {
        let n = if word.bytes().any(|b| b.is_ascii_digit()) {
            word.parse::<u16>().map_err(|_| ())?
        } else if let Some(n) = small(word) {
            n
        } else if word == "сто" {
            100
        } else if let Some(i) = TENS.iter().position(|v| *v == word) {
            let mut n = (i as u16 + 2) * 10;
            if let Some(unit) = parts
                .peek()
                .and_then(|v| small(v))
                .filter(|n| (1..=9).contains(n))
            {
                parts.next();
                n += unit;
            }
            n
        } else {
            continue;
        };
        if value.replace(n).is_some() {
            return Err(());
        }
    }
    Ok(value)
}
pub fn local(input: &str, neural: bool) -> Option<Command> {
    if mini::ambiguous(input) {
        return None;
    }
    let clean = mini::command(input);
    let s = clean.as_str();
    if s.is_empty() || (neural && (s.split_whitespace().count() > 6 || !clear(s))) {
        return None;
    }
    static UNSAFE: LazyLock<Regex> = LazyLock::new(|| {
        Regex::new(r"\b(выключ\w*|выруб\w*|отключ\w*|перезагру\w*|удал\w*|остан\w*)\b.*\b(компьютер\w*|систем\w*|ноутбук\w*|пк|винд\w*|windows|linux)\b").unwrap()
    });
    if UNSAFE.is_match(s) {
        return None;
    }
    static HALF: LazyLock<Regex> = LazyLock::new(|| {
        Regex::new(r"^(?:(?:поставь|запусти|включи) )?(?:(?:таймер|фокус) )?на полчаса$").unwrap()
    });
    if HALF.is_match(s) {
        return Some(Command::Step(Step::Timer(30)));
    }
    let label = mini::predict(input);
    let timer = s.contains("таймер") || s.contains("отсчет") || s.contains("фокус");
    let volume = s.contains("громк") || s.contains("звук") || s.contains("процент");
    if label == "timer"
        || label == "volume"
        || (timer || volume)
            && (s.bytes().any(|b| b.is_ascii_digit()) || number(s).ok().flatten().is_some())
    {
        let n = number(s).ok()??;
        if (timer || label == "timer" && s.contains("мин")) && !volume && (1..=180).contains(&n)
        {
            return Some(Command::Step(Step::Timer(n)));
        }
        if !timer
            && volume
            && n <= 100
            && (label == "volume" || s.contains("громк") || s.contains("звук"))
        {
            return Some(Command::Step(Step::Volume(n as u8)));
        }
        return None;
    }
    if s.bytes().any(|b| b.is_ascii_digit())
        || (label != "previous" && number(s).ok().flatten().is_some())
    {
        return None;
    }
    use Command::{Media, Time, TimerPause, TimerReset, TimerResume, VolumeBy, Widget};
    Some(match label {
        "timer_page" => Widget(crate::commands::Widget::Timer),
        "timer_pause" if timer => TimerPause,
        "timer_resume" if timer => TimerResume,
        "timer_reset" if timer => TimerReset,
        "watch" => Widget(crate::commands::Widget::Stopwatch),
        "player" => Widget(crate::commands::Widget::Player),
        "stats" => Widget(crate::commands::Widget::System),
        "shelf" => Widget(crate::commands::Widget::Shelf),
        "options" => Widget(crate::commands::Widget::Settings),
        "louder" => VolumeBy(5),
        "quieter" => VolumeBy(-5),
        "mute" | "unmute"
            if volume || s.contains("тишин") || s.contains("динамик") || s.contains("мьют") =>
        {
            Command::Step(crate::skills::Step::Mute(label == "mute"))
        }
        "next" => Media(MediaCommand::Next),
        "previous" => Media(MediaCommand::Previous),
        "play" => Media(MediaCommand::Play),
        "pause" => Media(MediaCommand::Pause),
        "time" => Time,
        _ => return None,
    })
}

fn clear(s: &str) -> bool {
    static VERB: LazyLock<Regex> = LazyLock::new(|| {
        Regex::new(r"^(?:орби )?(?:пожалуйста )?(?:запусти|открой|поставь|поставить|пауза|на паузу|возобнови|приостанови|включи|выключи|убавь|прибавь|выведи|покажи|громкост\w*|секундомер|плеер|таймер|сбрось|фокус|начни|продолжи|останови|переключи|следующ\w* трек|предыдущ\w* трек|тише|громче|настройки|сколько времени|который час|время|без звука|отключи звук)\b").unwrap()
    });
    static TOPIC: LazyLock<Regex> = LazyLock::new(|| {
        Regex::new(r"\b(таймер\w*|минут\w*|полчаса|секундомер\w*|врем\w*|час|фокус|пауз\w*|плеер\w*|трек\w*|музык\w*|тише|громк\w*|звук\w*|настройки|статистик\w*|полк\w*)\b").unwrap()
    });
    VERB.is_match(s) && TOPIC.is_match(s)
}

pub fn can_offer_task(text: &str) -> bool {
    if text.encode_utf16().count() > 900 {
        return false;
    }
    let clean = mini::command(text);
    static OFFER: LazyLock<Regex> = LazyLock::new(|| {
        Regex::new(r"\b(можешь|сможешь|умеешь|поможешь|помоги|помочь|способен|сумеешь|получится)\b")
            .unwrap()
    });
    static ACTION: LazyLock<Regex> = LazyLock::new(|| {
        Regex::new(r"\b(нажать|ввести|заполнить|заполнять|найти в|открыть|перенести|скопировать|вставить|переключить|прокрутить|отправить)\b").unwrap()
    });
    static TARGET: LazyLock<Regex> = LazyLock::new(|| {
        Regex::new(r"\b(в|из|на|окн\w*|программ\w*|приложени\w*|файл\w*|таблиц\w*|документ\w*|данные|поле|форму|кнопк\w*|письм\w*|сообщени\w*)\b").unwrap()
    });
    // Keep the offer scoped to the user's question, including the refusal
    // vocabulary from ChatHandoff.cs. Whole words matter for "мне надо".
    static DECLINE: LazyLock<Regex> = LazyLock::new(|| {
        Regex::new(r"\b(не (?:надо|нужно|хочу|открывай|запускай)|только (?:объясни|расскажи|ответь)|без действий)\b")
            .unwrap()
    });
    OFFER.is_match(&clean)
        && ACTION.is_match(&clean)
        && TARGET.is_match(&clean)
        && !DECLINE.is_match(&clean)
}

pub fn is_task(text: &str) -> bool {
    static TASK: LazyLock<Regex> = LazyLock::new(|| {
        Regex::new(r"^(?:орби )?(?:пожалуйста )?(?:открой|запусти|включи программу|переключись|сверни|разверни|восстанови окно|следующая вкладка|новая вкладка|предыдущая вкладка|отправь|напиши (?:в|через|[^ ]+ (?:в|через))|заполни|перейди в|найди (?:в|на пк)|нажми|вставь|напечатай)\b").unwrap()
    });
    text.chars().count() <= 900 && TASK.is_match(&mini::command(text))
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn valid_numbers() {
        for (phrase, cmd) in [
            ("Поставь таймер на двадцать две минуты", Step::Timer(22)),
            ("фокус на полчаса", Step::Timer(30)),
            ("Громкость 20%", Step::Volume(20)),
            ("таймер на 180 минут", Step::Timer(180)),
            ("Громкость на ноль", Step::Volume(0)),
        ] {
            assert_eq!(local(phrase, false), Some(Command::Step(cmd)), "{phrase}");
        }
    }
    #[test]
    fn no_invented_slot() {
        for phrase in [
            "таймер -10",
            "таймер 2,5",
            "громкость 130",
            "таймер 9 и 8",
            "звук на минус пять",
            "таймер 12 часов",
            "не убавляй звук",
            "выключи компьютер",
            "таймер на сто сорок минут",
            "громкость 4 2 процента",
            "таймер 8:22",
            "таймер 0",
            "поставь таймер на 9999999 минут",
        ] {
            assert_eq!(local(phrase, false), None, "{phrase}");
        }
    }
    #[test]
    fn a_question_is_not_a_command() {
        assert_eq!(local("Можешь открыть окно в программе?", true), None);
        assert!(can_offer_task("Можешь открыть окно в программе?"));
        assert!(can_offer_task(
            "Мне надо заполнить поле в программе, поможешь?"
        ));
        for refusal in [
            "Только объясни",
            "Только расскажи",
            "Только ответь",
            "Не надо",
            "Не нужно",
            "Не хочу",
            "Не открывай",
            "Не запускай",
            "Без действий",
        ] {
            let question = format!("{refusal}, можешь открыть окно в программе?");
            assert!(!can_offer_task(&question), "{question}");
        }
        let question = format!("Можешь открыть окно в программе? {}", "🌍".repeat(440));
        assert!(!can_offer_task(&question));
    }
}
