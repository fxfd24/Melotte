//! Network I/O is explicit, off the UI thread, bounded and cancellable.
//! Finishing a download never launches its contents.
use super::*;
use atleyra_core::settings::City;
use transfer::Result;

const SIX_HOURS: u64 = 6 * 60 * 60 * 1000;
#[derive(Clone)]
pub(super) enum Job {
    Model(usize, Option<String>),
    Voice,
    Ollama,
    Check(bool),
    Update,
    Apply,
    Art(usize),
}
pub(super) enum Payload {
    Ready,
    Release(Box<update::Release>),
    Path(PathBuf),
    Images(Vec<Vec<u8>>),
}
pub(super) enum Worker {
    Machine(Hardware),
    Motion(bool),
    Notices(bool),
    Files(Option<Vec<PathBuf>>),
    FileDone(Option<String>),
    Cities(u64, Option<Vec<City>>),
    Forecast(u64, Option<weather::Forecast>),
    Progress(u64, u64),
    Done(Result<Payload>),
}
pub(super) struct Transfer {
    pub cancel: Cancel,
    job: Job,
    title: String,
    progress: f32,
    worker: std::thread::JoinHandle<()>,
}
impl Transfer {
    pub(super) fn entering_lite(&self) {
        if matches!(self.job, Job::Model(..) | Job::Ollama) {
            self.cancel.stop();
        }
    }
}
#[derive(Default)]
pub(super) struct Updates {
    pub next: u64,
    pub zoom: bool,
    release: Option<update::Release>,
    fetched: bool,
    status: String,
    number: usize,
    frames: Vec<Image>,
    frame: usize,
    paused: bool,
    last: u64,
}
impl Updates {
    fn news(&self) -> &update::News {
        self.release
            .as_ref()
            .filter(|r| r.available())
            .map_or(&update::INSTALLED, |r| &r.notes)
    }
    fn available(&self) -> bool {
        self.release.as_ref().is_some_and(|r| r.available())
    }
}
fn installed(paths: &Paths) -> bool {
    std::env::current_exe().ok().as_deref() == Some(Installer::new(paths, update::LITE).binary())
}
fn save_to(version: &str) -> Result<PathBuf> {
    use std::os::unix::ffi::OsStringExt;
    let input = std::process::Command::new("/usr/bin/zenity")
        .args([
            "--file-selection",
            "--save",
            "--title=Сохранить переносную версию Atleyra",
            &format!(
                "--filename=Atleyra{}-{version}",
                if update::LITE { "-Lite" } else { "" }
            ),
        ])
        .output()
        .map_err(|_| "Для выбора файла нужен zenity.")?;
    if !input.status.success() {
        return Err(transfer::STOP);
    }
    let path = PathBuf::from(std::ffi::OsString::from_vec(
        input
            .stdout
            .strip_suffix(b"\n")
            .unwrap_or(&input.stdout)
            .to_vec(),
    ));
    if !path.is_absolute() || path.exists() {
        return Err("Укажи новое имя файла.");
    }
    Ok(path)
}
fn news_picture(bytes: &[u8]) -> Option<Image> {
    let mut reader = image::ImageReader::new(std::io::Cursor::new(bytes))
        .with_guessed_format()
        .ok()?;
    let mut limits = image::Limits::default();
    limits.max_alloc = Some(48 * 1024 * 1024);
    limits.max_image_width = Some(2560);
    limits.max_image_height = Some(1920);
    reader.limits(limits);
    let frame = reader.decode().ok()?.thumbnail(960, 720).into_rgba8();
    Some(bitmap(&frame, frame.width(), frame.height()))
}
impl App {
    pub(super) fn worker(&self, task: impl FnOnce() -> Worker + Send + 'static) {
        let send = self.send.clone();
        std::thread::spawn(move || {
            let _ = send.send(task());
        });
    }
    pub(super) fn probe(&self) {
        let mut h = self.hardware.clone();
        self.worker(move || {
            h.adapters();
            Worker::Machine(h)
        });
    }
    pub(super) fn poll_workers(&mut self) {
        while let Ok(event) = self.work.try_recv() {
            match event {
                Worker::Machine(h) => {
                    self.hardware.gpu = h.gpu;
                    self.hardware.vram = h.vram;
                    self.model_page(false);
                }
                Worker::Motion(on) => {
                    if self.system_motion != on {
                        self.system_motion = on;
                        self.sync_settings();
                    }
                }
                Worker::Notices(active) => {
                    if self.settings().notices {
                        if active {
                            self.notices = None;
                            self.notices = notices::Notices::start(self.settings().private).ok();
                        }
                        if self.notices.is_none() {
                            self.chat.settings.notices = false;
                            self.toast(
                                "Приём выключен. Включи расширение Atleyra для GNOME 46 и повтори.",
                            );
                        }
                        self.sync_settings();
                    }
                }
                Worker::Cities(id, result) => {
                    self.weather.found(id, result);
                    self.update_weather();
                    if self.city_chat && !self.weather.pending() {
                        self.city_chat = false;
                        self.status.clear();
                        self.sync_chat();
                        if self.page == Page::Chat
                            && self.center.is_none()
                            && self.review.is_none()
                            && !self.busy()
                        {
                            if self.weather.choices.is_empty() {
                                self.toast(self.weather.status.clone());
                            } else {
                                let labels = self
                                    .weather
                                    .choices
                                    .iter()
                                    .map(|c| c.name.clone())
                                    .collect();
                                self.choose(
                                    Pending::Cities(self.weather.choices.clone()),
                                    "Выбери город",
                                    "После выбора включу погоду на островке.",
                                    labels,
                                );
                            }
                        }
                    }
                }
                Worker::Forecast(id, r) => {
                    self.weather.finish(id, r);
                    self.update_weather();
                }
                Worker::Files(files) => {
                    self.picking_file = false;
                    match files {
                        Some(paths) => self.add_files(paths),
                        None => self.toast("Не удалось открыть выбор файлов. Перетащи файлы на островок или установи zenity."),
                    }
                }
                Worker::FileDone(error) => {
                    self.dragging_file = None;
                    if let Some(e) = error {
                        self.toast(e);
                    }
                }
                Worker::Progress(done, total) => {
                    if let Some(t) = &mut self.job {
                        t.progress = (done as f32 / total.max(1) as f32).clamp(0., 1.);
                        self.update_transfer();
                    }
                }
                Worker::Done(result) => self.end_job(result),
            }
        }
        if self.settings().auto_updates && self.now >= self.releases.next && self.job.is_none() {
            self.check_updates(false);
        }
        if self.section == Section::Updates
            && self.center.is_some()
            && self.animate()
            && !self.releases.paused
            && self.releases.frames.len() > 1
            && self.now >= self.releases.last + 160
        {
            self.releases.last = self.now;
            self.releases.frame = (self.releases.frame + 1) % self.releases.frames.len();
            self.update_news();
        }
    }
    pub(super) fn request_model(&mut self, i: usize, q: Option<String>) {
        if self.lite() {
            self.open_center(Section::Performance);
            return;
        }
        let Some(m) = catalog::ALL.get(i) else {
            return;
        };
        self.hardware.refresh(&self.packages);
        let h = &self.hardware;
        if !h.gpu_fits(m.need()) && !h.cpu_fits(m.need()) {
            self.toast("Недостаточно памяти. Выбери модель поменьше.");
            return;
        }
        let local = m.state(&self.packages, h);
        if local.ready {
            if q.is_none() {
                self.activate_model(i, None);
            } else {
                self.ask(
                    Pending::UseModel(i, q),
                    "Использовать модель?",
                    &format!(
                        "Выберу {} и передам ей твой вопрос на этом компьютере.",
                        m.name
                    ),
                    "Выбрать",
                );
            }
            return;
        }
        if !local.space(h) {
            self.toast("Недостаточно места для загрузки.");
            return;
        }
        if self.job.is_some() {
            self.toast("Сначала заверши или останови текущую загрузку.");
            return;
        }
        let text = format!(
            "{} · {}\n{}\n\nМодель с Hugging Face и движок llama.cpp с GitHub. Осталось скачать около {}. После загрузки проверю размер и SHA-256 каждого файла.\n\nУсловия модели · {}. Перед использованием проверь их на странице модели.{}",
            m.name,
            system::bytes(m.size()),
            m.id,
            system::bytes(local.missing),
            m.license,
            if q.is_some() {
                " После загрузки предложу выбрать модель для твоего вопроса."
            } else {
                ""
            }
        );
        self.ask(
            Pending::Download(Job::Model(i, q)),
            "Скачать модель?",
            &text,
            "Скачать",
        );
    }
    pub(super) fn voice_dialog(&mut self) {
        if self.voice_ready() {
            self.choose(Pending::VoiceSetup, "Голосовой ввод", "Распознавание на этом ПК. По нажатию включу микрофон до 12 секунд и подставлю результат в поле без отправки.", vec!["Начать запись".into(), "Удалить голосовой пакет".into()]);
        } else if self.job.is_some() {
            self.toast("Сначала заверши или останови текущую загрузку.");
        } else {
            let size = catalog::voice(&self.packages)
                .iter()
                .map(|f| f.size - f.downloaded())
                .sum();
            self.ask(Pending::Download(Job::Voice), "Скачать голосовой пакет?", &format!("Vosk для Linux с PyPI и русская модель с alphacephei.com. Осталось скачать около {}. После проверки файлов нажми микрофон ещё раз. Запись до 12 секунд, звук не сохраняется. Текст появится в поле без отправки.", system::bytes(size)), "Скачать");
        }
    }
    pub(super) fn delete_voice(&mut self) {
        if self.job.is_some() || self.voice.is_some() {
            self.toast("Сначала останови текущую операцию.");
            return;
        }
        for f in catalog::voice(&self.packages) {
            if let Err(e) = f.remove() {
                self.toast(e);
                return;
            }
        }
        self.sync_settings();
        self.toast("Голосовой пакет удалён.");
    }
    pub(super) fn begin_job(&mut self, job: Job) {
        if self.job.is_some() {
            self.toast("Операция уже выполняется.");
            return;
        }
        let paths = self.paths.clone();
        let release = self.releases.release.clone();
        let mut assets = Vec::new();
        let title = match &job {
            Job::Model(i, _) => {
                if self.lite() {
                    return;
                }
                let Some(m) = catalog::ALL.get(*i) else {
                    return;
                };
                assets = m.bundle(&self.packages, &self.hardware);
                m.name.clone()
            }
            Job::Voice => {
                assets = catalog::voice(&self.packages).to_vec();
                "Голосовой пакет".into()
            }
            Job::Ollama => "Проверяю локальную Ollama".into(),
            Job::Check(_) => "Проверяю обновления".into(),
            Job::Update => "Загружаю выпуск".into(),
            Job::Apply => "Проверяю пакет".into(),
            Job::Art(_) => "Загружаю иллюстрации".into(),
        };
        let cancel = Cancel::default();
        let c = cancel.clone();
        let send = self.send.clone();
        let work = job.clone();
        let worker = std::thread::spawn(move || {
            let report = |done, total| {
                let _ = send.send(Worker::Progress(done, total));
            };
            let run = || -> Result<Payload> {
                c.check()?;
                match work {
                    Job::Voice | Job::Model(..) => {
                        transfer::series(&assets, &c, report)?;
                        Ok(Payload::Ready)
                    }
                    Job::Ollama => {
                        brain::ollama_ready()?;
                        Ok(Payload::Ready)
                    }
                    Job::Check(_) => update::check(&c).map(|r| Payload::Release(Box::new(r))),
                    _ => {
                        let release = release.ok_or("Выпуск недоступен.")?;
                        match work {
                            Job::Update => {
                                let total = release.package().size;
                                release.download(&paths, &c, |done| report(done, total))?;
                                Ok(Payload::Ready)
                            }
                            Job::Apply => {
                                let target = if installed(&paths) {
                                    None
                                } else {
                                    Some(save_to(&release.notes.version)?)
                                };
                                release
                                    .apply(&paths, target.as_deref(), &c)
                                    .map(Payload::Path)
                            }
                            Job::Art(i) => release.artwork(&paths, i, &c).map(Payload::Images),
                            _ => unreachable!(),
                        }
                    }
                }
            };
            let result = std::panic::catch_unwind(std::panic::AssertUnwindSafe(run))
                .unwrap_or(Err("Операция прервана."));
            let _ = send.send(Worker::Done(result));
        });
        self.job = Some(Transfer {
            job,
            cancel,
            title,
            progress: 0.,
            worker,
        });
        self.update_transfer();
    }
    pub(super) fn update_transfer(&self) {
        let host = |h: Host<'_>| {
            h.set_downloading(self.job.is_some());
            if let Some(t) = &self.job {
                h.set_download(format!("{}  ·  {:.0}%", t.title, 100. * t.progress).into());
                h.set_download_progress(t.progress);
            } else {
                h.set_download("".into());
                h.set_download_progress(0.);
            }
        };
        host(self.ui.global::<Host>());
        if let Some(c) = &self.center {
            host(c.global::<Host>());
        }
    }
    fn end_job(&mut self, result: Result<Payload>) {
        let Some(t) = self.job.take() else {
            return;
        };
        let _ = t.worker.join();
        self.update_transfer();
        let automatic = matches!(t.job, Job::Check(false));
        let result = if t.cancel.stopped() && !matches!(t.job, Job::Apply) {
            Err(transfer::STOP)
        } else {
            result
        };
        match (t.job, result) {
            (_, Err(message)) => {
                let text = if message == transfer::STOP {
                    "Операция остановлена. Загрузку можно продолжить."
                } else {
                    message
                };
                if !automatic || self.center.is_some() {
                    self.toast(text);
                }
                if automatic || self.section == Section::Updates {
                    self.releases.status = text.into();
                }
            }
            (Job::Ollama, Ok(_)) if !self.lite() => self.select_brain(catalog::OLLAMA),
            (Job::Voice, Ok(_)) => {
                self.sync_settings();
                self.toast("Голосовой пакет готов. Нажми микрофон для диктовки.");
            }
            (Job::Model(i, q), Ok(_)) => {
                if let Some(q) = q
                    && self.page == Page::Chat
                    && self.center.is_none()
                    && self.review.is_none()
                    && !self.busy()
                    && !self.talk().get_history()
                    && self.talk().get_draft().is_empty()
                    && self
                        .dialogues
                        .current()
                        .turns
                        .last()
                        .is_some_and(|p| p.question == q)
                {
                    self.request_model(i, Some(q));
                } else {
                    self.toast("Модель готова. Выбери её в каталоге.");
                }
            }
            (Job::Check(_), Ok(Payload::Release(release))) => {
                self.releases.status = if release.available() {
                    format!("Доступна версия {}", release.notes.version)
                } else {
                    "Установлена последняя версия".into()
                };
                self.releases.release = Some(*release);
                self.releases.fetched = false;
                self.releases.number = 0;
                self.releases.frames.clear();
                self.releases.frame = 0;
                self.releases.zoom = false;
                if self.releases.available()
                    && self.settings().skip_version != self.releases.news().version
                {
                    if self.page == Page::Compact && self.center.is_none() {
                        self.banner(
                            "drop",
                            "Доступно обновление",
                            "Нажми, чтобы посмотреть выпуск",
                            5500,
                        );
                    } else {
                        self.toast(self.releases.status.clone());
                    }
                }
            }
            (Job::Update, Ok(_)) => {
                self.releases.fetched = true;
                self.releases.status = "Пакет проверен".into();
                self.toast("Обновление готово. Установку запускаешь ты.");
            }
            (Job::Apply, Ok(Payload::Path(path))) => {
                self.releases.status = "Новая версия сохранена".into();
                let body = format!(
                    "{}\n\nЗакрой текущую Atleyra и запусти новую версию. Профиль сохранён.",
                    path.display()
                );
                if self.review.is_none() && self.center.is_some() {
                    self.ask(Pending::Information, "Обновление сохранено", &body, "");
                } else {
                    self.toast("Обновление сохранено. Перезапусти Atleyra.");
                }
            }
            (Job::Art(i), Ok(Payload::Images(raw))) if self.releases.number == i => {
                self.releases.frames = raw
                    .iter()
                    .take(if self.animate() { 32 } else { 1 })
                    .map(|image| news_picture(image))
                    .collect::<Option<Vec<_>>>()
                    .unwrap_or_default();
                if self.releases.frames.is_empty() {
                    self.toast("Иллюстрация недоступна.");
                }
                self.releases.frame = 0;
            }
            _ => {}
        }
        self.model_page(false);
        self.update_news();
    }
    pub(super) fn check_updates(&mut self, manual: bool) {
        if self.job.is_some() {
            if manual {
                self.toast("Дождись завершения текущей загрузки.");
            }
            return;
        }
        self.releases.next = self.now + SIX_HOURS;
        self.releases.status = "Проверяю выпуск…".into();
        self.update_news();
        self.begin_job(Job::Check(manual));
    }
    pub(super) fn update_news(&mut self) {
        let animate = self.animate();
        if self.section != Section::Updates || self.center.is_none() {
            return;
        }
        let r = &mut self.releases;
        let index = r.news().card_index(r.number);
        if !r.available()
            && r.frames.is_empty()
            && let Some(pic) = news_picture(update::illustration(index))
        {
            r.frames.push(pic);
        }
        let display = r.frames.get(r.frame).cloned();
        let news = r.news();
        let feature = &news.highlights[index];
        let more = if index == 0 && !news.fixes.is_empty() {
            format!("{}\n\n• {}", feature.example, news.fixes.join("\n• "))
        } else {
            feature.example.clone()
        };
        let content = Story {
            title: news.title.as_str().into(),
            subtitle: news.summary.as_str().into(),
            headline: feature.title.as_str().into(),
            text: feature.body.as_str().into(),
            example: more.into(),
            count: news.highlights.len() as i32,
            number: r.number as i32,
            date: news.date.as_str().into(),
            version: news.version.as_str().into(),
            available: r.available(),
            fetched: r.fetched,
            status: if r.status.is_empty() {
                "Обновления ещё не проверяли"
            } else {
                r.status.as_str()
            }
            .into(),
            channel: format!(
                "Atleyra {}   ·   Linux x64   ·   {}",
                update::VERSION,
                if r.available() {
                    "Подписанный выпуск"
                } else {
                    "Что нового в этой версии"
                }
            )
            .into(),
            installed: installed(&self.paths),
            art: display.is_some(),
            display: display.unwrap_or_default(),
            alt: feature.alt.as_str().into(),
            zoom: r.zoom,
            skipped: self.chat.settings.skip_version == news.version,
            animated: r.frames.len() > 1 && animate,
            paused: r.paused,
        };
        if let Some(d) = self.desk() {
            d.set_news(content);
        }
    }
    pub(super) fn release_command(&mut self, cmd: &str, n: i32) {
        let r = &mut self.releases;
        match cmd {
            "stop-download" => {
                if let Some(t) = &self.job {
                    t.cancel.stop();
                }
            }
            "check" => self.check_updates(true),
            "auto-updates" if self.chat.settings.auto_updates => self.chat.settings.auto_updates = false,
            "auto-updates" => self.ask(Pending::AutoUpdates, "Проверять обновления?", "При запуске и затем раз в 6 часов обращусь к GitHub за подписанным описанием выпуска Linux. Загрузку и установку запускаешь ты.", "Включить"),
            "skip" if r.available() => {
                let version = r.news().version.clone();
                self.chat.settings.skip_version = if self.chat.settings.skip_version == version {
                    String::new()
                } else {
                    version
                };
            }
            "blog" => {
                let url = format!("https://fxfd24.github.io/Melotte/blog/{}/", r.news().version);
                self.link(&url);
            }
            "story" => {
                let count = r.news().highlights.len() as i32;
                if count < 2 {
                    return;
                }
                r.number = (r.number as i32 + n).rem_euclid(count) as usize;
                r.frames.clear();
                r.frame = 0;
            }
            "story-zoom" if r.frames.is_empty() && r.available() => {
                let i = r.number;
                self.ask(Pending::Download(Job::Art(i)), "Загрузить иллюстрацию?", "Скачаю архив выпуска с GitHub и проверю его по подписанному описанию. Можно читать текст без иллюстрации.", "Скачать");
            }
            "story-zoom" => r.zoom = !r.zoom,
            "story-pause" => r.paused = !r.paused,
            "update" if r.available() && r.fetched => {
                let title = if installed(&self.paths) {
                    "Установить обновление?"
                } else {
                    "Сохранить новую версию?"
                };
                self.ask(Pending::ApplyUpdate, title, "Проверю пакет повторно. В установленной версии заменю программу в профиле. Для переносной копии выбери новое имя файла.", "Продолжить");
            }
            "update" if r.available() => {
                let release = r.release.as_ref().unwrap();
                let text = format!("Atleyra {} · {}. Скачаю пакет Linux с GitHub. Для установки понадобится отдельное подтверждение.", release.notes.version, system::bytes(release.package().size));
                self.ask(Pending::Download(Job::Update), "Скачать обновление?", &text, "Скачать");
            }
            _ => {}
        }
        self.update_news();
    }
    pub(super) fn apply_release(&mut self) {
        self.begin_job(Job::Apply);
    }
}
