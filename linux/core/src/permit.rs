//! Single-use authority for a single task. Data from a scene can narrow a
//! proposal, never authorize one. No serialization or reusable approvals.
use crate::{
    layout::Area,
    task::{self, Message, same},
};
use regex::Regex;
use std::sync::LazyLock;
pub const LIMIT: u8 = 18;
pub const AMBIGUOUS: &str = "Не удалось однозначно сверить адресата. Действие остановлено.";
pub const FIELD: &str = "Не вижу единственного подходящего пустого поля.";
pub const CHANGED: &str = "Окно, элемент или задача изменились. Начни заново.";
pub const PROTECTED: &str =
    "В окне есть защищённое поле или чувствительные данные. Задача остановлена.";
pub const DRAFT: &str = "Не могу сверить черновик. Отправка остановлена.";
pub const REPEAT: &str = "Повтор шага остановлен.";
pub type Result<T> = std::result::Result<T, &'static str>;

#[derive(Debug, Clone, PartialEq, Eq)]
pub struct Bound {
    pub window: u32,
    pub pid: u32,
    pub started: u64,
    pub request: String,
    pub brain: String,
}
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Kind {
    Edit,
    Row,
    Button,
    Label,
    Scroll,
    Visual,
}
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct Control {
    pub key: String,
    pub name: String,
    pub value: String,
    pub kind: Kind,
    pub bounds: Area,
    pub selected: bool,
    pub focused: bool,
    pub enabled: bool,
    pub actionable: bool,
}
impl Control {
    pub fn edit(&self) -> bool {
        self.enabled && self.kind == Kind::Edit
    }
    pub fn search(&self) -> bool {
        static SEARCH: LazyLock<Regex> = LazyLock::new(|| {
            Regex::new(r"(?i)\b(поиск[а-я]*|search|найти|find|filter|фильтр)\b").unwrap()
        });
        self.edit() && SEARCH.is_match(&self.name)
    }
    pub fn composer(&self) -> bool {
        static COMPOSE: LazyLock<Regex> = LazyLock::new(|| {
            Regex::new(r"(?i)^(?:(?:введите|напишите|текст) )?сообщени[ея][.… ]*$|^(?:(?:write|type|enter)(?: a)? )?message[.… ]*$").unwrap()
        });
        self.edit() && COMPOSE.is_match(self.name.trim())
    }
    pub fn submit(&self) -> bool {
        static SEND: LazyLock<Regex> = LazyLock::new(|| {
            Regex::new(r"(?i)^(?:отправить(?: сообщение)?|send(?: message)?)(?:\s*\((?:ctrl\s*\+\s*)?enter\))?$").unwrap()
        });
        self.kind == Kind::Button
            && self.enabled
            && self.actionable
            && SEND.is_match(self.name.trim())
    }
    pub fn same_target(&self, other: &Self) -> bool {
        let mut a = self.clone();
        let mut b = other.clone();
        a.focused = false;
        b.focused = false;
        a == b
    }
}
pub fn row_name(s: &str) -> String {
    static TIME: LazyLock<Regex> =
        LazyLock::new(|| Regex::new(r"(?:, |  )\d{1,2}:\d\d(?:[, ]|$)").unwrap());
    let first = s.lines().next().unwrap_or_default();
    TIME.split(first)
        .next()
        .unwrap_or_default()
        .trim()
        .chars()
        .take(100)
        .collect()
}
#[derive(Clone, Debug)]
pub struct Scene {
    pub bound: Bound,
    pub app: String,
    pub title: String,
    pub controls: Vec<Control>,
    pub protected: bool,
    pub truncated: bool,
}
impl Scene {
    pub fn unique(&self, predicate: impl Fn(&Control) -> bool) -> Option<&Control> {
        let mut list = self.controls.iter().filter(|c| predicate(c));
        let item = list.next()?;
        (list.next().is_none()).then_some(item)
    }
    pub fn at(&self, key: &str) -> Option<&Control> {
        self.unique(|c| c.key == key)
    }
    fn rows(&self, message: &Message) -> Vec<&Control> {
        let needle = message.recipient.to_lowercase();
        self.controls
            .iter()
            .filter(|c| c.kind == Kind::Row && c.name.to_lowercase().contains(&needle))
            .collect()
    }
    pub fn destination(&self, m: &Message) -> bool {
        let rows = self.rows(m);
        if !m.destination(&self.title, &self.app)
            || rows.len() > 1
            || rows.iter().any(|r| !same(&r.name, &m.recipient))
        {
            return false;
        }
        let selected = self
            .controls
            .iter()
            .filter(|c| c.kind == Kind::Row && c.selected)
            .collect::<Vec<_>>();
        selected.is_empty() || selected.len() == 1 && same(&selected[0].name, &m.recipient)
    }
}
#[derive(Clone, Debug, PartialEq, Eq)]
pub enum Op {
    Select(Control),
    Type(Control, String),
    Send {
        field: Control,
        button: Option<Control>,
    },
    Click(Control),
    Scroll(Control, bool),
    Wait,
    Scan,
    Ask(String),
    Done(String),
}
impl Op {
    pub fn control(&self) -> Option<&Control> {
        match self {
            Self::Select(c) | Self::Type(c, _) | Self::Click(c) | Self::Scroll(c, _) => Some(c),
            Self::Send { field, button } => Some(button.as_ref().unwrap_or(field)),
            _ => None,
        }
    }
    pub fn label(&self) -> String {
        match self {
            Self::Select(c) => format!("Открыть «{}»", c.name),
            Self::Type(c, s) => format!("Ввести в «{}» текст «{s}»", c.name),
            Self::Click(c) => format!("Нажать «{}»", c.name),
            Self::Scroll(_, down) => if *down {
                "Прокрутить вниз"
            } else {
                "Прокрутить вверх"
            }
            .into(),
            Self::Send { field, .. } => format!("Отправить черновик «{}»", field.value),
            Self::Wait => "Дождаться изменений".into(),
            Self::Scan => "Распознать текст окна".into(),
            Self::Ask(s) | Self::Done(s) => s.clone(),
        }
    }
    pub fn reviewed(&self) -> bool {
        matches!(self, Self::Send { .. } | Self::Scan | Self::Click(_))
    }
}
#[derive(Debug)]
pub struct Permit {
    bound: Bound,
    pub message: Option<Message>,
    pub vision: bool,
    pub steps: u8,
    draft: Option<(String, String, String)>,
    submitted: bool,
    last: Option<Op>,
    pub trace: Vec<String>,
}
impl Permit {
    pub fn new(bound: Bound) -> Result<Self> {
        if bound.window == 0
            || bound.pid == 0
            || bound.started == 0
            || !task::safe(&bound.request, 900)
            || task::negative(&bound.request)
            || task::sensitive(&bound.request)
        {
            return Err("Уточни одно безопасное действие в выбранном окне.");
        }
        let message = Message::parse(&bound.request);
        if message.is_none() && task::wants_send(&bound.request) {
            return Err(
                "Назови одного адресата и точный текст в кавычках. Например, «Отправь в чат „Роман“ сообщение „Встречаемся в пять?“».",
            );
        }
        Ok(Self {
            bound,
            message,
            vision: false,
            steps: 0,
            draft: None,
            submitted: false,
            last: None,
            trace: vec![],
        })
    }
    pub fn bound(&self) -> &Bound {
        &self.bound
    }
    pub fn check(&self, scene: &Scene) -> Result<()> {
        if self.bound != scene.bound || self.submitted {
            return Err(CHANGED);
        }
        if self.steps >= LIMIT {
            return Err("Достигнут предел в 18 шагов.");
        }
        if scene.protected || task::sensitive(&scene.title) {
            return Err(PROTECTED);
        }
        if scene.controls.iter().any(|c| c.kind == Kind::Visual) && !self.vision {
            return Err("Для распознавания нужно отдельное разрешение.");
        }
        if scene.truncated {
            return Err("Не вижу всё окно. Безопасно продолжить не получится.");
        }
        Ok(())
    }
    pub fn message_step(&self, scene: &Scene) -> Result<Op> {
        self.check(scene)?;
        let m = self.message.as_ref().ok_or(AMBIGUOUS)?;
        let rows = scene.rows(m);
        if rows.len() > 1 {
            return Err(AMBIGUOUS);
        }
        if let Some((key, title, actual)) = &self.draft {
            if title != &scene.title || !scene.destination(m) || actual != &m.payload {
                return Err(DRAFT);
            }
            let field = scene
                .unique(Control::composer)
                .filter(|c| &c.key == key && &c.value == actual)
                .ok_or(DRAFT)?;
            if !m.send {
                return Ok(Op::Done(
                    "Точный черновик в поле. Ничего не отправлял.".into(),
                ));
            }
            let buttons: Vec<_> = scene.controls.iter().filter(|c| c.submit()).collect();
            if buttons.len() > 1 || buttons.is_empty() && !field.actionable {
                return Err(
                    "Нужна единственная доступная кнопка отправки. Черновик остался в поле.",
                );
            }
            return Ok(Op::Send {
                field: field.clone(),
                button: buttons.first().copied().cloned(),
            });
        }
        let action = if scene.destination(m) {
            let field = scene
                .unique(Control::composer)
                .filter(|c| c.value.is_empty() && !c.key.is_empty())
                .ok_or(FIELD)?;
            Op::Type(field.clone(), m.payload.clone())
        } else if let [row] = rows.as_slice() {
            if !row.enabled || !row.actionable || !same(&row.name, &m.recipient) {
                return Err(AMBIGUOUS);
            }
            Op::Select((*row).clone())
        } else {
            let field = scene
                .unique(Control::search)
                .filter(|c| c.value.is_empty())
                .ok_or(AMBIGUOUS)?;
            Op::Type(field.clone(), m.recipient.clone())
        };
        if self.last.as_ref() == Some(&action) {
            return Err(REPEAT);
        }
        Ok(action)
    }
    pub fn verify(&self, op: &Op, scene: &Scene) -> Result<()> {
        self.check(scene)?;
        if let Some(item) = op.control()
            && !scene
                .at(&item.key)
                .is_some_and(|c| c.same_target(item) && c.enabled)
        {
            return Err(CHANGED);
        }
        if self.message.is_some() {
            let actual = self.message_step(scene)?;
            return match (op, &actual) {
                (Op::Type(c, t), Op::Type(f, v)) if c.same_target(f) && t == v => Ok(()),
                (Op::Select(c), Op::Select(f)) if c.same_target(f) => Ok(()),
                (
                    Op::Send { field, button },
                    Op::Send {
                        field: f,
                        button: b,
                    },
                ) if field.same_target(f)
                    && button.as_ref().map(|b| &b.key) == b.as_ref().map(|b| &b.key) =>
                {
                    Ok(())
                }
                _ => Err(DRAFT),
            };
        }
        if self.last.as_ref() == Some(op) && !matches!(op, Op::Wait | Op::Scroll(..)) {
            return Err(REPEAT);
        }
        match op {
            Op::Send { .. } | Op::Select(_) => Err(DRAFT),
            Op::Type(c, value)
                if !c.edit()
                    || !c.value.is_empty()
                    || !task::safe(value, 900)
                    || task::sensitive(value) =>
            {
                Err(FIELD)
            }
            Op::Click(c)
                if c.submit()
                    || !c.actionable
                    || task::sensitive(&c.name)
                    || c.kind == Kind::Edit =>
            {
                Err(DRAFT)
            }
            Op::Scroll(c, _) if c.kind != Kind::Scroll => Err(CHANGED),
            _ => Ok(()),
        }
    }
    /// Consume authority before the side effect, even when the OS result is uncertain.
    pub fn consume(&mut self, op: &Op, scene: &Scene, approved: bool) -> Result<()> {
        self.verify(op, scene)?;
        if !approved && (op.reviewed() || self.message.is_none() && matches!(op, Op::Type(..))) {
            return Err("Дождись отдельного подтверждения.");
        }
        self.steps += 1;
        if let Op::Type(c, text) = op
            && !c.search()
        {
            self.draft = Some((c.key.clone(), scene.title.clone(), text.clone()));
        }
        if matches!(op, Op::Scan) {
            self.vision = true;
        }
        self.submitted = matches!(op, Op::Send { .. });
        self.last = Some(op.clone());
        self.trace.push(op.label());
        Ok(())
    }
}
#[cfg(test)]
mod tests {
    use super::*;
    fn demo() -> (Permit, Scene) {
        let bound = Bound {
            window: 21,
            pid: 101,
            started: 1234,
            request: "Отправь в чат «Роман» сообщение «Встречаемся в пять?»".into(),
            brain: "demo".into(),
        };
        let control = |key: &str, name: &str, kind| Control {
            key: key.into(),
            name: name.into(),
            kind,
            value: String::new(),
            bounds: Area::default(),
            selected: false,
            focused: false,
            enabled: true,
            actionable: true,
        };
        let scene = Scene {
            bound: bound.clone(),
            app: "Пример".into(),
            title: "Роман @ Пример".into(),
            controls: vec![
                control("f", "Сообщение…", Kind::Edit),
                control("s", "Отправить", Kind::Button),
                control("r", "Роман", Kind::Row),
            ],
            protected: false,
            truncated: false,
        };
        (Permit::new(bound).unwrap(), scene)
    }
    #[test]
    fn task_review() {
        let (mut p, mut scene) = demo();
        let action = p.message_step(&scene).unwrap();
        let Op::Type(_, s) = &action else { panic!() };
        assert_eq!(s, "Встречаемся в пять?");
        p.consume(&action, &scene, false).unwrap();
        scene.controls[0].value = s.clone();
        let send = p.message_step(&scene).unwrap();
        assert!(p.consume(&send, &scene, false).is_err());
        scene.controls[0].value.pop();
        assert!(p.consume(&send, &scene, true).is_err());
        scene.controls[0].value.push('?');
        p.consume(&send, &scene, true).unwrap();
        assert!(p.consume(&send, &scene, true).is_err());
    }
    #[test]
    fn window_and_recipient_changes() {
        let (p, mut scene) = demo();
        let op = p.message_step(&scene).unwrap();
        scene.controls.push(scene.controls[2].clone());
        assert!(p.verify(&op, &scene).is_err());
        scene.controls.pop();
        scene.bound.started += 1;
        assert!(p.verify(&op, &scene).is_err());
        scene.bound.started -= 1;
        scene.bound.brain = "other".into();
        assert!(p.verify(&op, &scene).is_err());
        scene.bound.brain = "demo".into();
        scene.protected = true;
        assert_eq!(p.verify(&op, &scene), Err(PROTECTED));
        scene.protected = false;
        scene.truncated = true;
        assert!(p.verify(&op, &scene).is_err());
        scene.truncated = false;
        scene.title = "Роман Север".into();
        assert!(p.verify(&op, &scene).is_err());
        assert_eq!(row_name("Север, Роман"), "Север, Роман");
        assert_eq!(row_name("Роман, 12:00, личный текст"), "Роман");
    }
}
