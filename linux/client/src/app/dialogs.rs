//! A card owns its typed operation. Replacing or closing it revokes old events.
use super::*;
use tasks::LocalPlan;

pub(super) enum Pending {
    Local(LocalPlan),
    TaskTargets(flight::Selector),
    Prepare(Box<flight::Prepared>),
    NextStep(u64),
    City,
    Cities(Vec<atleyra_core::settings::City>),
    Notices,
    Extension,
    RevealNotices,
    SaveHistory(bool),
    DeleteThread(usize),
    Rename(usize),
    ForgetSkill(usize),
    ClearSkills,
    PickBrain(Vec<String>),
    ModelInfo(usize),
    UseModel(usize, Option<String>),
    Ollama,
    DeleteModel(usize),
    VoiceSetup,
    DeleteVoice,
    Download(Job),
    AutoUpdates,
    ApplyUpdate,
    Sources(Vec<target::Target>),
    Capture(target::Target),
    RelaxMasks,
    UndoMask,
    OpenOutput,
    Information,
}
impl App {
    fn present(&mut self, operation: Pending, mut info: Dialog) {
        if self.review.is_some() {
            return;
        }
        self.chat.interrupt();
        self.touring = None;
        self.sync_chat();
        self.talk().set_tools(false);
        self.keys.blur();
        self.token = self.token.checked_add(1).unwrap_or(1);
        info.token = self.token;
        info.critical = self.center.is_none()
            && self.page == Page::Chat
            && matches!(
                operation,
                Pending::Prepare(_)
                    | Pending::NextStep(_)
                    | Pending::Local(_)
                    | Pending::TaskTargets(_)
            );
        self.dispatch.review(self.token);
        if info.cancel.is_empty() {
            info.cancel = if matches!(operation, Pending::NextStep(_) | Pending::Prepare(_)) {
                "Стоп"
            } else if matches!(operation, Pending::Information) {
                "Закрыть"
            } else {
                "Отмена"
            }
            .into();
        }
        self.review = Some(operation);
        self.host().set_toast("".into());
        self.host().set_dialog(info);
        self.place(false);
        self.focus(false);
        self.dispatch.schedule(&self.tick, 25);
    }
    pub(super) fn ask(&mut self, pending: Pending, title: &str, text: &str, button: &str) {
        self.present(
            pending,
            Dialog {
                title: title.into(),
                body: text.into(),
                confirm: button.into(),
                ..Default::default()
            },
        );
    }
    pub(super) fn choose(
        &mut self,
        pending: Pending,
        title: &str,
        text: &str,
        options: Vec<String>,
    ) {
        self.present(
            pending,
            Dialog {
                title: title.into(),
                body: text.into(),
                options: strings(options),
                ..Default::default()
            },
        );
    }
    pub(super) fn input(
        &mut self,
        pending: Pending,
        title: &str,
        text: &str,
        hint: &str,
        initial: &str,
        button: &str,
    ) {
        self.present(
            pending,
            Dialog {
                title: title.into(),
                body: text.into(),
                hint: hint.into(),
                field: initial.into(),
                confirm: button.into(),
                ..Default::default()
            },
        );
    }
    pub(super) fn dismiss(&mut self) -> Option<Pending> {
        let action = self.review.take()?;
        self.keys = ReviewKeys::default();
        self.dispatch.review(0);
        self.host().set_dialog(Dialog::default());
        self.place(false);
        self.focus(false);
        Some(action)
    }
    pub(super) fn cancel_review(&mut self) {
        match self.dismiss() {
            Some(Pending::NextStep(_)) => self.stop(),
            Some(Pending::Prepare(_) | Pending::TaskTargets(_)) => {
                self.task_goal.clear();
                self.toast("Задача отменена.");
            }
            Some(Pending::OpenOutput) => self.update_preview(),
            _ => {}
        }
    }
    pub(super) fn option(&mut self, i: usize) {
        use slint::Model;
        if i >= self.host().get_dialog().options.row_count() {
            return;
        }
        match self.dismiss() {
            Some(Pending::TaskTargets(selector)) => self.prepare(selector, i),
            Some(Pending::Cities(cities)) => {
                if let Some(c) = cities.get(i) {
                    self.chat.settings.city = Some(c.clone());
                    self.chat.settings.view = View::Weather;
                    self.weather.reset();
                    self.forecast();
                    self.toast(format!("Погода · {}", c.name));
                }
            }
            Some(Pending::Sources(list)) => {
                if let Some(source) = list.get(i) {
                    self.request_capture(source.clone());
                }
            }
            Some(Pending::PickBrain(keys)) => {
                if let Some(key) = keys.get(i) {
                    self.pick_brain(key);
                }
            }
            Some(Pending::VoiceSetup) => match i {
                0 => self.voice(),
                1 => self.ask(Pending::DeleteVoice, "Удалить голосовой пакет?", "Уберу библиотеку Vosk и модель русского языка. Ручной ввод останется доступен.", "Удалить"),
                _ => {}
            },
            _ => {}
        }
    }
    pub(super) fn confirm(&mut self, token: i32, field: Option<String>) {
        let card = self.host().get_dialog();
        if self.token != token
            || self.review.is_none()
            || card.busy
            || card.confirm.is_empty()
            || card.hint.is_empty() == field.is_some()
        {
            return;
        }
        let Some(pending) = self.dismiss() else {
            return;
        };
        let field = field.unwrap_or_default();
        match pending {
            Pending::Local(plan) => self.execute(plan),
            Pending::Prepare(p) => self.approve_task(*p),
            Pending::NextStep(id) => {
                if let Some(f) = &self.flight {
                    f.approve(id);
                    self.status = "Проверяю состояние окна…".into();
                    self.sync_chat();
                }
            }
            Pending::City => {
                if !atleyra_core::settings::City::valid_query(&field) {
                    self.toast("Введи название города буквами. Например, Казань.");
                    return;
                }
                self.city_chat = true;
                self.search_city(&field);
                self.status = "Ищу город в Open-Meteo…".into();
                self.sync_chat();
            }
            Pending::Extension => match notices::install() {
                Ok(()) => self.ask(Pending::Information, "Расширение скопировано", "Войди в сеанс GNOME заново и включи Atleyra в «Расширениях». Затем вернись в настройки Atleyra и разреши приём. Приём пока выключен.", ""),
                Err(_) => self.toast("Расширение не установлено. Проверь каталог расширений GNOME."),
            },
            Pending::Notices => self.chat.settings.notices = true,
            Pending::RevealNotices => self.chat.settings.private = false,
            Pending::SaveHistory(on) => {
                let saved = if on {
                    self.vault.save_chats(&self.paths, &self.dialogues).is_ok()
                } else {
                    self.vault.clear_chats(&self.paths).is_ok()
                };
                if saved {
                    self.chat.settings.save_chats = on;
                } else {
                    self.toast("Настройка не изменена. Проверь хранилище ключей и права на папку профиля.");
                }
            }
            Pending::DeleteThread(i) => {
                self.dialogues.remove(i);
                self.save_chat();
                self.reset_chat();
            }
            Pending::Rename(i) => {
                if self.skills.rename(i, &field) {
                    self.save_skills();
                } else {
                    self.toast("Укажи уникальное имя от 2 до 40 символов. Подойдут буквы, цифры, дефис и пробел.");
                }
            }
            Pending::ForgetSkill(i) => {
                self.skills.remove(i);
                self.save_skills();
            }
            Pending::ClearSkills => {
                if self.vault.clear_skills(&self.paths).is_ok() {
                    self.skills = Book::default();
                    self.volatile_skills = false;
                    self.skill_page();
                } else {
                    self.toast("Не удалось удалить память навыков.");
                }
            }
            Pending::ModelInfo(i) => {
                if let Some(m) = catalog::ALL.get(i) {
                    self.link(&format!("https://huggingface.co/{}/tree/{}", m.id, m.sha));
                }
            }
            Pending::UseModel(i, q) => self.activate_model(i, q),
            Pending::Ollama => self.begin_job(Job::Ollama),
            Pending::DeleteModel(i) => self.delete_model(i),
            Pending::DeleteVoice => self.delete_voice(),
            Pending::Download(job) => self.begin_job(job),
            Pending::AutoUpdates => self.chat.settings.auto_updates = true,
            Pending::ApplyUpdate => self.apply_release(),
            Pending::Capture(source) => self.start_preview(capture::Source::Window(source)),
            Pending::RelaxMasks => self.set_cover_all(false),
            Pending::UndoMask => self.undo_mask(),
            Pending::OpenOutput => self.open_output(),
            Pending::Information | Pending::VoiceSetup | Pending::TaskTargets(_) | Pending::Cities(_) | Pending::Sources(_) | Pending::PickBrain(_) => {}
        }
    }
    pub(super) fn history_dialog(&mut self) {
        let on = !self.settings().save_chats;
        if on {
            self.ask(Pending::SaveHistory(true), "Сохранять чаты на ПК?", "Сохраню до 24 разговоров, до 80 сообщений в каждом. История будет зашифрована с помощью ключа в хранилище текущего пользователя. Черновики и наблюдения за окнами в историю не входят.", "Сохранять");
        } else {
            self.ask(
                Pending::SaveHistory(false),
                "Отключить сохранение?",
                "Удалю зашифрованную историю с диска. До выхода из Atleyra чаты останутся в памяти.",
                "Удалить и отключить",
            );
        }
    }
    pub(super) fn city_dialog(&mut self) {
        self.input(Pending::City, "Погода на островке", "Отправлю введённое название в Open-Meteo. После выбора города буду запрашивать погоду каждые 30 минут по округлённым координатам. Геолокация не нужна.", "Название города", "", "Найти");
    }
}
