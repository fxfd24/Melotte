//! Single-window flight. Selection, approval and execution are distinct events.
//! This worker cannot call chat actions. Only the UI can return a Review token.
use crate::{
    access::Access,
    apps::{self, App},
    capture, catalog,
    desktop::Desktop,
    ocr,
    profile::Paths,
    target::{self, Guard, Target},
    transfer::{Cancel, Result, STOP},
};
use atleyra_core::{
    dialogue::Line,
    layout::Area,
    permit::{self, Bound, CHANGED, Control, Kind, Op, PROTECTED, Permit, Scene},
    planner::Plan,
    task::{self, Message, Shortcut},
};
use serde_json::Value;
use std::{
    sync::mpsc,
    time::{Duration, Instant},
};

#[derive(Clone, Debug)]
pub enum Choice {
    Open(App),
    Window(Target),
    Web(String),
}
impl Choice {
    pub fn label(&self) -> String {
        match self {
            Self::Open(a) => a.label(),
            Self::Window(t) => format!("Окно · {}", t.label()),
            Self::Web(query) => format!("Google · {query}"),
        }
    }
}
pub struct Selector {
    pub goal: String,
    pub choices: Vec<Choice>,
    pub brain: String,
    simple: Option<Shortcut>,
    message: Option<Message>,
}
#[derive(Clone, Debug)]
pub struct Card {
    pub title: String,
    pub text: String,
    pub confirm: String,
}
impl Selector {
    pub fn new(paths: &Paths, d: &Desktop, goal: &str, brain: &str) -> Result<Self> {
        if !task::safe(goal, 900) || task::negative(goal) || task::sensitive(goal) {
            return Err("Уточни одно безопасное действие. Длинные задания раздели на шаги.");
        }
        let message = Message::parse(goal);
        let simple = if message.is_some() {
            None
        } else {
            Shortcut::parse(goal)
        };
        if simple.is_none() && !catalog::neural(brain) {
            return Err(
                "Выбери локальную модель. Команды Linux поддерживают запуск приложений и короткие действия.",
            );
        }
        if message.is_none() && task::wants_send(goal) {
            return Err(
                "Укажи одно имя и дословную цитату. Например, отправь в чат «Роман» сообщение «Встречаемся в пять?»",
            );
        }
        let choices = match &simple {
            Some(Shortcut::Search(query)) => vec![Choice::Web(query.clone())],
            Some(Shortcut::Open(name)) => match apps::resolve(paths, name) {
                Ok(found) => vec![Choice::Open(found)],
                Err(error) => {
                    let found = apps::list(paths)
                        .into_iter()
                        .filter(|a| apps::score(&a.name, name) > 0)
                        .map(Choice::Open)
                        .collect::<Vec<_>>();
                    if found.is_empty() {
                        return Err(error);
                    }
                    found
                }
            },
            _ => {
                let filter = match &simple {
                    Some(Shortcut::Switch(name)) => Some(name.as_str()),
                    _ => None,
                };
                let requested = filter.or_else(|| {
                    message
                        .as_ref()
                        .map(|m| m.program.as_str())
                        .filter(|s| !s.is_empty())
                });
                let title = requested.unwrap_or(goal);
                let mut choices = target::list(d, false, false)?
                    .into_iter()
                    .filter(|t| {
                        requested.is_none()
                            || apps::score(&t.app, title) > 0
                            || apps::score(&t.title, title) > 0
                    })
                    .map(Choice::Window)
                    .collect::<Vec<_>>();
                if simple.is_none() {
                    choices.extend(
                        apps::list(paths)
                            .into_iter()
                            .filter(|a| {
                                apps::score(&a.name, title) > 0 || apps::score(&a.id, title) > 0
                            })
                            .take(6)
                            .map(Choice::Open),
                    );
                }
                choices.sort_by_key(|c| {
                    std::cmp::Reverse(match c {
                        Choice::Window(t) => {
                            apps::score(&t.app, title).max(apps::score(&t.title, title))
                        }
                        Choice::Open(a) => apps::score(&a.name, title),
                        _ => 0,
                    })
                });
                if choices.is_empty() {
                    return Err("Не вижу подходящего открытого окна.");
                }
                choices
            }
        };
        Ok(Self {
            goal: goal.into(),
            choices,
            brain: brain.into(),
            simple,
            message,
        })
    }
    pub fn select(&self, index: usize) -> Result<Prepared> {
        let choice = self.choices.get(index).ok_or(CHANGED)?.clone();
        let card = match &choice {
            Choice::Open(app) => Card {
                title: "Открыть приложение?".into(),
                text: format!(
                    "{}\n{}\n\nДоступ к окну этим не выдаётся.",
                    self.goal,
                    app.label()
                ),
                confirm: "Открыть".into(),
            },
            Choice::Web(query) => Card {
                title: "Открыть поиск?".into(),
                text: format!("Передать Google запрос «{query}» и открыть результаты в браузере."),
                confirm: "Искать".into(),
            },
            Choice::Window(t) => {
                if let Some(action) = &self.simple {
                    let note = if matches!(action, Shortcut::Type(_)) {
                        "\nПроверю доступные поля этого окна через AT-SPI. Ввод только в пустое поле с фокусом."
                    } else {
                        ""
                    };
                    Card {
                        title: "Выполнить команду?".into(),
                        text: format!("{}\n{}\n{}", t.label(), action.preview(), note),
                        confirm: match action {
                            Shortcut::Type(_) => "Ввести текст",
                            Shortcut::Switch(_) => "Перейти в окно",
                            Shortcut::Minimize => "Свернуть",
                            Shortcut::Maximize => "Развернуть",
                            Shortcut::Restore => "Восстановить",
                            Shortcut::NewTab => "Открыть вкладку",
                            Shortcut::NextTab | Shortcut::PreviousTab => "Сменить вкладку",
                            Shortcut::Back => "Перейти назад",
                            Shortcut::Forward => "Перейти вперёд",
                            _ => return Err(CHANGED),
                        }
                        .into(),
                    }
                } else {
                    let scope = if let Some(m) = &self.message {
                        format!(
                            "Айлби проверит доступные поля окна и адресата «{}» без передачи данных модели. В пустом поле подготовит текст «{}». Отправка требует отдельного решения.",
                            m.recipient, m.payload
                        )
                    } else {
                        format!(
                            "{} увидит подписи и значения доступных полей этого окна. Можно ждать, прокручивать и предлагать один шаг. Ввод, нажатие и распознавание изображения потребуют отдельных решений.",
                            catalog::brain_name(&self.brain),
                        )
                    };
                    Card {
                        title: "Разрешить доступ к окну?".into(),
                        text: format!(
                            "{}\n\nЗадача «{}»\n\n{}\n\nРазрешение действует до конца этой задачи, максимум 18 шагов.",
                            t.label(),
                            self.goal,
                            scope
                        ),
                        confirm: if self.message.is_some() {
                            "Разрешить подготовку"
                        } else {
                            "Разрешить"
                        }
                        .into(),
                    }
                }
            }
        };
        let guard = if let Choice::Window(t) = &choice {
            Some(Guard::new(t)?)
        } else {
            None
        };
        Ok(Prepared {
            choice,
            card,
            guard,
            goal: self.goal.clone(),
            brain: self.brain.clone(),
            simple: self.simple.clone(),
        })
    }
}
pub struct Prepared {
    pub card: Card,
    choice: Choice,
    guard: Option<Guard>,
    goal: String,
    brain: String,
    simple: Option<Shortcut>,
}
impl Prepared {
    pub fn valid(&mut self, own: &[u32]) -> bool {
        self.guard.as_mut().is_none_or(|g| g.active(own).is_ok())
    }
    pub fn approve(mut self, own: Vec<u32>) -> Result<Flight> {
        if !self.valid(&own) {
            return Err(CHANGED);
        }
        let (send, recv) = mpsc::channel();
        let (reply, input) = mpsc::channel();
        let stop = Cancel::default();
        let worker = Worker {
            cancel: stop.clone(),
            own,
            send,
            input,
            seq: 0,
        };
        std::thread::spawn(move || {
            let mut worker = worker;
            let result = worker.run(self);
            let _ = worker.send.send(Event::Finish(result));
        });
        Ok(Flight { stop, recv, reply })
    }
}
pub enum Event {
    Status(String),
    Waiting,
    Point(Area, Area, String),
    Review(u64, Card),
    Suggest(Vec<Line>, Value),
    Finish(Result<Outcome>),
}
/// Only Action reports an observed local effect. A planner reply cannot
/// confirm success, and a clarification always needs a new user request.
pub enum Outcome {
    Action(String),
    Model(String),
    Clarify(String),
}
enum Reply {
    Approve(u64),
    Advice(Result<String>),
}
pub struct Flight {
    stop: Cancel,
    pub recv: mpsc::Receiver<Event>,
    reply: mpsc::Sender<Reply>,
}
impl Flight {
    pub fn approve(&self, id: u64) {
        let _ = self.reply.send(Reply::Approve(id));
    }
    pub fn advise(&self, result: Result<String>) {
        let _ = self.reply.send(Reply::Advice(result));
    }
    pub fn stop(&self) {
        self.stop.stop();
    }
}
impl Drop for Flight {
    fn drop(&mut self) {
        self.stop();
    }
}

