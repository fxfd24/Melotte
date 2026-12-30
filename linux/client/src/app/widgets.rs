use super::*;
use atleyra_core::{settings::Look, time};
use chrono::Datelike;

pub(super) struct Banner {
    pub icon: &'static str,
    title: String,
    body: String,
    until: u64,
}
impl App {
    pub(super) fn banner(&mut self, icon: &'static str, title: &str, body: &str, length: u64) {
        if self.page != Page::Compact
            || self.hidden
            || self.obscured
            || (self.alarm && icon != "timer")
            || (self.quick.open && matches!(icon, "music" | "volume" | "mute"))
        {
            return;
        }
        self.quick.exit();
        self.banner = Some(Banner {
            icon,
            title: title.to_owned(),
            body: body.to_owned(),
            until: self.now + length,
        });
        self.sync_compact();
        self.place(false);
    }
    fn compact_kind(&self) -> i32 {
        if let Some(b) = &self.banner {
            return if matches!(b.icon, "volume" | "mute") {
                8
            } else {
                7
            };
        }
        if self.quick.open {
            return 6;
        }
        let s = self.settings();
        if self.quick.show_disc(&s.music)
            && !(s.view == View::Clock && (self.timer.running() || self.stopwatch.running()))
        {
            return match s.music.look {
                Look::Circle => 3,
                Look::Wave => 4,
                Look::Line => 5,
                Look::Normal => 0,
            };
        }
        s.view as i32
    }
    fn counter(&self) -> Option<&Counter> {
        if self.timer.active() && !self.timer.finished {
            Some(&self.timer)
        } else if self.stopwatch.active() {
            Some(&self.stopwatch)
        } else {
            None
        }
    }
    pub(super) fn compact_surface(&self) -> Surface {
        let (w, h) = match self.compact_kind() {
            1 => (if self.counter().is_some() { 182 } else { 156 }, 42),
            2 => (165, 48),
            3 => (52, 52),
            4 => (148, 52),
            5 => (304, 52),
            6 => (366, 60),
            7 => (306, 66),
            8 => (242, 48),
            _ => (68, 48),
        };
        Surface::Compact(w, h)
    }
    pub(super) fn sync_compact(&self) {
        let d = self.dash();
        let kind = self.compact_kind();
        d.set_kind(kind);
        if let Some(b) = &self.banner {
            d.set_headline(b.title.as_str().into());
            d.set_subtitle(b.body.as_str().into());
            d.set_symbol(b.icon.into());
        } else if kind == 1 {
            let value = if let Some(c) = self.counter() {
                time::format(
                    c.read(self.now),
                    self.timer.active() && !self.timer.finished,
                )
                .into()
            } else {
                self.ui.global::<Host>().get_time()
            };
            d.set_headline(value);
        } else if kind == 6
            && let Some(t) = &self.track
        {
            if self.quick.show_title(&self.settings().music, self.now) {
                d.set_headline(t.title.as_str().into());
                d.set_subtitle(
                    if !t.artist.is_empty() {
                        t.artist.as_str()
                    } else if t.playing {
                        "Играет"
                    } else {
                        "На паузе"
                    }
                    .into(),
                );
            } else {
                d.set_headline("Плеер".into());
                d.set_subtitle(
                    if self.settings().music.dwell == 3 {
                        "Открыть"
                    } else {
                        "Удерживай"
                    }
                    .into(),
                );
            }
        }
        d.set_alarm(self.alarm);
    }
    pub(super) fn update_time(&self) {
        let h = self.ui.global::<Host>();
        let current = chrono::Local::now();
        h.set_time(current.format("%H:%M").to_string().into());
        let week = ["пн", "вт", "ср", "чт", "пт", "сб", "вс"]
            [current.weekday().num_days_from_monday() as usize];
        let month = [
            "янв", "фев", "мар", "апр", "май", "июн", "июл", "авг", "сен", "окт", "ноя", "дек",
        ][current.month0() as usize];
        h.set_date(format!("{week}, {} {month}", current.day()).into());
        h.set_battery(
            self.battery
                .map(|b| format!("{}{}%", if b.power { "⚡ " } else { "" }, b.percent))
                .unwrap_or_default()
                .into(),
        );
        self.update_counters();
    }
    pub(super) fn update_counters(&self) {
        let t = &self.timer;
        let w = &self.stopwatch;
        self.ui.global::<Host>().set_timers(TimerView {
            timer: t.text(self.now).into(),
            watch: w.text(self.now).replace('.', ",").into(),
            progress: t.progress(self.now),
            minutes: self.settings().minutes.into(),
            running: t.running(),
            started: t.active() && !t.finished,
            finished: t.finished,
            stopwatch: w.running(),
            watch_started: w.active(),
            lap: w.lap.replace('.', ",").into(),
        });
    }
    fn check_battery(&mut self) {
        let battery = system::battery();
        if let (Some(old), Some(b)) = (self.battery, battery) {
            if b.power != old.power {
                self.banner(
                    "bolt",
                    if b.power {
                        "Питание подключено"
                    } else {
                        "Питание от батареи"
                    },
                    &format!("Заряд  ·  {}%", b.percent),
                    3000,
                );
            } else if !b.power && b.percent <= 20 && old.percent > 20 {
                self.banner(
                    "bolt",
                    &format!("Низкий заряд  ·  {}%", b.percent),
                    "Подключи зарядное устройство",
                    6000,
                );
            }
        }
        self.battery = battery;
    }
    fn stats(&mut self) {
        self.stats.refresh();
        let d = self.dash();
        d.set_cpu(self.stats.cpu.map_or(-1, |v| v as i32));
        d.set_ram(self.stats.memory as i32);
        d.set_memory(self.stats.ram.as_str().into());
        d.set_uptime(self.stats.uptime.as_str().into());
        d.set_threads(format!("Потоки  {}", self.hardware.threads).into());
    }
    pub(super) fn update_media(&self) {
        let h = self.ui.global::<Host>();
        let mut v = TrackView {
            title: "Нет активного плеера".into(),
            artist: "Запусти музыку в приложении с MPRIS".into(),
            position: "00:00".into(),
            length_label: "00:00".into(),
            output: "Нет устройства".into(),
            ..Default::default()
        };
        if let Some(s) = &self.sound {
            v.sound = true;
            v.muted = s.muted;
            v.volume = s.percent.into();
            v.output = s.name.as_str().into();
        }
        if let Some(t) = &self.track {
            v.ready = true;
            v.playing = t.playing;
            v.previous = t.previous;
            v.next = t.next;
            v.seek = t.can_seek;
            v.toggle = t.method(MediaCommand::Toggle).is_some();
            v.title = t.title.as_str().into();
            v.artist = if !t.artist.is_empty() {
                t.artist.as_str()
            } else if t.playing {
                "Играет"
            } else {
                "На паузе"
            }
            .into();
            v.progress = t.fraction();
            let duration = t.duration as u64 / 1000;
            v.position =
                time::format((duration as f64 * v.progress as f64).round() as u64, false).into();
            v.length_label = time::format(duration, false).into();
            if let Some(art) = &t.art {
                let previous = h.get_media();
                v.art = if previous.has_art {
                    previous.art
                } else {
                    bitmap(&art.data, art.width, art.height)
                };
                v.has_art = true;
            }
        }
        h.set_media(v);
    }
    fn poll_track(&mut self) {
        if !self.polling {
            self.polling = self.bridge.request(media::Request::Poll);
        }
    }
    fn read_output(&mut self) {
        if !self.reading_sound {
            self.reading_sound = self.bridge.request(media::Request::ReadOutput);
        }
    }
    fn track_event(&mut self, next: Option<media::Track>) {
        self.polling = false;
        let art_changed = match (&self.track, &next) {
            (Some(old), Some(t)) => match (&old.art, &t.art) {
                (Some(a), Some(b)) => !Arc::ptr_eq(a, b),
                (None, None) => false,
                _ => true,
            },
            _ => true,
        };
        if art_changed {
            let h = self.ui.global::<Host>();
            let mut v = h.get_media();
            v.has_art = false;
            h.set_media(v);
        }
        let music = &self.chat.settings.music;
        if let Some(t) = &next {
            let change = self
                .track
                .as_ref()
                .is_none_or(|old| old.title != t.title || old.artist != t.artist);
            self.quick
                .update(true, t.playing, &t.title, &t.artist, music, self.now);
            if t.playing && change && music.show_track && music.look != Look::Line {
                self.banner("music", &t.title, &t.artist, music.intro_ms());
            }
        } else {
            self.quick.update(false, false, "", "", music, self.now);
        }
        if !self.quick.playing && self.banner.as_ref().is_some_and(|b| b.icon == "music") {
            self.banner = None;
        }
        self.track = next;
        self.update_media();
    }
    fn sound_event(&mut self, next: Option<system::Sound>, changed: bool) {
        if !changed {
            self.reading_sound = false;
        }
        let (learn, after) = if changed {
            self.volumes.pop_front().unwrap_or_default()
        } else {
            (false, None)
        };
        if let Some(s) = &next {
            if self.settings().show_volume
                && self
                    .sound
                    .as_ref()
                    .is_some_and(|old| s.percent != old.percent || s.muted != old.muted)
            {
                self.banner(if s.muted { "mute" } else { "volume" }, "", "", 1400);
            }
            if let Some(m) = after {
                self.set_minutes(m, true);
                self.toast("Готово. Настроил звук и запустил таймер.");
            }
            if learn {
                let step = if self.sound.as_ref().is_some_and(|old| s.muted != old.muted) {
                    Step::Mute(s.muted)
                } else {
                    Step::Volume(s.percent)
                };
                self.observe(step);
            }
        } else if changed {
            self.toast("Громкость не изменилась. Проверь устройство вывода и pactl.");
        }
        self.sound = next;
        self.update_media();
    }
    pub(super) fn volume(&mut self, action: Volume, learn: bool) {
        self.queue_volume(action, learn, None);
    }
    pub(super) fn queue_volume(&mut self, action: Volume, learn: bool, after: Option<u16>) {
        if self.bridge.request(media::Request::Sound(action)) {
            self.volumes.push_back((learn, after));
        } else {
            self.toast("Устройство вывода занято.");
        }
    }
    pub(super) fn media(&mut self, cmd: MediaCommand) {
        let Some(t) = &self.track else {
            self.toast("Нет активного плеера MPRIS.");
            return;
        };
        if t.method(cmd).is_none() || !self.bridge.request(media::Request::Media(t.clone(), cmd)) {
            self.toast("Плеер не поддерживает эту команду.");
        }
    }
    pub(super) fn refresh_widget(&mut self) {
        self.update_time();
        self.update_media();
        self.read_output();
        match self.dash().get_tab() {
            0 => self.poll_track(),
            2 => self.files(),
            3 => self.stats(),
            _ => {}
        }
    }
    pub(super) fn poll_widgets(&mut self, second: bool) {
        if self.timer.tick(self.now) {
            if self.page == Page::Compact {
                self.alarm = true;
                self.banner("timer", "Время вышло", "Нажми, чтобы закрыть", 0);
            } else {
                self.toast("Время вышло. Таймер Atleyra завершён.");
            }
        }
        if !self.alarm && self.banner.as_ref().is_some_and(|b| self.now >= b.until) {
            self.banner = None;
        }
        if let Some((title, text)) = self.notices.as_ref().and_then(|n| n.receive()) {
            self.banner("bell", &title, &text, 4000);
        }
        while let Ok(event) = self.bridge.recv.try_recv() {
            match event {
                media::Event::Track(track) => self.track_event(track),
                media::Event::Sound(sound, changed) => self.sound_event(sound, changed),
                media::Event::Failed => self.toast("Плеер или трек изменился. Команда отменена."),
            }
        }
        if second {
            if self.last_second.is_multiple_of(10) {
                self.check_battery();
            }
            if self.last_second > 0 && self.last_second.is_multiple_of(15) {
                self.worker(|| Worker::Motion(settings::motion()));
            }
            self.update_time();
            self.forecast();
            if self.page == Page::Widgets && self.dash().get_tab() == 3 {
                self.stats();
            }
            if !self.hidden && !self.obscured {
                if !self.lite() || self.last_second.is_multiple_of(2) {
                    self.poll_track();
                }
                if self.page == Page::Widgets
                    || (self.settings().show_volume
                        && self
                            .last_second
                            .is_multiple_of(if self.lite() { 4 } else { 2 }))
                {
                    self.read_output();
                }
            }
        } else if self.page == Page::Widgets && self.dash().get_tab() == 1 {
            self.update_counters();
        }
        if self.track.as_ref().is_some_and(|t| t.playing)
            && (self.page == Page::Widgets && self.dash().get_tab() == 0
                || self.page == Page::Compact && self.compact_kind() == 3)
        {
            self.update_media();
        }
    }
    pub(super) fn set_minutes(&mut self, minutes: u16, start: bool) {
        let n = minutes.clamp(1, 180);
        self.chat.settings.minutes = n;
        self.timer = Counter::timer(n);
        if start {
            self.timer.toggle(self.now);
        }
        self.alarm = false;
        if self.banner.as_ref().is_some_and(|b| b.icon == "timer") {
            self.banner = None;
        }
        self.update_counters();
    }
    pub(super) fn widget_command(&mut self, cmd: &str, n: i32) {
        // A fast click may arrive before the next dwell timer tick.
        if cmd == "quick"
            && let Some((x, y, _)) = self.desktop.cursor()
        {
            self.quick.moved((x, y));
            self.quick.cancel_hold();
        }
        let watch = self.dash().get_watch();
        match cmd {
            "clock" => self.dash().set_watch(n == 1),
            "start-time" if watch => self.stopwatch.toggle(self.now),
            "start-time" => {
                let starting = !self.timer.active() || self.timer.finished;
                self.timer.toggle(self.now);
                self.alarm = false;
                if starting {
                    self.observe(Step::Timer(self.settings().minutes));
                }
            }
            "reset-time" if watch => self.stopwatch.reset(),
            "reset-time" => {
                self.timer.reset();
                self.alarm = false;
            }
            "lap" => self.stopwatch.lap(self.now),
            "adjust" => {
                let m = (self.settings().minutes as i32 + n).clamp(1, 180) as u16;
                self.chat.settings.minutes = m;
                self.timer.adjust(m);
                self.alarm = false;
            }
            "preset" => self.set_minutes(n as u16, false),
            "quick" if !self.quick.can_click() => self.open_chat(),
            "quick" if n == 2 => self.widgets(0, false),
            "quick" | "media" => self.media(match n {
                -1 => MediaCommand::Previous,
                1 => MediaCommand::Next,
                _ => MediaCommand::Toggle,
            }),
            "volume" => self.volume(Volume::Set(n.clamp(0, 100) as u8), true),
            "mute" => {
                if let Some(s) = &self.sound {
                    self.volume(Volume::Mute(!s.muted), true);
                }
            }
            "begin-seek" => self.seeking = self.track.clone(),
            "seek" => {
                if let Some(t) = self.seeking.take().or_else(|| self.track.clone())
                    && !self.bridge.request(media::Request::Seek(t, n as u16))
                {
                    self.toast("Плеер занят.");
                }
            }
            "pick-files" if !self.picking_file => {
                self.picking_file = true;
                self.worker(|| Worker::Files(shelf::choose().ok()));
            }
            "clear-files" => {
                self.shelf.clear();
                self.files();
            }
            "remove-file" => {
                self.shelf.remove(n as usize);
                self.files();
            }
            "drag-file" | "reveal" => self.use_file(n as usize, cmd == "drag-file"),
            _ => {}
        }
        self.update_counters();
    }
    pub(super) fn add_files(&mut self, paths: Vec<PathBuf>) {
        if paths.is_empty() {
            return;
        }
        let count = paths.len();
        let added = self.shelf.add(paths);
        self.widgets(2, false);
        if added < count {
            self.toast(format!(
                "Добавлено {added} из {count}. До 30 разных файлов и папок."
            ));
        }
    }
    fn files(&self) {
        self.dash()
            .set_files(strings(self.shelf.items.iter().map(|p| {
                p.file_name()
                    .unwrap_or(p.as_os_str())
                    .to_string_lossy()
                    .chars()
                    .filter(|c| !c.is_control())
                    .take(200)
                    .collect::<String>()
            })));
    }
    fn use_file(&mut self, i: usize, drag: bool) {
        if self.dragging_file.is_some() {
            return;
        }
        let Some(path) = self.shelf.items.get(i).cloned() else {
            return;
        };
        let Ok(own) = desktop::id(self.ui.window()) else {
            return;
        };
        let Some((x, y, _)) = self.desktop.cursor() else {
            return;
        };
        let stop = shelf::Cancellation::default();
        self.dragging_file = Some(stop.clone());
        self.worker(move || {
            let outcome = if drag {
                shelf::drag(path.clone(), own, (x, y), stop.clone())
            } else {
                Ok(shelf::Outcome::Click)
            };
            let result = match outcome {
                Ok(shelf::Outcome::Click) if !stop.load(std::sync::atomic::Ordering::Acquire) => {
                    shelf::reveal(&path)
                }
                Ok(_) => Ok(()),
                Err(e) => Err(e),
            };
            Worker::FileDone(result.err().map(|e| e.to_string()))
        });
    }
    pub(super) fn cancel_drag_file(&mut self) {
        if let Some(c) = self.dragging_file.take() {
            c.store(true, std::sync::atomic::Ordering::Release);
        }
    }
}
