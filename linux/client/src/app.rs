//! Single UI owner. The Slint callbacks carry only commands defined in the
//! embedded UI. A worker can report data or a typed review, never a UI command.
mod center;
mod chat;
mod dialogs;
mod events;
mod packages;
mod settings;
mod shield;
mod tasks;
mod widgets;
mod window;

use atleyra_core::{
    Chat, Settings, View,
    coach::{Effect, Environment, Menu, Section},
    commands::{Command, MediaCommand, Widget},
    dialogue::{Dialogues, Origin},
    layout::{Area, Placement, Surface},
    music::Quick,
    skills::{Book, Step},
    task::ReviewKeys,
    time::Counter,
};
use atleyra_linux::{
    apps, brain, capture, catalog,
    desktop::{self, Desktop, Hotkey},
    flight,
    install::Installer,
    media, notices, ocr,
    profile::{Instance, Paths, Vault},
    shelf,
    system::{self, Hardware, Volume},
    target,
    transfer::{self, Cancel},
    tray,
    ui::*,
    update, voice, weather,
};
use dialogs::Pending;
use events::{Dispatch, Place, Signal};
use packages::{Job, Transfer, Worker};
use slint::{
    ComponentHandle, Image, ModelRc, SharedString, Timer, TimerMode, VecModel,
    winit_030::WinitWindowAccessor,
};
use std::{
    cell::RefCell,
    path::PathBuf,
    rc::Rc,
    sync::{Arc, mpsc},
    time::{Duration, Instant},
};

fn rows<T: 'static + Clone>(items: impl IntoIterator<Item = T>) -> ModelRc<T> {
    Rc::new(VecModel::from(items.into_iter().collect::<Vec<_>>())).into()
}
fn strings(items: impl IntoIterator<Item = impl Into<SharedString>>) -> ModelRc<SharedString> {
    rows(items.into_iter().map(Into::into))
}
fn bitmap(data: &[u8], w: u32, h: u32) -> Image {
    Image::from_rgba8(slint::SharedPixelBuffer::<slint::Rgba8Pixel>::clone_from_slice(data, w, h))
}
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
enum Page {
    Compact,
    Chat,
    Widgets,
    Options,
}