struct Worker {
    send: mpsc::Sender<Event>,
    input: mpsc::Receiver<Reply>,
    own: Vec<u32>,
    cancel: Cancel,
    seq: u64,
}
impl Worker {
    fn emit(&self, event: Event) -> Result<()> {
        self.cancel.check()?;
        self.send.send(event).map_err(|_| STOP)
    }
    fn delay(&self, ms: u64) -> Result<()> {
        for _ in 0..ms.div_ceil(20) {
            self.cancel.check()?;
            std::thread::sleep(Duration::from_millis(20));
        }
        self.cancel.check()
    }
    fn await_input(&self, guard: &mut Guard) -> Result<Reply> {
        let start = Instant::now();
        loop {
            self.cancel.check()?;
            guard.active(&self.own)?;
            if start.elapsed() > Duration::from_secs(360) {
                return Err("Время ожидания истекло. Начни заново.");
            }
            match self.input.recv_timeout(Duration::from_millis(120)) {
                Ok(reply) => return Ok(reply),
                Err(mpsc::RecvTimeoutError::Disconnected) => return Err(STOP),
                _ => {}
            }
        }
    }
    fn plan(&self, guard: &mut Guard, permit: &Permit, scene: &Scene) -> Result<Op> {
        if permit.message.is_some() {
            // The only allowed message route is derived from the exact user
            // spans. It never lets a completion invent the recipient or text.
            return permit.message_step(scene);
        }
        let plan = Plan::new(permit, scene)?;
        let (lines, schema) = plan.inputs();
        self.emit(Event::Suggest(lines, schema))?;
        let Reply::Advice(result) = self.await_input(guard)? else {
            return Err(CHANGED);
        };
        plan.decode(&result?)
    }
    fn review(&mut self, guard: &mut Guard, permit: &Permit, op: &Op) -> Result<()> {
        let target = guard.target.label();
        let card = match op {
            Op::Send { field, .. } => {
                let message = permit.message.as_ref().ok_or(permit::DRAFT)?;
                Card {
                    title: "Отправить сообщение?".into(),
                    text: format!(
                        "{target}\n\nКому  ·  {}\n\nЧерновик в поле\n«{}»\n\n«Стоп» отменит отправку. Текст может остаться в поле.",
                        message.recipient, field.value
                    ),
                    confirm: "Отправить".into(),
                }
            }
            Op::Scan => Card {
                title: "Распознать текст окна?".into(),
                text: format!(
                    "{target}\n\nСнимок останется в памяти Atleyra. Локальная модель получит распознанные подписи. Доступ действует только для этой задачи."
                ),
                confirm: "Распознать".into(),
            },
            _ => Card {
                title: "Подтвердить шаг?".into(),
                text: format!(
                    "{target}\n\n{}\n\nПроверь действие и текст. Приложение может передать данные дальше.",
                    op.label()
                ),
                confirm: match op {
                    Op::Click(_) => "Нажать",
                    Op::Type(..) => "Ввести текст",
                    _ => return Err(CHANGED),
                }
                .into(),
            },
        };
        self.seq += 1;
        self.emit(Event::Review(self.seq, card))?;
        match self.await_input(guard)? {
            Reply::Approve(n) if n == self.seq => Ok(()),
            _ => Err(CHANGED),
        }
    }
    fn run(&mut self, mut task: Prepared) -> Result<Outcome> {
        self.cancel.check()?;
        match &task.choice {
            Choice::Open(app) => {
                app.launch()?;
                return Ok(if task.simple.is_some() {
                    Outcome::Action("Запрос на запуск передан.".into())
                } else {
                    Outcome::Clarify("Запрос на запуск передан. Когда окно откроется, запусти задание снова и выбери его.".into())
                });
            }
            Choice::Web(q) => {
                apps::search(q)?;
                return Ok(Outcome::Action("Запрос передан браузеру.".into()));
            }
            _ => {}
        }
        let mut guard = task.guard.take().ok_or(CHANGED)?;
        let t = &guard.target;
        let bound = Bound {
            window: t.id,
            pid: t.pid,
            started: t.start,
            request: task.goal,
            brain: task.brain,
        };
        if let Some(s) = &task.simple
            && !matches!(s, Shortcut::Type(_))
        {
            return apps::window_action(&mut guard, s, &self.own, &self.cancel)
                .map(|result| Outcome::Action(result.into()));
        }
        self.emit(Event::Status("Сверяю окно и доступные поля…".into()))?;
        apps::activate(&mut guard, &self.own, &self.cancel)?;
        self.delay(100)?;
        let mut access = Access::connect(&mut guard, &self.cancel)?;
        let mut permit = Permit::new(bound.clone())?;
        let mut engine = None;
        let mut waits = 0;
        loop {
            guard.active(&[])?;
            let mut scene = access.snapshot(&mut guard, &bound, &self.cancel)?;
            permit.check(&scene)?;
            if permit.vision {
                scan(&mut scene, &mut guard, &mut engine, &self.cancel)?;
            }
            let simple = matches!(task.simple, Some(Shortcut::Type(_)));
            let op = if let Some(Shortcut::Type(text)) = &task.simple {
                let field = scene
                    .unique(|c| c.edit() && c.focused && c.value.is_empty())
                    .ok_or(permit::FIELD)?;
                Op::Type(field.clone(), text.clone())
            } else {
                self.emit(Event::Status(format!(
                    "Шаг {} из {}. Проверяю цель…",
                    permit.steps + 1,
                    permit::LIMIT
                )))?;
                self.plan(&mut guard, &permit, &scene)?
            };
            match &op {
                Op::Ask(s) => {
                    return Ok(Outcome::Clarify(format!(
                        "Нужно уточнение. {s}\nДополни задание в поле."
                    )));
                }
                Op::Done(s) if permit.message.is_some() => return Ok(Outcome::Action(s.clone())),
                Op::Done(s) => return Ok(Outcome::Model(s.clone())),
                Op::Wait => {
                    waits += 1;
                    if waits > 3 {
                        return Err(permit::REPEAT);
                    }
                    permit.consume(&op, &scene, false)?;
                    self.emit(Event::Waiting)?;
                    self.delay(400)?;
                    continue;
                }
                _ => waits = 0,
            }
            let review =
                op.reviewed() || !simple && permit.message.is_none() && matches!(op, Op::Type(..));
            if review {
                self.review(&mut guard, &permit, &op)?;
                apps::activate(&mut guard, &self.own, &self.cancel)?;
                self.delay(100)?;
            }
            if matches!(op, Op::Scan) {
                let fresh = access.snapshot(&mut guard, &bound, &self.cancel)?;
                permit.consume(&op, &fresh, true)?;
                continue;
            }
            let control = op.control().ok_or(CHANGED)?;
            self.emit(Event::Point(
                guard.target.bounds,
                control.bounds,
                op.label(),
            ))?;
            self.delay(350)?;
            guard.active(&[])?;
            let current = access.snapshot(&mut guard, &bound, &self.cancel)?;
            permit.verify(&op, &current)?;
            if matches!(op, Op::Type(..) | Op::Send { button: None, .. }) {
                access.focus(control)?;
                self.delay(90)?;
            }
            let fresh = access.snapshot(&mut guard, &bound, &self.cancel)?;
            guard.active(&[])?;
            self.cancel.check()?;
            permit.consume(&op, &fresh, review || simple)?;
            access.perform(&op, &mut guard, &self.cancel)?;
            self.delay(220)?;
            if let Op::Send { field, .. } = &op {
                let cleared = access
                    .snapshot(&mut guard, &bound, &self.cancel)
                    .ok()
                    .is_some_and(|s| {
                        s.at(&field.key)
                            .is_some_and(|c| c.edit() && c.value.is_empty())
                    });
                return Ok(Outcome::Action(if cleared {
                    "Кнопка отправки нажата один раз. Поле очистилось. Проверь результат в приложении."
                } else {
                    "Попытка отправки выполнена один раз. Результат неясен, проверь приложение. Повтора не будет."
                }
                .into()));
            }
            if let Op::Select(_) = op
                && let Some(message) = &permit.message
                && !guard.target.matches(&guard.desktop)
            {
                let old = &guard.target;
                let next = Target::inspect(&guard.desktop, old.id).ok_or(CHANGED)?;
                if old.pid != next.pid
                    || old.start != next.start
                    || old.app != next.app
                    || old.bounds != next.bounds
                    || !message.destination(&next.title, &next.app)
                {
                    return Err(CHANGED);
                }
                guard = Guard::new(&next)?;
                guard.active(&[])?;
                access = Access::connect(&mut guard, &self.cancel)?;
            }
            guard.active(&[])?;
            if let Op::Type(field, text) = &op {
                let checked = access.snapshot(&mut guard, &bound, &self.cancel)?;
                permit.check(&checked)?;
                if checked
                    .at(&field.key)
                    .is_none_or(|c| !c.edit() || c.value != *text)
                {
                    return Err(permit::DRAFT);
                }
                if simple {
                    return Ok(Outcome::Action(
                        "Текст сверен в поле. Ничего не отправлял.".into(),
                    ));
                }
            }
        }
    }
}
fn scan(
    scene: &mut Scene,
    guard: &mut Guard,
    engine: &mut Option<ocr::Engine>,
    cancel: &Cancel,
) -> Result<()> {
    if scene.protected || scene.truncated {
        return Err(PROTECTED);
    }
    guard.active(&[])?;
    if engine.is_none() {
        *engine = Some(ocr::Engine::new()?);
    }
    let lines = capture::read_window(&guard.target, engine.as_mut().ok_or(ocr::MISSING)?, cancel)?;
    guard.active(&[])?;
    for (i, line) in lines.into_iter().enumerate() {
        if task::sensitive(&line.text) {
            return Err(PROTECTED);
        }
        if !task::safe(&line.text, 200) {
            continue;
        }
        let mut bounds = line.bounds;
        bounds.left += guard.target.bounds.left;
        bounds.top += guard.target.bounds.top;
        scene.controls.push(Control {
            key: format!("ocr:{i}"),
            kind: Kind::Visual,
            name: line.text,
            bounds,
            value: String::new(),
            focused: false,
            enabled: false,
            actionable: false,
            selected: false,
        });
    }
    Ok(())
}
