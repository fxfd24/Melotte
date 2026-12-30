//! User-supplied spans and explicit actions. No text from an application or
//! model can fill the payload or alter a recipient in an exact message request.
use regex::Regex;
use std::sync::LazyLock;
macro_rules! re {
    ($name:ident,$expr:expr) => {
        static $name: LazyLock<Regex> = LazyLock::new(|| Regex::new($expr).unwrap());
    };
}
re!(
    QUOTES,
    r#"«([^«»\r\n]+)»|“([^“”\r\n]+)”|"([^"\r\n]+)"|„([^„“\r\n]+)“"#
);
re!(
    SYMBOLS,
    r"(?:[\u2300-\u23ff\u25a0-\u27bf\u2b00-\u2bff\u{1f000}-\u{1f6ff}\u{1f900}-\u{1faff}][\ufe0e\ufe0f]?)(?: ?[\u2300-\u23ff\u25a0-\u27bf\u2b00-\u2bff\u{1f000}-\u{1f6ff}\u{1f900}-\u{1faff}][\ufe0e\ufe0f]?)*"
);
re!(
    NEGATIVE,
    r"(?i)\b(не|без|нельзя|только обсудить|отмена|кроме|никогда|отмени|или|потом|но|not|never|except|don't|or)\b"
);
re!(
    UNSAFE_NAME,
    r"(?i)\b(удали\w*|оплат\w*|купить|разреш\w*|запуск\w*|запусти\w*|установ\w*|скача\w*|перевод\w*|отправ\w*|delete|pay|buy|allow|install|run|send|submit)\b"
);
re!(
    RESERVED,
    r"(?i)^(мне|ему|ей|им|ее|его|это|их|чат[еа]?|сообщение|текст|эмодзи|смайл(?:ик)?|пожалуйста|для|через|всем|группу|никому|контакту|пользователю|chat|message|him|her|it|them|me|everyone)$"
);
re!(
    NAME,
    r"^[\p{L}\d][\p{L}\d._-]*(?: [\p{L}\d][\p{L}\d._-]*){0,5}$"
);
re!(
    SEND,
    r"(?i)\b(отправ(?:ь|ить|ляй|ьте)|перешли|пошли|выслать|вышли|send|submit)\b"
);
re!(
    PROGRAM,
    r"(?i)(?:^|\s)(?:в|через|in|via|on)\s+(?:приложении\s+)?([\p{L}\d][\p{L}\d._-]{0,49}(?:\s+desktop)?),?"
);
re!(
    OPEN,
    r"(?i)^(?:открой|open)\s+([\p{L}\d][\p{L}\d._-]{0,49})(?:\s+desktop)?\s+(?:и|and)\s+"
);
re!(
    PREFIX,
    r"(?i)^(?:(?:орби|orbi|айлби|aylbi),?\s+)?(?:пожалуйста,?\s+)?(?:только\s+)?"
);
re!(CONTROL, r"[\p{Cc}\p{Cf}\u2028\u2029]");
pub fn safe(s: &str, n: usize) -> bool {
    !s.trim().is_empty() && s.chars().count() <= n && !CONTROL.is_match(s)
}
pub fn wants_send(s: &str) -> bool {
    SEND.is_match(&QUOTES.replace_all(s, " "))
}
pub fn negative(s: &str) -> bool {
    NEGATIVE.is_match(&QUOTES.replace_all(s, " "))
}
pub fn sensitive(s: &str) -> bool {
    static PRIVATE: LazyLock<Regex> = LazyLock::new(|| {
        Regex::new(r"(?i)\b(password|passphrase|pin|otp|api[ _-]?key|token|keychain|secret|authentication|card|iban|cvv|cvc|billing|recovery|seed|парол\w*|пин.?код\w*|кошел[её]к|данные карт\w*|плат[её]ж\w*|снилс|паспорт\w*|токен\w*|секрет\w*|код подтверждения|банк\w*)\b").unwrap()
    });
    PRIVATE.is_match(s)
}
pub fn safe_name(s: &str) -> bool {
    (2..=60).contains(&s.chars().count())
        && NAME.is_match(s)
        && !UNSAFE_NAME.is_match(s)
        && !NEGATIVE.is_match(s)
}
pub fn same(a: &str, b: &str) -> bool {
    !a.is_empty() && a.to_lowercase() == b.to_lowercase()
}
pub fn quoted(text: &str) -> Vec<&str> {
    QUOTES
        .captures_iter(text)
        .filter_map(|c| c.iter().skip(1).flatten().next().map(|m| m.as_str()))
        .collect()
}
#[derive(Clone, Debug, PartialEq, Eq)]
pub struct Message {
    pub recipient: String,
    pub payload: String,
    pub send: bool,
    pub program: String,
}
static FORMS: LazyLock<[Regex; 4]> = LazyLock::new(|| {
    let who = r"(?<who>\x02|[\p{L}\d][\p{L}\d._-]{0,49})";
    let address = r"(?:(?:в\s+)?(?:чат[еа]?|переписк[уе])(?:\s+с)?|контакту|для|пользователю|(?:in\s+)?chat(?:\s+with)?|to)\s+";
    let action = r"(?:отправь(?:те)?|отправить|отправляй|пошли|вышли|напиши(?:те)?|написать|введи|send|write)\s+";
    let message = r"(?:(?:сообщение|текст|эмодзи|смайл(?:ик)?|message)\s*[:—-]?\s*)?\x01";
    [
        format!(r"{action}{message}\s+{address}{who}"),
        format!(r"{action}{message}\s+{who}"),
        format!(r"{action}(?:{address})?{who}(?:\s*[:,—]\s*|\s+){message}"),
        format!(
            r"(?:(?:открой|open)\s+)?{address}{who}(?:,\s*|\s+(?:(?:и|and)\s+)?)({action}){message}"
        ),
    ]
    .map(|s| Regex::new(&format!(r"(?i)\A{s}\s*[.!]?\z")).unwrap())
});
impl Message {
    pub fn parse(goal: &str) -> Option<Self> {
        if !safe(goal, 900) || negative(goal) {
            return None;
        }
        let quotes = QUOTES.find_iter(goal).collect::<Vec<_>>();
        if quotes.len() > 2 {
            return None;
        }
        let syntax = QUOTES.replace_all(goal, " ");
        let mut result = None;
        let candidates = quotes.iter().copied().map(|m| (m, true)).chain(
            SYMBOLS
                .find_iter(goal)
                .filter(|m| !quotes.iter().any(|q| q.range().contains(&m.start())))
                .map(|m| (m, false)),
        );
        for (span, is_quote) in candidates {
            let value = if is_quote {
                quoted(span.as_str()).first().copied()?
            } else {
                span.as_str()
            };
            if value.trim() != value || value.is_empty() {
                continue;
            }
            let mut mask = goal.to_owned();
            mask.replace_range(span.range(), "\x01");
            let names = quoted(&mask);
            if names.len() > 1 {
                continue;
            }
            let joined = QUOTES.replace_all(&mask, "\x02");
            let mut form = PREFIX.replace(joined.trim(), "").to_string();
            let mut program = String::new();
            if let Some(c) = OPEN.captures(&form) {
                program = c[1].to_owned();
                form = form[c.get(0)?.end()..].to_string();
            }
            let programs = PROGRAM
                .captures_iter(&form)
                .filter(|c| {
                    !matches!(
                        c[1].to_lowercase().as_str(),
                        "чат" | "чате" | "чата" | "переписку" | "переписке" | "chat"
                    )
                })
                .map(|c| (c.get(0).unwrap().range(), c[1].to_string()))
                .collect::<Vec<_>>();
            if programs.len() + usize::from(!program.is_empty()) > 1 {
                continue;
            }
            if let Some((range, app)) = programs.first() {
                program = app.clone();
                form.replace_range(range.clone(), " ");
            }
            for (i, re) in FORMS.iter().enumerate() {
                if i == 1 && is_quote {
                    continue;
                }
                let Some(c) = re.captures(form.trim()) else {
                    continue;
                };
                let person = if &c["who"] == "\x02" {
                    names.first().copied()?
                } else {
                    &c["who"]
                };
                if !safe_name(person) || names.is_empty() && RESERVED.is_match(person) {
                    continue;
                }
                if result.is_some() {
                    return None;
                }
                result = Some(Self {
                    recipient: person.into(),
                    payload: value.into(),
                    send: SEND.is_match(&syntax),
                    program: program.clone(),
                });
            }
        }
        result
    }
    pub fn destination(&self, title: &str, app: &str) -> bool {
        if same(title.trim(), &self.recipient) {
            return true;
        }
        for sep in [" @ ", " | ", " — ", " – ", " - "] {
            if let Some((name, program)) = title.trim().split_once(sep) {
                return same(name, &self.recipient)
                    && (sep == " @ " && !program.is_empty() || same(program, app));
            }
        }
        false
    }
}

