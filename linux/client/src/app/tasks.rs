use super::*;
use atleyra_core::{skills, task::Shortcut};

pub(super) struct LocalPlan {
    commands: Vec<Command>,
    app: Option<apps::App>,
    track: Option<media::Track>,
    learn: bool,
}
impl App {
    pub(super) fn toggle_actions(&mut self) {
        if self.busy() {
            return;
        }
        self.chat.clear();
        self.reset_handoff();
        self.suggestions.clear();
        let on = !self.talk().get_actions();
        self.talk().set_actions(on);
        self.status.clear();
        if on && self.desktop.xwayland {
            self.status =
                "XWayland. Доступны запуск программ и поиск. Для действий в окне нужен X11.".into();
        }
        self.sync_chat();
        self.transcript(true);
        self.focus(false);
    }
    pub(super) fn review_command(&mut self, cmd: Command) {
        self.local_plan("Проверить действие", vec![cmd], true);
    }
    pub(super) fn review_skill(&mut self, skill: &skills::Skill) {
        if !skill.enabled || !skills::valid(&skill.steps) {
            self.toast("Навык отключён или недоступен.");
            return;
        }
        self.local_plan(
            &skill.name,
            skill.steps.iter().copied().map(Command::Step).collect(),
            false,
        );
    }
    fn local_plan(&mut self, title: &str, commands: Vec<Command>, learn: bool) {
        let mut labels = vec![];
        let mut app = None;
        let mut track = None;
        for cmd in &commands {
            let label = match cmd {
                Command::Step(Step::Open(kind)) => {
                    let program = match apps::utility(&self.paths, *kind) {
                        Ok(a) => a,
                        Err(e) => {
                            self.toast(e);
                            return;
                        }
                    };
                    let text = program.label();
                    app = Some(program);
                    text
                }
                Command::Media(m) => {
                    let Some(t) = self.track.as_ref().filter(|t| t.method(*m).is_some()) else {
                        self.toast("Нет подходящего активного плеера MPRIS.");
                        return;
                    };
                    track = Some(t.clone());
                    format!("{} · {}", cmd.description(), t.title)
                }
                _ => cmd.description(),
            };
            labels.push(label);
        }
        let text = if commands.len() == 1 {
            labels.join("")
        } else {
            labels
                .into_iter()
                .enumerate()
                .map(|(i, s)| format!("{}. {s}", i + 1))
                .collect::<Vec<_>>()
                .join("\n")
        };
        self.ask(
            Pending::Local(LocalPlan {
                commands,
                app,
                track,
                learn,
            }),
            title,
            &text,
            "Выполнить",
        );
    }
    pub(super) fn execute(&mut self, plan: LocalPlan) {
        let mut done = Vec::new();
        let mut announced = false;
        if self.page == Page::Chat && self.center.is_none() {
            self.draft("");
        }
        for (i, &cmd) in plan.commands.iter().enumerate() {
            match cmd {
                Command::Step(Step::Timer(m)) => self.set_minutes(m, true),
                Command::Step(Step::Open(_)) => {
                    if plan.app.as_ref().is_none_or(|a| a.launch().is_err()) {
                        self.toast("Приложение недоступно или ярлык изменился. Остановлено.");
                        return;
                    }
                }
                Command::Step(Step::Volume(_) | Step::Mute(_)) | Command::VolumeBy(_) => {
                    let change = match cmd {
                        Command::Step(Step::Volume(v)) => Volume::Set(v),
                        Command::Step(Step::Mute(on)) => Volume::Mute(on),
                        Command::VolumeBy(n) => Volume::By(n),
                        _ => unreachable!(),
                    };
                    let after = match plan.commands.get(i + 1) {
                        Some(Command::Step(Step::Timer(m))) => Some(*m),
                        _ => None,
                    };
                    self.queue_volume(change, plan.learn, after);
                    return;
                }
                Command::TimerPause if self.timer.running() => self.timer.toggle(self.now),
                Command::TimerResume
                    if self.timer.active() && !self.timer.finished && !self.timer.running() =>
                {
                    self.timer.toggle(self.now)
                }
                Command::TimerReset => {
                    self.timer.reset();
                    self.alarm = false;
                }
                Command::Media(m) => {
                    if let Some(t) = &plan.track
                        && self.bridge.request(media::Request::Media(t.clone(), m))
                    {
                        return;
                    }
                    self.toast("Плеер недоступен.");
                    return;
                }
                _ => {
                    self.toast("Состояние таймера изменилось. Проверь таймер.");
                    return;
                }
            }
            done.push(cmd.description());
            if let Command::Step(step) = cmd
                && plan.learn
            {
                announced |= self.observe(step);
            }
        }
        self.update_counters();
        if !announced {
            self.toast(format!("Готово. {}", done.join(" · ")));
        }
    }
    pub(super) fn request_task(&mut self, goal: &str) {
        if self.busy() || self.review.is_some() {
            return;
        }
        if Shortcut::parse(goal).is_none() && !catalog::neural(self.key()) {
            self.toast(if self.lite() {
                "В Lite доступны короткие команды Linux. Для сложной задачи нужен обычный режим и локальная модель."
            } else {
                "Выбери локальную модель для работы в окне. Или попроси одно действие, например «Открой калькулятор»."
            });
            return;
        }
        match flight::Selector::new(&self.paths, &self.desktop, goal, self.key()) {
            Err(e) => self.toast(e),
            Ok(selector) if selector.choices.len() == 1 => self.prepare(selector, 0),
            Ok(selector) => {
                let options = selector.choices.iter().map(flight::Choice::label).collect();
                self.choose(
                    Pending::TaskTargets(selector),
                    "Выбери одно окно",
                    "Проверь программу и заголовок. Доступ пока не выдан.",
                    options,
                );
            }
        }
    }
    pub(super) fn prepare(&mut self, selector: flight::Selector, i: usize) {
        match selector.select(i) {
            Err(e) => self.toast(e),
            Ok(prepared) => {
                let card = prepared.card.clone();
                self.task_goal = selector.goal;
                self.ask(
                    Pending::Prepare(Box::new(prepared)),
                    &card.title,
                    &card.text,
                    &card.confirm,
                );
            }
        }
    }
    pub(super) fn approve_task(&mut self, permit: flight::Prepared) {
        match permit.approve(self.own()) {
            Err(e) => {
                self.task_goal.clear();
                self.toast(e);
            }
            Ok(f) => {
                self.flight = Some(f);
                self.task_mood = Mood::Looking;
                self.draft("");
                self.status = "Выполняю задачу. Остановить можно кнопкой «Стоп».".into();
                let escape = self.desktop.escape(true);
                if !escape {
                    self.toast("Esc доступен только в Atleyra. Используй кнопку «Стоп».");
                }
                self.sync_chat();
                self.place(false);
                self.dispatch.schedule(&self.tick, 15);
            }
        }
    }
    pub(super) fn poll_task(&mut self) {
        if self.flight.is_none() {
            if matches!(self.review, Some(Pending::Prepare(_))) {
                let own = self.own();
                if let Some(Pending::Prepare(p)) = &mut self.review
                    && !p.valid(&own)
                {
                    self.dismiss();
                    self.task_goal.clear();
                    self.toast("Окно изменилось. Выбери его заново.");
                }
            }
            return;
        }
        while let Some(event) = self.flight.as_ref().and_then(|f| match f.recv.try_recv() {
            Ok(event) => Some(event),
            Err(mpsc::TryRecvError::Disconnected) => {
                Some(flight::Event::Finish(Err("Задача прервана.")))
            }
            Err(_) => None,
        }) {
            match event {
                flight::Event::Status(text) => {
                    self.clear_glass();
                    self.task_mood = Mood::Looking;
                    self.status = text;
                }
                flight::Event::Waiting => {
                    self.clear_glass();
                    self.task_mood = Mood::Waiting;
                    self.status = "Жду изменения окна…".into();
                }
                flight::Event::Point(window, target, label) => {
                    self.task_mood = Mood::Acting;
                    self.status = label;
                    self.point(window, target);
                }
                flight::Event::Suggest(lines, schema) => {
                    self.clear_glass();
                    self.task_mood = Mood::Planning;
                    self.status = "Обдумываю следующий шаг…".into();
                    self.hardware.refresh(&self.packages);
                    let key = self.key().to_string();
                    if let Err(e) = self.brain.start(
                        &key,
                        lines,
                        self.hardware.clone(),
                        brain::Mode::Plan(schema),
                    ) && let Some(f) = &self.flight
                    {
                        f.advise(Err(e));
                    }
                }
                flight::Event::Review(id, card) => {
                    self.clear_glass();
                    self.ask(
                        Pending::NextStep(id),
                        &card.title,
                        &card.text,
                        &card.confirm,
                    );
                    self.focus(true);
                }
                flight::Event::Finish(result) => {
                    use flight::Outcome;
                    self.dismiss();
                    self.flight = None;
                    self.place(false);
                    self.desktop.escape(false);
                    if self.brain.busy() {
                        self.brain.stop();
                    }
                    self.clear_glass();
                    self.status.clear();
                    if matches!(result, Err(_) | Ok(Outcome::Clarify(_)))
                        && self.talk().get_draft().is_empty()
                    {
                        self.draft(&self.task_goal.clone());
                    }
                    self.task_goal.clear();
                    // No observations or task status are inserted into the dialogue model.
                    match result {
                        Ok(Outcome::Action(text)) => {
                            self.done_until = self.now + 1500;
                            self.toast(text);
                        }
                        Ok(Outcome::Model(text)) => self.toast(format!("Ответ модели · {text}")),
                        Ok(Outcome::Clarify(text)) => self.toast(text),
                        Err(error) => self.toast(error),
                    }
                }
            }
            self.sync_chat();
        }
    }
    pub(super) fn clear_glass(&mut self) {
        if let Some(g) = self.glass.take() {
            let _ = g.hide();
        }
    }
    fn point(&mut self, window: Area, target: Area) {
        self.clear_glass();
        if !self.desktop.composited || self.desktop.xwayland {
            return;
        }
        let Some(target) = window.intersect(target) else {
            return;
        };
        let Some(area) = self
            .desktop
            .areas
            .iter()
            .find(|r| {
                r.contains(
                    target.left + target.width / 2,
                    target.top + target.height / 2,
                )
            })
            .copied()
        else {
            return;
        };
        let Ok(g) = crate::create_window(crate::NativeKind::Pointer, Glass::new) else {
            return;
        };
        let scale = self.desktop.scale;
        g.set_point_x((target.left - area.left) as f32 / scale);
        g.set_point_y((target.top - area.top) as f32 / scale);
        g.set_box_w(target.width as f32 / scale);
        g.set_box_h(target.height as f32 / scale);
        if let Some(bounds) = self.bounds {
            let p = bounds.outer;
            g.set_start_x((p.left - area.left + 35) as f32 / scale);
            g.set_start_y((p.top - area.top + 27) as f32 / scale);
        }
        g.set_ink(self.host().get_accent());
        g.set_motion(self.orbi_motion());
        if g.show().is_err() {
            return;
        }
        let p = Placement {
            outer: area,
            scale,
            radius: 0,
            logical: (0, 0),
        };
        let weak = g.as_weak();
        let dispatch = self.dispatch.clone();
        let _ = slint::spawn_local(async move {
            if let Some(view) = weak.upgrade()
                && view.window().winit_window().await.is_ok()
                && let Ok(id) = desktop::id(view.window())
            {
                dispatch.queue(Signal::PointerReady(id, p));
            }
        });
        self.glass = Some(g);
    }
    pub(super) fn map_glass(&mut self, id: u32, p: Placement) {
        // A step can finish or be cancelled while the native window is
        // pending. Never make a late pointer visible over a subsequent step.
        let Some(g) = &self.glass else {
            return;
        };
        if desktop::id(g.window()).ok() != Some(id) {
            return;
        }
        if self.desktop.apply(g.window(), p, true).is_err() {
            self.clear_glass();
        } else {
            g.set_show_target(true);
        }
    }
}
