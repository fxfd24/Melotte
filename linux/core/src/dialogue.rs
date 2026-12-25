//! Only ordinary chat pairs are serialized. Drafts, confirmations, tool context,
//! and abandoned generations do not become model instructions on restore.
use serde::{Deserialize, Serialize};

pub const MAX_CHATS: usize = 24;
pub const MAX_PAIRS: usize = 40;
pub const MAX_TEXT: usize = 16384;
pub const MAX_BYTES: usize = 4 * 1024 * 1024;
const SYSTEM: &str = "Ты Айлби из приложения Atleyra для Linux. Отвечай кратко на языке последнего вопроса. По умолчанию по-русски и на «ты». Отвечай на текущий вопрос, даже если тема сменилась. Сначала предложи полезный вариант, затем при необходимости задай один уточняющий вопрос. Сейчас открыт обычный чат без доступа к экрану, файлам и интернету. Помогай с планами, текстом и расчётами. Если спрашивают о действиях в другой программе, укажи на кнопку «Действия» под полем ввода. Это экспериментальный режим с отдельным разрешением на одно окно. Не выдумывай выполненные действия.";

#[derive(Clone, Debug, Serialize, Deserialize, PartialEq, Eq)]
pub enum Origin {
    Guide,
    Model,
    Interrupted,
}
#[derive(Clone, Debug, Serialize, Deserialize)]
pub struct Pair {
    pub question: String,
    pub answer: String,
    pub origin: Origin,
}
#[derive(Clone, Debug, Default, Serialize, Deserialize)]
pub struct Thread {
    pub turns: Vec<Pair>,
    #[serde(skip)]
    pub draft: String,
}
impl Thread {
    pub fn title(&self) -> String {
        self.turns.first().map_or_else(
            || "Новый чат".into(),
            |p| {
                p.question
                    .split_whitespace()
                    .collect::<Vec<_>>()
                    .join(" ")
                    .chars()
                    .take(80)
                    .collect()
            },
        )
    }
    pub fn context(&self, prompt: &str) -> Vec<Line> {
        fn units(s: &str) -> usize {
            20 + (s.len() * 55).div_ceil(100)
        }
        let mut budget = 2850usize.saturating_sub(units(SYSTEM) + units(prompt));
        let mut prev = Vec::new();
        for pair in self
            .turns
            .iter()
            .rev()
            .filter(|p| p.origin == Origin::Model)
            .take(12)
        {
            let cost = units(&pair.question) + units(&pair.answer);
            if cost > budget {
                break;
            }
            budget -= cost;
            prev.push(pair);
        }
        let mut lines = vec![Line::new("system", SYSTEM)];
        for turn in prev.into_iter().rev() {
            lines.push(Line::new("user", &turn.question));
            lines.push(Line::new("assistant", &turn.answer));
        }
        lines.push(Line::new("user", prompt));
        lines
    }
}
#[derive(Clone, Debug, Serialize)]
pub struct Line {
    pub role: &'static str,
    pub content: String,
}
impl Line {
    pub fn new(role: &'static str, text: &str) -> Self {
        Self {
            role,
            content: text.into(),
        }
    }
}

#[derive(Default, Debug)]
pub struct Dialogues {
    pub threads: Vec<Thread>,
    current: Option<usize>,
    blank: Thread,
}
impl Dialogues {
    pub fn current(&self) -> &Thread {
        self.current
            .and_then(|i| self.threads.get(i))
            .unwrap_or(&self.blank)
    }
    pub fn draft(&mut self, text: &str) {
        let t = self
            .current
            .and_then(|i| self.threads.get_mut(i))
            .unwrap_or(&mut self.blank);
        t.draft = text.chars().take(MAX_TEXT).collect();
    }
    pub fn new_chat(&mut self) {
        self.current = None;
        self.blank = Thread::default();
    }
    pub fn select(&mut self, i: usize) -> bool {
        if i >= self.threads.len() {
            return false;
        }
        self.current = Some(i);
        true
    }
    pub fn remove(&mut self, i: usize) {
        if i >= self.threads.len() {
            return;
        }
        self.threads.remove(i);
        match self.current {
            Some(n) if n == i => self.new_chat(),
            Some(n) if n > i => self.current = Some(n - 1),
            _ => {}
        }
    }
    pub fn add(&mut self, question: &str, answer: &str, origin: Origin) {
        if question.trim().is_empty() || answer.trim().is_empty() {
            return;
        }
        let mut t = self
            .current
            .map(|i| self.threads.remove(i))
            .unwrap_or_else(|| std::mem::take(&mut self.blank));
        if t.turns.len() >= MAX_PAIRS {
            t.turns.remove(0);
        }
        t.turns.push(Pair {
            question: question.chars().take(MAX_TEXT).collect(),
            answer: answer.chars().take(MAX_TEXT).collect(),
            origin,
        });
        self.threads.insert(0, t);
        self.threads.truncate(MAX_CHATS);
        self.current = Some(0);
    }
    pub fn encode(&self) -> Option<Vec<u8>> {
        let data = serde_json::to_vec(&self.threads).ok()?;
        (data.len() <= MAX_BYTES - 4096).then_some(data)
    }
    pub fn decode(data: &[u8]) -> Option<Self> {
        if data.len() > MAX_BYTES {
            return None;
        }
        let threads: Vec<Thread> = serde_json::from_slice(data).ok()?;
        let valid = |s: &str| !s.trim().is_empty() && s.chars().count() <= MAX_TEXT;
        if threads.len() > MAX_CHATS
            || threads.iter().any(|t| {
                t.turns.len() > MAX_PAIRS
                    || t.turns
                        .iter()
                        .any(|p| !valid(&p.question) || !valid(&p.answer))
            })
        {
            return None;
        }
        Some(Self {
            threads,
            ..Default::default()
        })
    }
}
#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn local_conversation() {
        let mut d = Dialogues::default();
        d.add("Печенье", "Рецепт", Origin::Model);
        d.add("Остановленный", "Не повторять", Origin::Interrupted);
        d.add("Другая тема", "Запусти обзор", Origin::Guide);
        let lines = d.current().context("Умеешь работать в программе?");
        assert_eq!(lines.len(), 4);
        assert_eq!(lines[2].role, "assistant");
        assert_eq!(lines[3].content, "Умеешь работать в программе?");
        d.draft("только в памяти");
        d.new_chat();
        assert_eq!(d.current().context("Умеешь работать в программе?").len(), 2);
        d.select(0);
        assert_eq!(d.current().draft, "только в памяти");
        let mut restored = Dialogues::decode(&d.encode().unwrap()).unwrap();
        assert!(restored.current().turns.is_empty());
        restored.select(0);
        assert!(restored.current().draft.is_empty());
        restored.remove(0);
        assert!(restored.threads.is_empty());
    }
    #[test]
    fn bounded_conversation() {
        let mut d = Dialogues::default();
        for _ in 0..28 {
            d.new_chat();
            for _ in 0..44 {
                d.add("раз", "два", Origin::Guide);
            }
        }
        assert_eq!(d.threads.len(), 24);
        assert_eq!(d.current().turns.len(), 40);
        assert!(Dialogues::decode(b"{").is_none());
    }
}