#[derive(Clone, Debug, PartialEq, Eq)]
pub enum Shortcut {
    Open(String),
    Switch(String),
    Search(String),
    Type(String),
    Minimize,
    Maximize,
    Restore,
    NewTab,
    NextTab,
    PreviousTab,
    Back,
    Forward,
}
impl Shortcut {
    pub fn parse(request: &str) -> Option<Self> {
        if !safe(request, 900) {
            return None;
        }
        let request = request.trim();
        let lower = request.to_lowercase().replace('ё', "е");
        let text = lower.trim_end_matches(['.', '!']).trim();
        if NEGATIVE.is_match(&QUOTES.replace_all(text, " ")) {
            return None;
        }
        Some(match text {
            "сверни" | "сверни окно" | "свернуть окно" | "сверни текущее окно" => {
                Self::Minimize
            }
            "разверни"
            | "разверни текущее окно"
            | "разверни окно"
            | "развернуть окно"
            | "разверни на весь экран" => Self::Maximize,
            "восстанови размер окна" | "восстанови окно" | "верни размер окна" => {
                Self::Restore
            }
            "новая вкладка" | "новую вкладку" | "открой новую вкладку" | "создай вкладку" => {
                Self::NewTab
            }
            "следующая вкладка" | "следующую вкладку" | "переключись на следующую вкладку" => {
                Self::NextTab
            }
            "предыдущая вкладка" | "предыдущую вкладку" | "переключись на предыдущую вкладку" => {
                Self::PreviousTab
            }
            "назад" | "назад в браузере" | "вернись назад" => {
                Self::Back
            }
            "вперед" | "вперед в браузере" => Self::Forward,
            _ => {
                for (prefixes, kind) in [
                    (
                        &[
                            "напечатай текст",
                            "напечатай",
                            "введи текст",
                            "введи",
                            "вставь текст",
                        ][..],
                        0,
                    ),
                    (
                        &[
                            "найди в интернете",
                            "поищи в интернете",
                            "найди в гугле",
                            "поиск в интернете",
                            "загугли",
                            "найди в сети",
                        ],
                        1,
                    ),
                    (
                        &[
                            "переключись на",
                            "переключись в",
                            "перейди в",
                            "покажи окно",
                        ],
                        2,
                    ),
                    (
                        &[
                            "открой приложение",
                            "запусти приложение",
                            "открой",
                            "запусти",
                        ],
                        3,
                    ),
                ] {
                    for prefix in prefixes {
                        if !lower.starts_with(&format!("{prefix} ")) {
                            continue;
                        }
                        let value = request.get(prefix.len()..)?.trim();
                        let value = if let Some(span) = QUOTES.find(value)
                            && span.as_str() == value
                        {
                            quoted(value).first().copied()?
                        } else {
                            value
                        };
                        if !safe(value, 850) || sensitive(value) {
                            return None;
                        }
                        return match kind {
                            0 => Some(Self::Type(value.into())),
                            1 => Some(Self::Search(value.into())),
                            2 if safe_name(value) => Some(Self::Switch(value.into())),
                            3 if safe_name(value) => Some(Self::Open(value.into())),
                            _ => None,
                        };
                    }
                }
                return None;
            }
        })
    }
    pub fn preview(&self) -> String {
        match self {
            Self::Open(name) => format!("Запустить «{name}»"),
            Self::Switch(name) => format!("Перейти в окно «{name}»"),
            Self::Search(s) => {
                format!("Передать Google запрос «{s}» и открыть результаты в браузере")
            }
            Self::Type(s) => format!("Напечатать без отправки «{s}»"),
            Self::Minimize => "Свернуть окно".into(),
            Self::Maximize => "Развернуть окно".into(),
            Self::Restore => "Восстановить размер окна".into(),
            Self::NewTab => "Открыть новую вкладку".into(),
            Self::NextTab => "Следующая вкладка".into(),
            Self::PreviousTab => "Предыдущая вкладка".into(),
            Self::Back => "Назад в браузере".into(),
            Self::Forward => "Вперёд в браузере".into(),
        }
    }
}

