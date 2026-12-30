use super::*;

const LINKS: [&str; 8] = [
    "https://fxfd24.github.io/Melotte/",
    "https://github.com/fxfd24/Melotte",
    "https://github.com/fxfd24/Melotte/blob/main/SECURITY.md",
    "https://github.com/fxfd24/Melotte/security/advisories/new",
    "https://github.com/fxfd24/Melotte/blob/main/THIRD_PARTY.md",
    "https://open-meteo.com/",
    "https://www.geonames.org/",
    "https://obsproject.com/kb/window-capture-sources",
];
fn alnum(text: &str) -> String {
    text.to_lowercase()
        .chars()
        .filter(|c| c.is_alphanumeric())
        .collect()
}
impl App {
    pub(super) fn open_center(&mut self, section: Section) {
        if self.review.is_some() {
            self.focus(true);
            return;
        }
        if self.flight.is_some() || self.voice.is_some() {
            self.toast("Сначала останови текущую задачу.");
            return;
        }
        if section != Section::Shield {
            self.end_preview();
        }
        if section != Section::Updates {
            self.releases.zoom = false;
        }
        if self.center.is_none() {
            self.fold();
            let Ok(c) = crate::create_window(crate::NativeKind::Center, Center::new) else {
                self.toast("Не удалось создать окно настроек.");
                return;
            };
            self.dispatch.bind(c.global::<Host>(), Place::Center);
            self.dispatch.native(c.window(), Place::Center);
            if c.show().is_err() {
                self.toast("Не удалось открыть настройки.");
                return;
            }
            self.dispatch.mapped(&c, Place::Center);
            self.center = Some(c);
        }
        self.section = section;
        if section != Section::Appearance {
            self.weather.clear_search();
        }
        self.desk().unwrap().set_section(section as i32);
        self.sync_settings();
        self.update_transfer();
        match section {
            Section::Models => self.model_page(false),
            Section::Skills => self.skill_page(),
            Section::Appearance => self.update_weather(),
            Section::Shield => self.update_preview(),
            Section::Updates => self.update_news(),
            _ => {}
        }
        self.focus(true);
    }
    pub(super) fn close_center(&mut self) {
        if self.center.is_none() {
            return;
        }
        self.weather.clear_search();
        self.dismiss();
        self.end_preview();
        self.releases.zoom = false;
        if let Some(c) = self.center.take() {
            let _ = c.hide();
        }
        self.focused[Place::Center as usize] = false;
        self.hover_lock = self.hovering;
    }
    pub(super) fn center_window(&mut self, cmd: &str) {
        if let Some(c) = &self.center {
            match cmd {
                "close-center" if self.releases.zoom => {
                    self.releases.zoom = false;
                    self.update_news();
                }
                "close-center" => self.close_center(),
                "min-center" => {
                    c.window().with_winit_window(|w| w.set_minimized(true));
                }
                "move-center" => {
                    c.window().with_winit_window(|w| {
                        let _ = w.drag_window();
                    });
                }
                _ => {}
            }
        }
    }
    pub(super) fn link(&mut self, url: &str) {
        if let Err(e) = apps::link(url) {
            self.toast(e);
        }
    }
    pub(super) fn center_command(&mut self, cmd: &str, n: i32) {
        let Some(d) = self.desk() else {
            return;
        };
        let i = n as usize;
        match cmd {
            "link" => {
                if let Some(url) = LINKS.get(i) {
                    self.link(url);
                }
            }
            "filter" => {
                d.set_filter(n);
                self.model_page(true);
            }
            "models-page" => {
                d.set_page(d.get_page() + n);
                self.model_page(false);
            }
            "builtin" => self.select_brain(if i == 1 { "rules" } else { "mini" }),
            "model-action" => self.request_model(i, None),
            "model-info" => {
                if let Some(m) = catalog::ALL.get(i) {
                    let text = format!(
                        "{}\n{}\n\nРазмер {}. Память для контекста 4К около {}.\nЛицензия {}. Условия и исходные файлы доступны на Hugging Face.\n\nРевизия {}",
                        m.name,
                        m.id,
                        system::bytes(m.size()),
                        system::gb(m.need()),
                        m.license,
                        m.sha
                    );
                    self.ask(
                        Pending::ModelInfo(i),
                        "Источник и условия",
                        &text,
                        "Hugging Face ↗",
                    );
                }
            }
            "remove-model" => {
                if let Some(m) = catalog::ALL.get(i) {
                    self.ask(Pending::DeleteModel(i), "Удалить модель?", &format!("Удалю файлы {} и незавершённую загрузку. Если эта модель выбрана, вернусь к Aylbi Mini. Чаты останутся.", m.name), "Удалить");
                }
            }
            "ollama" => self.pick_brain(catalog::OLLAMA),
            "learn" => {
                self.chat.settings.learn_skills = !self.chat.settings.learn_skills;
                self.skills.break_chain();
            }
            "clear-skills" => self.ask(
                Pending::ClearSkills,
                "Очистить память?",
                "Удалю навыки и счётчики повторов. Если обучение включено, оно начнётся заново.",
                "Очистить",
            ),
            _ => {
                if let Some(s) = self.skills.items().get(i).cloned() {
                    match cmd {
                        "skill-plan" => self.review_skill(&s),
                        "rename" => self.input(Pending::Rename(i), "Переименовать навык", "От 2 до 40 символов. Подойдут буквы, цифры, дефис, пробел и %.", "Имя навыка", &s.name, "Сохранить"),
                        "skill-toggle" => {
                            self.skills.toggle(i);
                            self.save_skills();
                        }
                        "skill-delete" => self.ask(Pending::ForgetSkill(i), "Удалить навык?", &format!("«{}» исчезнет из списка. Эту последовательность больше не буду предлагать.", s.name), "Удалить"),
                        _ => {}
                    }
                }
            }
        }
    }
    pub(super) fn save_skills(&mut self) {
        let failed = self.vault.save_skills(&self.paths, &self.skills).is_err();
        if failed && !self.volatile_skills {
            self.toast("Навыки доступны только до выхода. Проверь хранилище ключей.");
        }
        self.volatile_skills = failed;
        self.skill_page();
    }
    // Let the caller keep a learning/storage notice visible instead of
    // replacing it immediately with a generic success message.
    pub(super) fn observe(&mut self, step: Step) -> bool {
        if !self.settings().learn_skills || self.vault.broken_skills {
            return false;
        }
        let volatile = self.volatile_skills;
        let learned = self.skills.observe(step, self.now, true);
        self.save_skills();
        if let Some(name) = learned {
            self.toast(format!(
                "Новый навык «{name}». План можно проверить в разделе «Навыки»."
            ));
            return true;
        }
        !volatile && self.volatile_skills
    }
    pub(super) fn skill_page(&self) {
        let Some(d) = self.desk() else {
            return;
        };
        d.set_skills(rows(self.skills.items().iter().enumerate().map(
            |(i, s)| {
                RowInfo {
                    title: s.name.as_str().into(),
                    detail: s.detail().into(),
                    value: if !s.enabled {
                        "Выключен"
                    } else {
                        "Островок"
                    }
                    .into(),
                    index: i as i32,
                    available: s.enabled,
                    ..Default::default()
                }
            },
        )));
        d.set_skill_status(if self.vault.broken_skills {
            "Файл недоступен. Проверь хранилище ключей. Исходная копия сохранена.".into()
        } else if self.volatile_skills {
            "Только до выхода. Хранилище ключей недоступно.".into()
        } else {
            format!(
                "Память навыков защищена ключом профиля. Повторяющихся команд и пар · {}",
                self.skills.patterns()
            )
            .into()
        });
    }
    pub(super) fn model_page(&mut self, reset: bool) {
        if self.section != Section::Models || self.center.is_none() {
            return;
        }
        self.hardware.refresh(&self.packages);
        let Some(d) = self.desk() else {
            return;
        };
        let h = &self.hardware;
        let filter = d.get_filter();
        let needle = alnum(&d.get_search());
        let suggested = catalog::recommend(h);
        let mut list = Vec::new();
        for (i, m) in catalog::ALL.iter().enumerate() {
            if !needle.is_empty()
                && !alnum(&format!(
                    "{}{}{}{}{}",
                    m.name,
                    m.key,
                    m.id,
                    m.license,
                    system::bytes(m.size())
                ))
                .contains(&needle)
            {
                continue;
            }
            if filter == 3 && !m.key.to_lowercase().contains("code") {
                continue;
            }
            let stored = m.state(&self.packages, h);
            let fits = h.gpu_fits(m.need()) || h.cpu_fits(m.need());
            let viable = fits && (stored.ready || stored.space(h));
            if (filter == 1 && !viable) || (filter == 2 && !stored.ready && stored.downloaded == 0)
            {
                continue;
            }
            let selected = self.key() == m.key && stored.ready;
            let recommended = suggested.is_some_and(|s| s.key == m.key);
            list.push((!selected, !recommended, m.size(), i, stored, viable));
        }
        list.sort_by_key(|v| (v.0, v.1, v.2));
        let pages = list.len().div_ceil(4).max(1) as i32;
        let page = if reset {
            0
        } else {
            d.get_page().clamp(0, pages - 1)
        };
        d.set_page(page);
        d.set_pages(pages);
        d.set_count(list.len() as i32);
        d.set_models(rows(list.into_iter().skip(page as usize * 4).take(4).map(
            |(other, not_rec, _, i, stored, fits)| {
                let m = &catalog::ALL[i];
                let line = format!(
                    "{}{}   /   {}",
                    if stored.ready {
                        "На диске · "
                    } else {
                        ""
                    },
                    system::bytes(m.size()),
                    m.license
                );
                let hint = if !stored.ready && !stored.space(h) {
                    "Мало места"
                } else {
                    h.fit(m.need())
                };
                let text = if !other {
                    "Выбрана"
                } else if self.lite() {
                    "В режиме Lite"
                } else if stored.ready {
                    "Выбрать"
                } else if stored.downloaded > 0 {
                    "Продолжить"
                } else {
                    "Скачать"
                };
                ModelRow {
                    index: i as i32,
                    name: m.name.as_str().into(),
                    detail: line.into(),
                    fit: hint.into(),
                    estimate: format!(
                        "{} {}",
                        if not_rec {
                            "Память ≈"
                        } else {
                            "Мой выбор ·"
                        },
                        system::gb(m.need())
                    )
                    .into(),
                    action: text.into(),
                    selected: !other,
                    viable: fits && !self.lite(),
                    present: stored.downloaded > 0 || stored.ready,
                    recommended: !not_rec,
                    ready: stored.ready,
                }
            },
        )));
        let graphics = if h.vram > 0. {
            format!("{} · {}", h.gpu, system::gb(h.vram))
        } else {
            format!("Процессор · {} потоков", h.threads)
        };
        d.set_hardware(format!("{graphics}   /   {} ОЗУ", system::gb(h.ram)).into());
        d.set_space(if self.lite() {
            "Большие модели недоступны в Lite. Выбери обычный режим работы.".into()
        } else {
            format!(
                "Свободно {}. Нажми на название модели, чтобы открыть источник и условия.",
                system::bytes(h.disk)
            )
            .into()
        });
    }
    pub(super) fn choose_brain(&mut self) {
        if self.busy() {
            self.toast("Сначала останови текущую задачу.");
            return;
        }
        let mut keys = vec!["mini".to_string(), "rules".into()];
        if !self.lite() {
            keys.extend(
                catalog::ALL
                    .iter()
                    .filter(|m| m.state(&self.packages, &self.hardware).ready)
                    .map(|m| m.key.clone()),
            );
            keys.push(catalog::OLLAMA.into());
        }
        let mut names = keys
            .iter()
            .map(|k| {
                format!(
                    "{}{}",
                    if k == self.key() { "✓   " } else { "" },
                    catalog::brain_name(k)
                )
            })
            .collect::<Vec<_>>();
        keys.push("catalog".into());
        names.push("Открыть каталог".into());
        self.choose(
            Pending::PickBrain(keys),
            "Смена модели",
            "Модели работают на этом компьютере.",
            names,
        );
    }
    pub(super) fn pick_brain(&mut self, key: &str) {
        match key {
            "catalog" => self.open_center(Section::Models),
            catalog::OLLAMA if self.lite() => self.open_center(Section::Performance),
            catalog::OLLAMA => self.ask(Pending::Ollama, "Подключить Ollama?", "Проверю наличие qwen3.5:4b в локальной Ollama на 127.0.0.1:11434. Для ответов передам ей вопрос и контекст текущего чата. Ничего не скачаю.", "Подключить"),
            _ => self.select_brain(key),
        }
    }
    pub(super) fn select_brain(&mut self, key: &str) {
        if self.lite() && catalog::neural(key) {
            self.toast("В Lite большие модели недоступны.");
            return;
        }
        if self.key() != key {
            self.abort_work();
            self.brain.stop();
            self.chat.clear();
            self.reset_handoff();
            self.suggestions.clear();
            self.talk().set_actions(false);
            self.chat.settings.brain = key.into();
            self.transcript(true);
            self.sync_chat();
        }
        self.sync_settings();
        self.model_page(true);
        self.toast(format!("Выбрана модель · {}", catalog::brain_name(key)));
    }
    pub(super) fn delete_model(&mut self, i: usize) {
        if self.job.is_some() {
            self.toast("Сначала останови загрузку.");
            return;
        }
        let Some(m) = catalog::ALL.get(i) else {
            return;
        };
        if m.key == self.settings().brain {
            self.select_brain("mini");
        }
        self.brain.stop();
        if let Err(e) = m.delete(&self.packages) {
            self.toast(e);
        } else {
            self.toast("Модель удалена.");
        }
        self.model_page(false);
    }
    pub(super) fn activate_model(&mut self, i: usize, q: Option<String>) {
        let Some(m) = catalog::ALL.get(i) else {
            return;
        };
        if self.lite() || !m.state(&self.packages, &self.hardware).ready {
            self.toast("Сначала установи модель в обычном режиме.");
            return;
        }
        self.select_brain(&m.key);
        self.changed();
        if let Some(q) = q
            && self.page == Page::Chat
            && self.center.is_none()
            && !self.busy()
        {
            self.reply(&q);
        }
    }
}
