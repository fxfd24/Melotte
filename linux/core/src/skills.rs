//! Only typed steps enter skill memory. No transcript, window or file data.
use crate::mini::clean;
use serde::{Deserialize, Serialize};

#[derive(Debug, Clone, Copy, PartialEq, Eq, Serialize, Deserialize)]
pub enum Utility {
    Editor,
    Calculator,
    Files,
}
#[derive(Debug, Clone, Copy, PartialEq, Eq, Serialize, Deserialize)]
pub enum Step {
    Timer(u16),
    Volume(u8),
    Mute(bool),
    Open(Utility),
}
impl Step {
    pub fn valid(self) -> bool {
        match self {
            Self::Timer(n) => (1..=180).contains(&n),
            Self::Volume(n) => n <= 100,
            _ => true,
        }
    }
    pub fn label(self) -> String {
        match self {
            Self::Timer(n) => format!("Таймер на {n} мин"),
            Self::Volume(n) => format!("Громкость {n}%"),
            Self::Mute(true) => "Выключить звук".into(),
            Self::Mute(false) => "Включить звук".into(),
            Self::Open(Utility::Editor) => "Открыть текстовый редактор".into(),
            Self::Open(Utility::Calculator) => "Открыть калькулятор".into(),
            Self::Open(Utility::Files) => "Открыть файлы".into(),
        }
    }
}

pub fn valid(steps: &[Step]) -> bool {
    steps.iter().all(|s| s.valid())
        && matches!(
            steps,
            [_] | [Step::Volume(_) | Step::Mute(_), Step::Timer(_)]
                | [
                    Step::Open(_),
                    Step::Timer(_) | Step::Mute(_) | Step::Volume(_)
                ]
        )
}

fn title(steps: &[Step]) -> String {
    let time = match steps.last() {
        Some(Step::Timer(n)) => format!(" на {n} минут"),
        _ => String::new(),
    };
    let name = match steps[0] {
        Step::Timer(_) => "Работа",
        Step::Volume(_) if time.is_empty() => return steps[0].label(),
        Step::Volume(_) => "Фокус",
        Step::Mute(true) => "Тишина",
        Step::Mute(false) => "Со звуком",
        Step::Open(Utility::Editor) => "Заметки",
        Step::Open(Utility::Calculator) => "Расчёты",
        Step::Open(Utility::Files) => "Разбор файлов",
    };
    format!("{name}{time}")
}