/// Arm on a fresh press over a specific review. Commit only on release
/// while the same review is active. Key repeat never arms another review.
#[derive(Default)]
pub struct ReviewKeys {
    held: bool,
    armed: Option<u64>,
}
impl ReviewKeys {
    pub fn press(&mut self, review: Option<u64>, active: bool, repeat: bool) {
        if !self.held && !repeat {
            self.armed = review.filter(|_| active);
        }
        self.held = true;
    }
    pub fn release(&mut self, review: Option<u64>, active: bool) -> bool {
        let expected = self.armed.take();
        self.held = false;
        active && expected.is_some() && expected == review
    }
    pub fn blur(&mut self) {
        self.armed = None;
    }
}
#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn literal_first_and_last() {
        for text in [
            "Отправь ❤️ в чат с Нико в иеридиане",
            "В Меридиане отправь Нико ❤️",
            "Отправь в чат с Нико ❤️",
            "Отправить ❤️ Нико",
            "Отправь «❤️» в чат с Нико в Meridian",
            "Открой в Меридиане чат с Нико и отправь сообщение ❤️",
            "Отправь ❤️ в чат «Нико»",
            "Send ❤️ to Нико in Meridian",
        ] {
            let m = Message::parse(text).unwrap_or_else(|| panic!("{text}"));
            assert!(m.send);
            assert_eq!(m.recipient, "Нико");
            assert_eq!(m.payload, "❤️");
        }
        let m = Message::parse("В Примере напиши Нико 👋🏿").unwrap();
        assert_eq!(m.payload, "👋🏿");
        assert!(!m.send);
        let m = Message::parse("Отправь «Привет, как дела?» в чат с «Роман Север»").unwrap();
        assert_eq!(m.recipient, "Роман Север");
        assert_eq!(m.payload, "Привет, как дела?");
        let m = Message::parse(
            "Открой в Примере чат «Роман Север» и отправь сообщение «Встрееча в 12, жду!»",
        )
        .unwrap();
        assert_eq!(m.payload, "Встрееча в 12, жду!");
        assert!(m.destination("Роман Север @ Пример", "Пример"));
        assert!(!m.destination("Роман Северный", "Пример"));
    }
    #[test]
    fn never_guess_an_address() {
        for text in [
            "Не отправляй Нико ❤️",
            "Отправь ❤️ в чат с Нико или Романом",
            "Отправь ❤️ в чат с Нико и Роман",
            "Отправь ❤️ ему",
            "Отправь ❤️ в Меридиане",
            "Скажи, как отправить Нико ❤️",
            "Отправь ❤️ в чат с Нико, затем открой файл",
            "Отправь ❤️ Нико 👋",
            "Отправь Нико ❤️\u{202e}",
            "Отправь Нико ❤️\nОтправь ещё",
            "Найди «Пример» и введи «Текст»",
            "Не отправляй «тест» Роману",
        ] {
            assert!(Message::parse(text).is_none(), "{text}");
        }
    }
    #[test]
    fn review_needs_release() {
        let mut keys = ReviewKeys::default();
        keys.press(None, true, false);
        keys.press(Some(1), true, true);
        assert!(!keys.release(Some(1), true));
        keys.press(Some(1), true, false);
        assert!(keys.release(Some(1), true));
        keys.press(Some(2), true, true);
        assert!(!keys.release(Some(2), true));
        keys.press(Some(3), true, false);
        keys.blur();
        assert!(!keys.release(Some(3), true));
    }
    #[test]
    fn shortcuts() {
        assert_eq!(
            Shortcut::parse("Введи «До скорого!»"),
            Some(Shortcut::Type("До скорого!".into()))
        );
        assert_eq!(
            Shortcut::parse("Переключись на следующую вкладку"),
            Some(Shortcut::NextTab)
        );
        assert!(Shortcut::parse("Запусти /bin/false").is_none());
        assert!(Shortcut::parse("Открой ../Example").is_none());
        assert!(Shortcut::parse("Не сверни окно").is_none());
    }
}
