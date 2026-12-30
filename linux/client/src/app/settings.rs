use super::*;
use atleyra_core::settings::{Cover, Look, Performance};
pub(super) fn motion() -> bool {
    !std::process::Command::new("/usr/bin/gsettings")
        .args(["get", "org.gnome.desktop.interface", "enable-animations"])
        .output()
        .is_ok_and(|r| r.stdout == b"false\n")
}
impl App {
    pub(super) fn hotkeys(&self) -> String {
        if self.desktop.xwayland && self.desktop.failed.is_empty() {
            "Ctrl + Alt + O    ·    Только в окнах XWayland".into()
        } else if self.desktop.failed.is_empty() {
            "Ctrl + Alt + O    ·    Открыть Atleyra".into()
        } else {
            format!(
                "Недоступно · {}",
                self.desktop
                    .failed
                    .iter()
                    .map(|k| k.label())
                    .collect::<Vec<_>>()
                    .join(", ")
            )
        }
    }
    pub(super) fn preferences(&self) -> Preferences {
        let s = self.settings();
        let l = s.layout;
        let m = &s.music;
        let city = if let Some(c) = &s.city {
            if s.view == View::Weather {
                self.weather.current.as_ref().map_or_else(
                    || c.name.clone(),
                    |f| format!("{}   {}  {}", c.name, f.degrees, f.sky),
                )
            } else {
                format!("{}   ·   погода выключена", c.name)
            }
        } else {
            String::new()
        };
        Preferences {
            view: s.view as i32,
            accent: s.accent as i32,
            scale: l.scale.into(),
            zoom: l.zoom.into(),
            dock: if l.floating {
                "Свободно"
            } else if l.y > 0.5 {
                "Снизу"
            } else {
                "Сверху"
            }
            .into(),
            bottom: l.y > 0.5,
            monitor: l.monitor as i32,
            monitors: self.desktop.areas.len() as i32,
            motion: s.motion,
            face: s.face,
            system_motion: self.system_motion,
            performance: s.performance as i32,
            forced_lite: self.forced_lite,
            lite: self.lite(),
            hover: s.hover,
            fullscreen: s.fullscreen,
            indicator: s.show_volume,
            pin: self.pinned,
            auto: self.auto,
            private_text: s.private,
            notices: s.notices,
            history: s.save_chats,
            learn: s.learn_skills,
            updates: s.auto_updates,
            quick: m.quick,
            look: m.look as i32,
            cover: m.cover as i32,
            duration: m.intro as i32,
            dwell: m.dwell as i32,
            track: m.show_track,
            paused: m.keep_paused,
            hover_title: m.hover_title,
            city: city.into(),
            model: catalog::brain_name(self.key()).into(),
            model_key: self.key().into(),
            status: if self.lite() { "Lite" } else { "Atleyra" }.into(),
            release: update::VERSION.into(),
        }
    }
    pub(super) fn sync_settings(&self) {
        let prefs = self.preferences();
        let apply = |h: Host<'_>, center: bool| {
            h.set_centre(center);
            h.set_prefs(prefs.clone());
            h.set_animate(self.animate());
            h.set_neural(catalog::neural(self.key()));
            h.set_xwayland(self.desktop.xwayland);
            h.set_tray(self.tray_live);
            h.set_shield_hotkey(!self.desktop.failed.contains(&Hotkey::Shield));
            h.set_hotkeys(self.hotkeys().into());
            h.set_notice_status(
                if self.notices.is_some() {
                    "Включены"
                } else if prefs.notices {
                    "Нет связи"
                } else {
                    "Выключены"
                }
                .into(),
            );
            h.set_voice_ready(self.voice_ready());
            if !self.orbi_motion() {
                h.set_phase(0.);
                h.set_lift(0.);
                h.set_blink(1.);
                h.set_look_x(0.);
                h.set_look_y(0.);
                h.set_beat(0.);
            }
        };
        apply(self.ui.global::<Host>(), false);
        if let Some(c) = &self.center {
            apply(c.global::<Host>(), true);
        }
    }
    pub(super) fn apply_settings(&mut self, old: &Settings) {
        let s = self.chat.settings.clone();
        let reading = (self.page == Page::Chat && old.layout.zoom != s.layout.zoom)
            .then(|| self.ui.invoke_reading_position());
        let was_lite = old
            .performance
            .lite(self.forced_lite, self.hardware.small());
        if self.lite()
            && let Some(t) = &self.job
        {
            t.entering_lite();
        }
        if s.brain != old.brain || self.lite() != was_lite {
            self.abort_work();
            self.brain.stop();
            self.talk().set_actions(false);
            self.reset_handoff();
            self.stop_preview();
            self.sync_chat();
        }
        if old.learn_skills != s.learn_skills {
            self.skills.break_chain();
        }
        if old.music != s.music {
            self.quick.exit();
            if self.banner.as_ref().is_some_and(|b| b.icon == "music") {
                self.banner = None;
            }
        }
        if old.notices != s.notices || old.private != s.private {
            self.notices = None;
            if self.banner.as_ref().is_some_and(|b| b.icon == "bell") {
                self.banner = None;
            }
            if s.notices {
                self.listen_notices();
            }
        }
        if old.city != s.city || old.view != s.view {
            self.weather.reset();
            self.forecast();
            self.update_weather();
        }
        if old.auto_updates != s.auto_updates {
            self.releases.next = if s.auto_updates { self.now + 1000 } else { 0 };
        }
        self.sync_settings();
        if self.page == Page::Compact {
            self.sync_compact();
        }
        if self.bounds.is_some() {
            self.place(false);
        }
        if let Some(position) = reading {
            self.ui.invoke_restore_position(position);
        }
        if old.performance != s.performance || old.motion != s.motion || old.face != s.face {
            if !self.orbi_motion() {
                self.touring = None;
            } else if self.chat.tour.is_some() {
                self.touring = Some(self.now + 4200);
            }
        }
    }
    pub(super) fn set_auto(&mut self, on: bool) -> bool {
        if self.paths.set_auto(on).is_ok() {
            self.auto = on;
            self.sync_settings();
            true
        } else {
            self.toast("Не удалось изменить автозапуск. Проверь права и файл orbit.desktop.");
            false
        }
    }
    pub(super) fn preference(&mut self, cmd: &str, n: i32) {
        let s = &mut self.chat.settings;
        let l = &mut s.layout;
        match cmd {
            "accent" if (0..=3).contains(&n) => s.accent = n as usize,
            "scale" if [85, 100, 115].contains(&n) => l.scale = n as u16,
            "dock" => l.dock(l.x, !l.floating && l.y <= 0.5),
            "monitor" => {
                l.monitor = (l.monitor + 1) % self.desktop.areas.len();
                l.dock(0.5, l.y > 0.5);
            }
            "format" => l.format(n as usize),
            "zoom" => {
                if n == 0 {
                    l.zoom = 100;
                } else {
                    l.zoom_by(n.signum() as i16);
                }
            }
            "hover" => s.hover = !s.hover,
            "motion" if s.performance.lite(self.forced_lite, self.hardware.small()) => self.open_center(Section::Performance),
            "motion" => s.motion = !s.motion,
            "face" => s.face = !s.face,
            "show-volume" => s.show_volume = !s.show_volume,
            "track" => s.music.show_track = !s.music.show_track,
            "fullscreen" => {
                s.fullscreen = !s.fullscreen;
                if self.desktop.xwayland {
                    self.toast("В Wayland часть полноэкранных окон недоступна.");
                }
            }
            "auto" => {
                self.set_auto(!self.auto);
            }
            "notifications" if s.notices => s.notices = false,
            "notifications" => self.request_notices(),
            "private" if !s.private => s.private = true,
            "private" => self.ask(Pending::RevealNotices, "Показывать текст сообщений?", "Новые уведомления могут содержать имена, коды и личные данные. Их смогут увидеть рядом с экраном и в записи монитора. Текст не будет сохранён.", "Показывать"),
            "view" if n == 2 && s.city.is_none() => {
                self.weather.status = "Укажи название города и нажми «Найти».".into();
                self.update_weather();
            }
            "view" => {
                s.view = match n {
                    1 => View::Clock,
                    2 => View::Weather,
                    _ => View::Planet,
                }
            }
            "forget" => {
                s.city = None;
                if s.view == View::Weather {
                    s.view = View::Planet;
                }
                if let Some(d) = self.desk() {
                    d.set_query("".into());
                }
            }
            "set-city" => {
                if let Some(c) = self.weather.choices.get(n as usize).cloned() {
                    self.weather.select(s, c);
                    self.update_weather();
                    if let Some(d) = self.desk() {
                        d.set_query("".into());
                    }
                }
            }
            "look" => {
                s.music.look = match n {
                    1 => Look::Wave,
                    2 => Look::Line,
                    3 => Look::Normal,
                    _ => Look::Circle,
                }
            }
            "cover" => {
                s.music.cover = match n {
                    1 => Cover::Vinyl,
                    2 => Cover::Aylbi,
                    _ => Cover::Art,
                }
            }
            "duration" => {
                s.music.show_track = n != 3;
                if (0..=2).contains(&n) {
                    s.music.intro = n as usize;
                }
            }
            "music-quick" => s.music.quick = n == 0,
            "dwell" if (0..=3).contains(&n) => s.music.dwell = n as usize,
            "hover-title" => s.music.hover_title = n == 0,
            "paused" => s.music.keep_paused = n == 1,
            "performance" if !self.forced_lite => {
                s.performance = match n {
                    1 => Performance::Lite,
                    2 => Performance::Full,
                    _ => Performance::Auto,
                }
            }
            _ => {}
        }
    }
    pub(super) fn update_weather(&self) {
        let dash = self.dash();
        if let Some(f) = &self.weather.current {
            dash.set_degrees(f.degrees.as_str().into());
            dash.set_weather(f.sky.into());
        } else {
            dash.set_degrees("—".into());
            dash.set_weather(
                if self.weather.updating() {
                    "Обновляю…"
                } else {
                    "Нет данных"
                }
                .into(),
            );
        }
        if let Some(d) = self.desk() {
            d.set_matches(strings(
                self.weather.choices.iter().map(|c| c.name.as_str()),
            ));
            d.set_weather_hint(self.weather.hint().into());
            d.set_fetching(self.weather.searching(weather::Search::Settings));
            self.host().set_prefs(self.preferences());
        }
    }
    pub(super) fn search_city(&mut self, q: &str, source: weather::Search) {
        if let Some((id, q)) = self.weather.search(q, source) {
            self.worker(move || Worker::Cities(id, weather::find(&q)));
            if source == weather::Search::Chat {
                self.status = self.weather.status.clone();
                self.sync_chat();
            }
        }
        self.update_weather();
    }
    pub(super) fn forecast(&mut self) {
        if let Some((id, city)) = self.weather.due(&self.chat.settings, self.now) {
            self.worker(move || Worker::Forecast(id, weather::forecast(&city)));
            self.update_weather();
        }
    }
    pub(super) fn listen_notices(&mut self) {
        self.worker(|| Worker::Notices(notices::Notices::enabled()));
    }
    fn request_notices(&mut self) {
        if notices::installed() {
            self.ask(Pending::Notices, "Показывать новые уведомления?", "Разреши расширению GNOME передавать уведомления приложению Atleyra до отключения в настройках. Включи расширение в программе «Расширения». История не читается. По умолчанию текст скрыт.", "Включить");
        } else {
            self.ask(Pending::Extension, "Установить расширение для GNOME 46?", "Atleyra скопирует расширение уведомлений в твой профиль GNOME. После нового входа включи его в программе «Расширения», затем вернись сюда и разреши приём. Текст скрыт по умолчанию.", "Установить");
        }
    }
}