#[derive(Clone, Debug, Serialize, Deserialize, PartialEq)]
pub struct Skill {
    pub name: String,
    pub steps: Vec<Step>,
    pub enabled: bool,
}
impl Skill {
    pub fn detail(&self) -> String {
        self.steps
            .iter()
            .map(|s| s.label())
            .collect::<Vec<_>>()
            .join("   ·   ")
    }
}
#[derive(Clone, Debug, Default, Serialize, Deserialize)]
pub struct Book {
    items: Vec<Skill>,
    counts: Vec<(Vec<Step>, i8)>,
    #[serde(skip)]
    previous: Option<(Step, u64)>,
}
fn valid_name(s: &str) -> bool {
    (2..=40).contains(&s.chars().count())
        && s.chars().next().is_some_and(char::is_alphanumeric)
        && s.chars().all(|c| {
            matches!(c,'а'..='я'|'А'..='Я'|'ё'|'Ё'|' '|'%'|'-') || c.is_ascii_alphanumeric()
        })
}
impl Book {
    pub fn decode(data: &[u8]) -> Option<Self> {
        if data.len() > 262144 {
            return None;
        }
        let book: Self = serde_json::from_slice(data).ok()?;
        if book.items.len() > 40
            || book.counts.len() > 256
            || book
                .items
                .iter()
                .any(|s| !valid_name(&s.name) || !valid(&s.steps))
            || book
                .counts
                .iter()
                .any(|(s, n)| !valid(s) || !(-1..=3).contains(n))
        {
            return None;
        }
        Some(book)
    }
    pub fn items(&self) -> &[Skill] {
        &self.items
    }
    pub fn patterns(&self) -> usize {
        self.counts
            .iter()
            .filter(|(_, count)| matches!(count, 1 | 2))
            .count()
    }
    pub fn lookup(&self, phrase: &str) -> Option<&Skill> {
        let text = clean(phrase);
        let text = text
            .strip_prefix("запусти ")
            .or_else(|| text.strip_prefix("включи "))
            .unwrap_or(&text);
        let key = text
            .strip_prefix("навык ")
            .or_else(|| text.strip_prefix("сценарий "))
            .unwrap_or(text);
        self.items
            .iter()
            .find(|s| s.enabled && clean(&s.name) == key)
    }
    pub fn break_chain(&mut self) {
        self.previous = None;
    }
    pub fn toggle(&mut self, i: usize) {
        if let Some(s) = self.items.get_mut(i) {
            s.enabled = !s.enabled;
        }
    }
    pub fn rename(&mut self, i: usize, title: &str) -> bool {
        let name = title.split_whitespace().collect::<Vec<_>>().join(" ");
        if !valid_name(&name)
            || self
                .items
                .iter()
                .enumerate()
                .any(|(n, s)| n != i && clean(&s.name) == clean(&name))
        {
            return false;
        }
        if let Some(item) = self.items.get_mut(i) {
            item.name = name;
            true
        } else {
            false
        }
    }
    pub fn remove(&mut self, i: usize) {
        if i >= self.items.len() {
            return;
        }
        let s = self.items.remove(i);
        if let Some((_, count)) = self.counts.iter_mut().find(|(steps, _)| steps == &s.steps) {
            *count = -1;
        }
        self.break_chain();
    }
    fn count(&mut self, steps: &[Step]) -> bool {
        if !valid(steps) || self.items.iter().any(|s| s.steps == steps) {
            return false;
        }
        if let Some((_, n)) = self.counts.iter_mut().find(|(v, _)| v == steps) {
            if *n < 0 {
                return false;
            }
            *n = (*n + 1).min(3);
            return *n == 3;
        }
        if self.counts.len() >= 256 {
            if let Some(i) = self.counts.iter().position(|(_, n)| matches!(n, 1 | 2)) {
                self.counts.remove(i);
            } else {
                return false;
            }
        }
        self.counts.push((steps.to_vec(), 1));
        false
    }
    pub fn observe(&mut self, step: Step, now: u64, learning: bool) -> Option<String> {
        if !step.valid() || !learning {
            self.break_chain();
            return None;
        }
        let prev = self.previous.replace((step, now));
        let pair = prev
            .filter(|(_, t)| now >= *t && now - *t <= 120000)
            .map(|(s, _)| [s, step]);
        let sequence = pair.filter(|v| self.count(v));
        let single = self.count(&[step])
            && !self
                .counts
                .iter()
                .any(|(v, n)| v.len() == 2 && v[0] == step && *n >= 2)
            && !self
                .items
                .iter()
                .any(|s| s.steps.len() == 2 && s.steps[1] == step);
        if self.items.len() >= 40 {
            return None;
        }
        let steps = if let Some(p) = sequence {
            p.to_vec()
        } else if single {
            vec![step]
        } else {
            return None;
        };
        let base = title(&steps);
        let mut name = base.clone();
        let mut k = 2;
        while self.items.iter().any(|s| clean(&s.name) == clean(&name)) {
            name = format!("{base} {k}");
            k += 1;
        }
        self.items.insert(
            0,
            Skill {
                name: name.clone(),
                steps,
                enabled: true,
            },
        );
        Some(name)
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn private_skills() {
        let mut book = Book::default();
        for t in 0..5 {
            book.observe(Step::Timer(25), t, false);
        }
        assert_eq!(book.patterns(), 0);
        assert!(book.items.is_empty());
        for t in 1..=3 {
            book.observe(Step::Volume(20), t * 2, true);
            book.observe(Step::Timer(25), t * 2 + 1, true);
        }
        assert_eq!(book.items.len(), 1);
        assert_eq!(book.items[0].steps, [Step::Volume(20), Step::Timer(25)]);
        assert!(!book.rename(0, "./run"));
        assert!(book.rename(0, "Фокус"));
        let mut restored = Book::decode(&serde_json::to_vec(&book).unwrap()).unwrap();
        assert!(restored.lookup("запусти навык Фокус").is_some());
        restored.toggle(0);
        assert!(restored.lookup("Фокус").is_none());
        restored.remove(0);
        assert!(restored.items.is_empty());
    }
    #[test]
    fn reject_bad_steps() {
        assert!(!valid(&[]));
        assert!(!valid(&[Step::Timer(0)]));
        assert!(!valid(&[Step::Volume(102)]));
        assert!(!valid(&[
            Step::Open(Utility::Files),
            Step::Open(Utility::Editor)
        ]));
        assert!(!valid(&[Step::Timer(10), Step::Mute(true)]));
        assert!(
            Book::decode(
                br#"{"items":[{"name":"AA","enabled":true,"steps":[{"Timer":999}]}],"counts":[]}"#
            )
            .is_none()
        );
    }
}
