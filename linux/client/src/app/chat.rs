use super::*;
use atleyra_core::{coach::Answer, commands, dialogue::MAX_TEXT, markup, task};
use i_slint_core::styled_text::{StyledText, get_raw_text};
use slint::Model;

pub(super) struct Generation {
    question: String,
    partial: String,
}
#[derive(Clone)]
pub(super) enum Suggestion {
    Model(usize, String),
    Page(Section),
    Setup,
}
impl Suggestion {
    fn label(&self) -> String {
        match self {
            Self::Model(i, _) => {
                let m = &catalog::ALL[*i];
                format!("{} · {}", m.name, system::bytes(m.size()))
            }
            Self::Page(p) => p.title().into(),
            Self::Setup => "Настроить Atleyra".into(),
        }
    }
}

// Re-encode *only* styles recognised by core. Never parse markup from the
// untrusted response directly in the GUI. A malformed style falls back to text.
fn formatted(row: &markup::Row) -> Option<StyledText> {
    if row.code
        || !row
            .spans
            .iter()
            .any(|s| s.strong || s.emphasis || s.code || s.strike)
    {
        return None;
    }
    let mut trusted = String::new();
    for span in &row.spans {
        let mut text = String::new();
        for c in span.text.chars() {
            if c.is_ascii_punctuation() {
                text.push('\\');
            }
            text.push(c);
        }
        if span.code && !span.text.contains('`') {
            text = format!("`{}`", span.text);
        }
        if span.strong {
            text = format!("**{text}**");
        }
        if span.emphasis {
            text = format!("*{text}*");
        }
        if span.strike {
            text = format!("~~{text}~~");
        }
        trusted.push_str(&text);
    }
    let styled = StyledText::parse(&trusted).ok()?;
    // Punctuation and nested emphasis may change meaning when markdown is
    // parsed twice. Preserve the exact words even if styling has to be dropped.
    (get_raw_text(&styled) == row.text).then_some(styled)
}
fn message(s: &str, identifier: i32, user: bool, rich: bool) -> MessageView {
    let mut paragraphs = Vec::new();
    if rich {
        for row in markup::rows(s) {
            let style = formatted(&row);
            paragraphs.push(Paragraph {
                text: row.text.into(),
                code: row.code,
                depth: row.depth.min(4) as i32,
                heading: row.strong,
                rich: style.is_some(),
                formatted: style.unwrap_or_default(),
            });
        }
    }
    if paragraphs.is_empty() {
        paragraphs.push(Paragraph {
            text: s.into(),
            ..Default::default()
        });
    }
    MessageView {
        user,
        caption: if user { "Вы" } else { "Айлби" }.into(),
        identifier,
        copyable: identifier >= 0,
        paragraphs: rows(paragraphs),
    }
}
impl App {
    pub(super) fn transcript(&mut self, scroll: bool) {
        let t = self.dialogues.current();
        let mut messages = Vec::with_capacity(t.turns.len() * 2 + 2);
        for (i, pair) in t.turns.iter().enumerate() {
            messages.push(message(&pair.question, 2 * i as i32, true, false));
            messages.push(message(
                &pair.answer,
                2 * i as i32 + 1,
                false,
                pair.origin == Origin::Model,
            ));
        }
        if let Some(g) = &self.generation {
            messages.push(message(&g.question, -1, true, false));
            messages.push(message(
                if g.partial.is_empty() {
                    "…"
                } else {
                    &g.partial
                },
                -1,
                false,
                true,
            ));
        }
        self.live_messages = Rc::new(VecModel::from(messages));
        self.talk().set_messages(self.live_messages.clone().into());
        self.choices();
        if scroll {
            self.ui.invoke_bottom();
        }
    }
    fn choices(&self) {
        let labels = self
            .chat
            .choices
            .iter()
            .map(|c| c.label.clone())
            .chain(self.suggestions.iter().map(Suggestion::label));
        self.talk().set_choices(strings(labels));
    }
    pub(super) fn save_chat(&mut self) {
        if self.settings().save_chats
            && self.vault.save_chats(&self.paths, &self.dialogues).is_err()
        {
            self.toast("История не записана. Проверь доступ к хранилищу ключей и размер истории.");
        }
    }
    fn say(&mut self, question: &str, answer: &str, origin: Origin) {
        self.dialogues.add(question, answer, origin);
        self.save_chat();
        self.sync_chat();
        self.transcript(true);
    }
    pub(super) fn reset_handoff(&mut self) {
        self.handoff = None;
        self.talk().set_handoff("".into());
    }
    fn offer(&mut self, q: &str) {
        self.handoff = Some((q.to_owned(), self.now + 120_000));
        self.talk().set_handoff(q.into());
    }
    pub(super) fn begin_chat(&mut self) {
        if !self.busy() && self.talk().get_draft().is_empty() {
            self.chat.open(self.orbi_motion());
            if self.chat.tour.is_some() {
                self.touring = Some(self.now + 4200);
            }
        }
    }
    pub(super) fn sync_chat(&self) {
        let t = self.talk();
        let recording = self.voice.is_some();
        let status = if recording {
            "Диктовка"
        } else if let Some(g) = &self.generation {
            if g.partial.is_empty() {
                "Думаю…"
            } else {
                "Пишу…"
            }
        } else if self.flight.is_some() {
            "Работаю…"
        } else if t.get_actions() {
            "Действия"
        } else if self.lite() {
            "Lite"
        } else if catalog::neural(self.key()) {
            "Локально"
        } else {
            "Готов"
        };
        t.set_status(status.into());
        t.set_listening(recording);
        t.set_goal(
            if self.flight.is_some() {
                self.task_goal.as_str()
            } else {
                ""
            }
            .into(),
        );
        t.set_step(self.chat.tour.map_or(-1, |i| i as i32));
        t.set_busy(self.busy());
        t.set_detail(
            if !self.status.is_empty() {
                self.status.as_str()
            } else if t.get_actions() {
                "Одна задача в одном окне. Проверь план до запуска. Esc отменяет."
            } else {
                ""
            }
            .into(),
        );
        let mood = if recording {
            Mood::Listening
        } else if let Some(g) = &self.generation {
            if g.partial.is_empty() {
                Mood::Planning
            } else {
                Mood::Writing
            }
        } else if self.flight.is_some() {
            self.task_mood
        } else if self.chat.tour.is_some() {
            Mood::Looking
        } else if self.now < self.done_until {
            Mood::Done
        } else {
            Mood::Ready
        };
        self.ui.global::<Host>().set_mood(mood);
    }
    pub(super) fn tour_tick(&mut self) {
        if self.done_until != 0 && self.now >= self.done_until {
            self.done_until = 0;
            self.sync_chat();
        }
        if self
            .handoff
            .as_ref()
            .is_some_and(|(_, until)| self.now >= *until)
        {
            self.reset_handoff();
        }
        if self.touring.is_some_and(|t| self.now >= t)
            && self.chat.tour.is_some()
            && self.orbi_motion()
            && !self.talk().get_paused()
        {
            self.chat_command("next", 0);
        }
    }
    fn threads(&self) {
        self.talk()
            .set_threads(rows(self.dialogues.threads.iter().enumerate().map(
                |(i, thread)| RowInfo {
                    title: thread.title().into(),
                    index: i as i32,
                    available: true,
                    ..Default::default()
                },
            )));
    }
    pub(super) fn reset_chat(&mut self) {
        self.reset_handoff();
        self.chat.clear();
        self.suggestions.clear();
        self.status.clear();
        self.talk().set_actions(false);
        self.talk().set_history(false);
        self.talk().set_tools(false);
        self.talk()
            .set_draft(self.dialogues.current().draft.as_str().into());
        self.sync_chat();
        self.transcript(true);
        self.focus(false);
    }
    fn copy(&mut self, id: usize) {
        let Some(p) = self.dialogues.current().turns.get(id / 2) else {
            return;
        };
        let text = if id.is_multiple_of(2) {
            p.question.clone()
        } else if p.origin == Origin::Model {
            markup::plain(&p.answer)
        } else {
            p.answer.clone()
        };
        if self.clipboard.is_none() {
            self.clipboard = x11_clipboard::Clipboard::new().ok();
        }
        let copied = self.clipboard.as_ref().is_some_and(|clip| {
            let a = &clip.setter.atoms;
            clip.store(a.clipboard, a.utf8_string, text).is_ok()
        });
        self.toast(if copied {
            "Скопировано"
        } else {
            "Буфер обмена недоступен."
        });
    }
    pub(super) fn chat_command(&mut self, cmd: &str, n: i32) {
        if self.busy() && !matches!(cmd, "edited" | "copy" | "tools") {
            return;
        }
        let i = n as usize;
        match cmd {
            "tools" => {
                let show = !self.talk().get_tools();
                self.chat.interrupt();
                self.talk().set_tool_index(0);
                self.talk().set_tools(show);
            }
            "history" => {
                self.chat.interrupt();
                self.reset_handoff();
                self.talk().set_history(!self.talk().get_history());
                self.threads();
            }
            "new-chat" => {
                self.dialogues.new_chat();
                self.reset_chat();
            }
            "thread" if self.dialogues.select(i) => self.reset_chat(),
            "remove-thread" if i < self.dialogues.threads.len() => self.ask(
                Pending::DeleteThread(i),
                "Удалить разговор?",
                "Удалю выбранный разговор из истории на этом компьютере. Другие чаты останутся.",
                "Удалить",
            ),
            "save-chats" => self.history_dialog(),
            "edited" => {
                self.dialogues.draft(&self.talk().get_draft());
                self.chat.interrupt();
                self.touring = None;
                self.hover_open = false;
                self.blur_at = None;
                if !self.busy() {
                    self.status.clear();
                }
                self.sync_chat();
                return;
            }
            "tour" => {
                self.talk().set_tools(false);
                self.talk().set_history(false);
                self.suggestions.clear();
                self.reset_handoff();
                self.chat.start_tour();
                self.talk().set_paused(false);
                self.touring = Some(self.now + 4200);
            }
            "next" => {
                self.chat.next_step();
                self.touring = self.chat.tour.map(|_| self.now + 4200);
            }
            "end-tour" => {
                self.chat.interrupt();
                self.touring = None;
            }
            "pause-tour" => {
                self.talk().set_paused(!self.talk().get_paused());
                self.touring = Some(self.now + 4200);
            }
            "choice" => {
                if let Some(choice) = self.chat.choices.get(i) {
                    let label = choice.label.clone();
                    let result = self.chat.choose(i, self.env());
                    self.consume(&label, result);
                } else if let Some(p) = self
                    .suggestions
                    .get(i.saturating_sub(self.chat.choices.len()))
                    .cloned()
                {
                    self.suggestions.clear();
                    self.choices();
                    match p {
                        Suggestion::Page(page) => self.open_center(page),
                        Suggestion::Setup => {
                            let a = self.chat.show(Menu::Setup, self.env());
                            self.consume("Настроить Atleyra", a);
                        }
                        Suggestion::Model(index, q) => self.request_model(index, Some(q)),
                    }
                }
                return;
            }
            "copy" => {
                self.copy(i);
                return;
            }
            "handoff" => {
                let Some((question, until)) = self.handoff.as_ref() else {
                    return;
                };
                if self.now >= *until
                    || self.page != Page::Chat
                    || self.talk().get_history()
                    || self.talk().get_actions()
                    || self
                        .dialogues
                        .current()
                        .turns
                        .last()
                        .is_none_or(|last| last.question != *question)
                {
                    self.reset_handoff();
                    return;
                }
                let draft = self.talk().get_draft();
                if !draft.is_empty() && draft.as_str() != question {
                    self.status =
                        "В поле уже есть текст. Сохрани его перед переносом вопроса.".into();
                } else {
                    let original = question.clone();
                    self.reset_handoff();
                    self.talk().set_actions(true);
                    self.draft(&original);
                    self.status = "Проверь задачу. Enter начнёт выбор программы.".into();
                }
            }
            _ => {}
        }
        self.sync_chat();
        if self.review.is_none() && self.page == Page::Chat {
            self.focus(false);
        }
    }
    pub(super) fn draft(&mut self, s: &str) {
        self.dialogues.draft(s);
        self.talk()
            .set_draft(self.dialogues.current().draft.as_str().into());
    }
    pub(super) fn submit(&mut self, text: &str, tip: bool) {
        if self.busy() || self.page != Page::Chat || self.talk().get_history() {
            return;
        }
        let q = text.trim();
        if q.is_empty() {
            return;
        }
        if q.chars().count() > MAX_TEXT {
            self.toast("Сообщение длиннее 16 384 символов. Раздели его на части.");
            return;
        }
        self.chat.interrupt();
        self.suggestions.clear();
        self.status.clear();
        self.reset_handoff();
        self.touring = None;
        self.talk().set_tools(false);
        if tip {
            self.talk().set_actions(false);
        }
        if self.talk().get_actions() {
            self.sync_chat();
            self.request_task(q);
            return;
        }
        if !tip
            && self.chat.choices.is_empty()
            && let Some(skill) = self.skills.lookup(q).cloned()
        {
            self.review_skill(&skill);
            return;
        }
        let result = self.chat.answer(q, self.env());
        // A suggestion is independent of the text being edited. For a typed
        // action, keep the exact draft until the user accepts the review.
        let reviewed = matches!(&result.effect, Effect::Review(c)
            if !matches!(c, Command::Time | Command::Widget(_)));
        if !tip && !reviewed {
            self.draft("");
        }
        self.consume(q, result);
    }
    fn consume(&mut self, q: &str, answer: Answer) {
        self.reset_handoff();
        self.suggestions.clear();
        self.status.clear();
        let mut text = answer.text;
        self.choices();
        match answer.effect {
            Effect::None => {}
            Effect::Center(section) => self.open_center(section),
            Effect::ChooseCity => self.city_dialog(),
            Effect::Widget(w) => self.widget(w),
            Effect::Pin(value) => {
                self.pinned = value;
                self.sync_settings();
                text = if value {
                    "Закрепил панель."
                } else {
                    "Снял закрепление."
                }
                .into();
            }
            Effect::AutoStart(value) => {
                if self.set_auto(value) {
                    text = if value {
                        "Автозапуск включён."
                    } else {
                        "Автозапуск выключен."
                    }
                    .into();
                }
            }
            Effect::History => self.chat_command("history", 0),
            Effect::SaveChats => self.history_dialog(),
            Effect::CheckUpdates => {
                self.open_center(Section::Updates);
                self.check_updates(true);
            }
            Effect::ShowVoice => self.voice_dialog(),
            Effect::CheckSystem => {
                self.stats.refresh();
                self.hardware.refresh(&self.packages);
                text = format!(
                    "В памяти занято {}. Свободно {}. Потоков процессора {}. На диске доступно {}. Посмотри, какие приложения сейчас заняты, в системном мониторе Ubuntu. Я не закрываю программы.",
                    self.stats.ram,
                    system::gb(self.hardware.free),
                    self.hardware.threads,
                    system::bytes(self.hardware.disk)
                );
                if let Some(command) = self.stats.cpu {
                    text.push_str(&format!("\nЗагрузка процессора {command}%."));
                }
                self.suggestions
                    .push(Suggestion::Page(Section::Performance));
            }
            Effect::Website(url) => self.link(url),
            Effect::Review(Command::Time) => {
                text = format!("Сейчас {}.", self.ui.global::<Host>().get_time())
            }
            Effect::Review(Command::Widget(w)) => self.widget(w),
            Effect::Review(cmd) => self.review_command(cmd),
            Effect::ModelReply => {
                self.reply(q);
                return;
            }
            Effect::OfferAction if self.key() == "rules" && task::Shortcut::parse(q).is_some() => {
                self.draft(q);
                self.request_task(q);
            }
            Effect::OfferAction => {
                text = "Чтобы работать в программе, перенеси запрос в «Действия». Проверь выбранное окно и задачу. Ничего не запустится без подтверждения.".into();
                self.offer(q);
            }
            Effect::SuggestModel => text = self.recommend(q),
        }
        if self.chat.tour.is_some() {
            self.touring = Some(self.now + 4200);
            self.talk().set_paused(false);
        }
        if !text.is_empty() {
            self.say(q, &text, Origin::Guide);
        } else {
            self.sync_chat();
        }
        if self.review.is_none() && self.page == Page::Chat {
            self.focus(false);
        }
    }
    fn recommend(&mut self, q: &str) -> String {
        if self.lite() {
            self.suggestions = vec![Suggestion::Page(Section::Performance), Suggestion::Setup];
            return "В Lite я настраиваю Atleyra и понимаю короткие команды. Для свободного разговора нужна обычная версия и локальная модель.".into();
        }
        self.hardware.refresh(&self.packages);
        let h = &self.hardware;
        let fits = |m: &catalog::Model| h.cpu_fits(m.need()) || h.gpu_fits(m.need());
        let installed = catalog::ALL
            .iter()
            .enumerate()
            .find(|(_, m)| fits(m) && m.state(&self.packages, h).ready);
        let mut answer = "Для свободного разговора нужна локальная модель. Можешь подобрать её в каталоге или настроить Atleyra.".to_string();
        if let Some((i, m)) = installed {
            self.suggestions.push(Suggestion::Model(i, q.to_string()));
            answer = format!(
                "На этом компьютере уже есть {}. Выбери её, чтобы задать свой вопрос.",
                m.name
            );
        } else if let Some(m) = catalog::recommend(h)
            && let Some(i) = catalog::ALL.iter().position(|v| v.key == m.key)
        {
            answer = format!(
                "Для свободного разговора нужна локальная модель. По памяти подходит {}. Перед загрузкой покажу размер и условия. Вопрос останется на этом компьютере.",
                m.name
            );
            self.suggestions.push(Suggestion::Model(i, q.to_string()));
        }
        self.suggestions
            .extend([Suggestion::Page(Section::Models), Suggestion::Setup]);
        answer
    }
    pub(super) fn widget(&mut self, w: Widget) {
        match w {
            Widget::Settings => self.options(),
            Widget::Player => self.widgets(0, false),
            Widget::Timer | Widget::Stopwatch => {
                self.widgets(1, false);
                self.dash().set_watch(w == Widget::Stopwatch);
            }
            Widget::Shelf => self.widgets(2, false),
            Widget::System => self.widgets(3, false),
        }
    }
    pub(super) fn reply(&mut self, q: &str) {
        if self.busy() {
            return;
        }
        let key = self.key().to_owned();
        let messages = self.dialogues.current().context(q);
        self.hardware.refresh(&self.packages);
        if let Err(e) = self
            .brain
            .start(&key, messages, self.hardware.clone(), brain::Mode::Chat)
        {
            self.draft(q);
            self.toast(e);
            return;
        }
        self.generation = Some(Generation {
            question: q.to_string(),
            partial: String::new(),
        });
        self.status = "Подключаю модель на этом ПК…".into();
        self.sync_chat();
        self.transcript(true);
        self.dispatch.schedule(&self.tick, 25);
    }
    pub(super) fn voice_ready(&self) -> bool {
        catalog::voice(&self.packages)
            .iter()
            .all(|asset| asset.present())
    }
    pub(super) fn voice(&mut self) {
        if let Some(v) = &self.voice {
            v.finish();
            return;
        }
        if self.busy() {
            return;
        }
        self.chat.clear();
        self.touring = None;
        self.suggestions.clear();
        self.choices();
        self.reset_handoff();
        self.sync_chat();
        if !self.voice_ready() {
            self.voice_dialog();
            return;
        }
        self.status = "Подключаю распознавание речи на этом ПК…".into();
        self.voice = Some(voice::Session::start(self.packages.clone()));
        self.sync_chat();
    }
    pub(super) fn poll_ai(&mut self) {
        while let Some(event) = self.voice.as_ref().and_then(|v| v.recv.try_recv().ok()) {
            match event {
                voice::Event::Listening => {
                    self.status =
                        "Слушаю до 12 секунд. Нажми микрофон ещё раз, чтобы закончить.".into()
                }
                voice::Event::Decoding => self.status = "Распознаю речь на этом ПК…".into(),
                voice::Event::Done(result) => {
                    self.voice = None;
                    self.status.clear();
                    match result {
                        Ok(s) => {
                            let mut draft = self.talk().get_draft().to_string();
                            if !draft.is_empty() && !draft.ends_with(char::is_whitespace) {
                                draft.push(' ');
                            }
                            draft.push_str(&s);
                            self.draft(&draft);
                        }
                        Err(e) => self.toast(e),
                    }
                    self.focus(false);
                }
            }
            self.sync_chat();
        }
        while let Some(event) = self.brain.poll() {
            match event {
                brain::Progress::Status(s) => {
                    self.status = s.into();
                    self.sync_chat();
                }
                brain::Progress::Partial(text) if self.generation.is_some() => {
                    let follow = self.ui.invoke_following();
                    let view = message(&text, -1, false, true);
                    if let Some(g) = &mut self.generation {
                        g.partial = text;
                    }
                    if self.live_messages.row_count() > 0 {
                        self.live_messages
                            .set_row_data(self.live_messages.row_count() - 1, view);
                    }
                    self.status.clear();
                    self.sync_chat();
                    if follow {
                        self.ui.invoke_bottom();
                    }
                }
                brain::Progress::Partial(_) => {}
                brain::Progress::End(result) => {
                    if let Some(f) = &self.flight {
                        f.advise(result);
                        continue;
                    }
                    self.status.clear();
                    if let Some(g) = self.generation.take() {
                        let follow = self.ui.invoke_following();
                        match result {
                            Ok(answer) => {
                                if commands::can_offer_task(&g.question) {
                                    self.offer(&g.question);
                                }
                                self.done_until = self.now + 1500;
                                self.dialogues.add(&g.question, &answer, Origin::Model);
                            }
                            Err(e) => {
                                self.dialogues.add(&g.question, e, Origin::Interrupted);
                                if self.talk().get_draft().is_empty() {
                                    self.draft(&g.question);
                                }
                            }
                        }
                        self.save_chat();
                        self.sync_chat();
                        self.transcript(follow);
                    }
                }
            }
        }
    }
    pub(super) fn abort_work(&mut self) {
        if self.weather.searching(weather::Search::Chat) {
            self.weather.clear_search();
        }
        self.desktop.escape(false);
        if let Some(v) = self.voice.take() {
            v.abort();
            std::thread::spawn(move || drop(v));
        }
        if let Some(f) = self.flight.take() {
            f.stop();
            if self.talk().get_draft().is_empty() {
                self.draft(&self.task_goal.clone());
            }
            self.place(false);
        }
        if self.brain.busy() {
            self.brain.stop();
        }
        self.task_goal.clear();
        self.status.clear();
        self.clear_glass();
        if let Some(g) = self.generation.take() {
            let mut answer = g.partial;
            if !answer.is_empty() {
                answer.push_str("\n\n");
            }
            answer.push_str("Ответ остановлен.");
            self.say(&g.question, &answer, Origin::Interrupted);
        }
        self.sync_chat();
    }
    pub(super) fn stop(&mut self) {
        let task = self.flight.is_some();
        self.abort_work();
        if task {
            self.toast("Задача остановлена. Черновик мог остаться в программе.");
        }
        if self.page == Page::Chat {
            self.focus(false);
        }
    }
}
#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn no_active_links_or_raw_html() {
        let m = message(
            "# Проверка\n\n**текст** 2 * 3\n\n[сайт](https://example.test/) `данные`\n<script>тест</script>",
            3,
            false,
            true,
        );
        assert!(m.paragraphs.row_count() >= 3);
        assert!(!m.paragraphs.iter().any(|p| p.text.contains("https://")));
        assert!(m.paragraphs.iter().any(|p| p.rich));
    }
    #[test]
    fn styled_list_keeps_every_word() {
        let m = message(
            "## Цвет неба\n\n- **Свет** рассеивается в воздухе.\n- Синий виден лучше.",
            1,
            false,
            true,
        );
        assert_eq!(m.paragraphs.row_count(), 3);
        let p = m.paragraphs.row_data(1).unwrap();
        assert!(p.rich);
        assert_eq!(get_raw_text(&p.formatted), "• Свет рассеивается в воздухе.");
    }
}