struct App {
    ui: Atleyra,
    center: Option<Center>,
    output: Option<Output>,
    glass: Option<Glass>,
    dispatch: Dispatch,
    receiver: mpsc::Receiver<Signal>,
    send: mpsc::Sender<Worker>,
    work: mpsc::Receiver<Worker>,
    tick: Timer,
    start: Instant,
    last_second: u64,
    done_until: u64,
    now: u64,
    paths: Paths,
    instance: Instance,
    vault: Vault,
    chat: Chat,
    saved: Settings,
    auto: bool,
    hardware: Hardware,
    forced_lite: bool,
    desktop: Desktop,
    tray: tray::Indicator,
    tray_live: bool,
    page: Page,
    bounds: Option<Placement>,
    pinned: bool,
    hidden: bool,
    obscured: bool,
    system_motion: bool,
    grabbed: Option<i32>,
    pressed_at: Option<(i32, i32)>,
    hover_at: Option<u64>,
    hover_lock: bool,
    hovering: bool,
    hover_open: bool,
    blur_at: Option<u64>,
    focused: [bool; 2],
    toast_until: u64,
    touring: Option<u64>,
    dialogues: Dialogues,
    skills: Book,
    volatile_skills: bool,
    brain: brain::Brain,
    packages: PathBuf,
    voice: Option<voice::Session>,
    generation: Option<chat::Generation>,
    live_messages: Rc<VecModel<MessageView>>,
    suggestions: Vec<chat::Suggestion>,
    status: String,
    handoff: Option<(String, u64)>,
    clipboard: Option<x11_clipboard::Clipboard>,
    review: Option<Pending>,
    token: i32,
    keys: ReviewKeys,
    flight: Option<flight::Flight>,
    task_mood: Mood,
    task_goal: String,
    preview: Option<capture::Preview>,
    timer: Counter,
    stopwatch: Counter,
    alarm: bool,
    quick: Quick,
    bridge: media::Bridge,
    track: Option<media::Track>,
    seeking: Option<media::Track>,
    sound: Option<system::Sound>,
    volumes: std::collections::VecDeque<(bool, Option<u16>)>,
    polling: bool,
    reading_sound: bool,
    battery: Option<system::Battery>,
    stats: system::Stats,
    shelf: shelf::Shelf,
    dragging_file: Option<shelf::Cancellation>,
    picking_file: bool,
    banner: Option<widgets::Banner>,
    notices: Option<notices::Notices>,
    weather: weather::Weather,
    job: Option<Transfer>,
    releases: packages::Updates,
    section: Section,
    exiting: bool,
}
impl App {
    fn new(
        paths: Paths,
        instance: Instance,
        compact: bool,
        forced_lite: bool,
    ) -> desktop::Result<Self> {
        let mut settings = paths.load();
        let saved = settings.clone();
        let mut vault = Vault::default();
        let (dialogues, skills) = vault.restore(&paths, settings.save_chats);
        let mut desktop = Desktop::new()?;
        desktop.register();
        if settings.layout.monitor >= desktop.areas.len() {
            settings.layout.monitor = 0;
        }
        let packages = catalog::packages(&paths);
        let hardware = Hardware::detect(&packages);
        if settings.brain != "rules" && !catalog::neural(&settings.brain) {
            settings.brain = "mini".into();
        }
        let auto = paths.auto();
        let ui = Atleyra::new()?;
        let (dispatch, receiver) = Dispatch::new();
        let (send, work) = mpsc::channel();
        let page = if compact { Page::Compact } else { Page::Chat };
        ui.set_page(page as i32);
        let timer = Counter::timer(settings.minutes);
        let chat = Chat {
            settings,
            ..Default::default()
        };
        let mut app = Self {
            ui,
            center: None,
            output: None,
            glass: None,
            dispatch,
            receiver,
            send,
            work,
            tick: Timer::default(),
            start: Instant::now(),
            now: 0,
            last_second: u64::MAX,
            done_until: 0,
            paths,
            instance,
            vault,
            chat,
            saved,
            auto,
            hardware,
            forced_lite,
            desktop,
            tray: tray::Indicator::start(),
            tray_live: false,
            page,
            bounds: None,
            pinned: false,
            hidden: false,
            obscured: false,
            system_motion: settings::motion(),
            grabbed: None,
            pressed_at: None,
            hover_at: None,
            hover_lock: false,
            hovering: false,
            hover_open: false,
            blur_at: None,
            focused: [false; 2],
            toast_until: 0,
            touring: None,
            dialogues,
            skills,
            volatile_skills: false,
            brain: brain::Brain::new(packages.clone()),
            packages,
            voice: None,
            generation: None,
            live_messages: Rc::new(VecModel::default()),
            suggestions: vec![],
            status: String::new(),
            handoff: None,
            clipboard: None,
            review: None,
            token: 0,
            keys: ReviewKeys::default(),
            flight: None,
            task_mood: Mood::Looking,
            task_goal: String::new(),
            preview: None,
            timer,
            stopwatch: Counter::default(),
            alarm: false,
            quick: Quick::default(),
            bridge: media::Bridge::start(),
            track: None,
            seeking: None,
            sound: None,
            volumes: Default::default(),
            polling: false,
            reading_sound: false,
            battery: system::battery(),
            stats: system::Stats::default(),
            shelf: shelf::Shelf::default(),
            dragging_file: None,
            picking_file: false,
            banner: None,
            notices: None,
            weather: weather::Weather::default(),
            job: None,
            releases: packages::Updates::default(),
            section: Section::Models,
            exiting: false,
        };
        app.dispatch.bind(app.ui.global::<Host>(), Place::Island);
        app.dispatch.native(app.ui.window(), Place::Island);
        if !compact {
            app.begin_chat();
        }
        app.update_time();
        app.update_media();
        app.sync_settings();
        app.transcript(true);
        app.sync_chat();
        app.sync_compact();
        Ok(app)
    }
    fn settings(&self) -> &Settings {
        &self.chat.settings
    }
    fn lite(&self) -> bool {
        self.settings()
            .performance
            .lite(self.forced_lite, self.hardware.small())
    }
    fn animate(&self) -> bool {
        self.settings().motion && self.system_motion && !self.lite()
    }
    fn orbi_motion(&self) -> bool {
        self.animate() && self.settings().face
    }
    fn key(&self) -> &str {
        let key = self.settings().brain.as_str();
        if self.lite() && catalog::neural(key) {
            "mini"
        } else {
            key
        }
    }
    fn env(&self) -> Environment {
        Environment {
            pinned: self.pinned,
            auto_start: self.auto,
            forced_lite: self.forced_lite,
            lite: self.lite(),
            neural: catalog::neural(self.key()),
            monitors: self.desktop.areas.len(),
        }
    }
    fn busy(&self) -> bool {
        self.voice.is_some()
            || self.generation.is_some()
            || self.flight.is_some()
            || self.weather.searching(weather::Search::Chat)
    }
    fn talk(&self) -> Talk<'_> {
        self.ui.global::<Talk>()
    }
    fn dash(&self) -> Dash<'_> {
        self.ui.global::<Dash>()
    }
    fn desk(&self) -> Option<Desk<'_>> {
        self.center.as_ref().map(|c| c.global::<Desk>())
    }
    fn host(&self) -> Host<'_> {
        self.center
            .as_ref()
            .map_or_else(|| self.ui.global::<Host>(), |c| c.global::<Host>())
    }
    fn own(&self) -> Vec<u32> {
        [
            Some(self.ui.window()),
            self.center.as_ref().map(|c| c.window()),
        ]
        .into_iter()
        .flatten()
        .filter_map(|w| desktop::id(w).ok())
        .collect()
    }
    fn changed(&mut self) {
        if self.desktop.dragging() || self.chat.settings == self.saved {
            return;
        }
        let previous = std::mem::replace(&mut self.saved, self.chat.settings.clone());
        self.apply_settings(&previous);
        self.save();
    }
    fn save(&mut self) {
        self.saved = self.settings().clone();
        if self.paths.save(&self.saved).is_err() {
            self.toast("Не удалось записать настройки. Изменения действуют до выхода.");
        }
    }
    fn clock(&mut self) {
        self.now = self.start.elapsed().as_millis() as u64;
    }
    fn toast(&mut self, message: impl Into<SharedString>) {
        let s = message.into();
        if self.page == Page::Compact && self.center.is_none() {
            self.banner("info", "Atleyra", &s, 4800);
        } else {
            self.toast_until = self.now + 4900;
            self.host().set_toast(s);
        }
    }
    fn ready(&mut self) {
        self.desktop.scale = self.ui.window().scale_factor();
        self.place(true);
        // Give the compact control keyboard focus without raising the window.
        self.focus(self.page != Page::Compact);
        self.changed();
        if self.vault.broken_chats || self.vault.broken_skills {
            self.toast(
                "Защищённые данные недоступны. Проверь хранилище ключей. Исходные файлы сохранены.",
            );
        } else if self.desktop.xwayland {
            self.toast("XWayland управляет положением островка. Доступ к чужим окнам выключен.");
        } else if !self.desktop.failed.is_empty() {
            self.toast(self.hotkeys());
        }
        self.probe();
        if self.settings().notices {
            self.listen_notices();
        }
        self.pulse();
    }
    fn exit(&mut self) {
        self.exiting = true;
        self.tick.stop();
        self.abort_work();
        if let Some(job) = self.job.take() {
            job.cancel.stop();
        }
        self.cancel_drag_file();
        self.stop_preview();
        self.changed();
        let _ = slint::quit_event_loop();
    }
}

pub fn run(
    paths: Paths,
    instance: Instance,
    compact: bool,
    forced_lite: bool,
) -> desktop::Result<()> {
    let app = Rc::new(RefCell::new(App::new(
        paths,
        instance,
        compact,
        forced_lite,
    )?));
    app.borrow().dispatch.connect(Rc::downgrade(&app));
    let ui = app.borrow().ui.clone_strong();
    ui.show()?;
    let weak = Rc::downgrade(&app);
    let _ready = slint::spawn_local(async move {
        if let Err(e) = ui.window().winit_window().await {
            eprintln!("Atleyra X11: {e}");
            let _ = slint::quit_event_loop();
        } else if let Some(app) = weak.upgrade() {
            app.borrow_mut().ready();
        }
    })?;
    slint::run_event_loop_until_quit()?;
    Ok(())
}
