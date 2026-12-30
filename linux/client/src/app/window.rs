use super::*;
impl App {
    pub(super) fn place(&mut self, force: bool) {
        if !self.ui.window().has_winit_window() {
            return;
        }
        let shape = match self.page {
            Page::Chat if self.host().get_dialog().critical => {
                Surface::Review(self.ui.get_review_height().ceil().clamp(200., 604.) as u16)
            }
            Page::Chat if self.flight.is_some() => Surface::Review(136),
            Page::Chat => Surface::Chat,
            Page::Widgets => Surface::Widgets,
            Page::Options => Surface::Options,
            Page::Compact => self.compact_surface(),
        };
        let layout = self.chat.settings.layout;
        let reading = (shape == Surface::Chat && self.bounds.is_some())
            .then(|| self.ui.invoke_reading_position());
        match self.desktop.place(self.ui.window(), &layout, shape, force) {
            Ok(placed) => {
                self.ui
                    .set_surface_width(placed.outer.width as f32 / placed.scale);
                self.ui
                    .set_surface_height(placed.outer.height as f32 / placed.scale);
                let t = self.talk();
                if shape == Surface::Chat {
                    t.set_chat_w(placed.logical.0.into());
                    t.set_chat_h(placed.logical.1.into());
                    t.set_left_grip(layout.x > 0.5);
                    t.set_top_grip(layout.y > 0.5);
                    if let Some(position) = reading
                        && self.bounds.is_some_and(|p| p.logical != placed.logical)
                    {
                        self.ui.invoke_restore_position(position);
                    }
                }
                self.bounds = Some(placed);
            }
            Err(e) => eprintln!("Atleyra X11: {e}"),
        }
    }
    pub(super) fn place_center(&self) {
        if let Some(c) = &self.center
            && c.window().has_winit_window()
        {
            let l = self.settings().layout;
            let p = l.place(self.desktop.area(&l), self.desktop.scale, Surface::Center);
            if let Err(e) = self.desktop.apply(c.window(), p, false) {
                eprintln!("Atleyra Center: {e}");
            }
        }
    }
    pub(super) fn mapped(&mut self, which: Place) {
        match which {
            Place::Island => self.place(true),
            Place::Center => {
                self.place_center();
                self.focus(true);
            }
            Place::Output => {
                if let Some(view) = &self.output {
                    let a = self.desktop.area(&self.settings().layout);
                    let width = 800.min(a.width).min(a.height * 16 / 9).max(1);
                    view.window().set_size(slint::PhysicalSize::new(
                        width as u32,
                        (width * 9 / 16).max(1) as u32,
                    ));
                }
            }
        }
    }
    pub(super) fn focus(&mut self, raise: bool) {
        self.blur_at = None;
        let w = if let Some(c) = &self.center {
            c.invoke_focus_ui();
            c.window()
        } else {
            self.ui.invoke_focus_ui();
            self.ui.window()
        };
        if raise && w.has_winit_window() {
            w.with_winit_window(|native| {
                native.set_minimized(false);
            });
            self.desktop.focus(w);
        }
    }
    pub(super) fn window_focus(&mut self, which: Place, on: bool) {
        if which == Place::Output {
            return;
        }
        // A newly mapped X11 window can report Focused(false) before its
        // first FocusIn. Only collapse after actually losing keyboard focus.
        let was_focused = std::mem::replace(&mut self.focused[which as usize], on);
        if !on {
            self.keys.blur();
            if which == Place::Island {
                if self.desktop.dragging() {
                    self.cancel_grab();
                }
                if was_focused
                    && self.center.is_none()
                    && !self.pinned
                    && self.page != Page::Compact
                    && self.review.is_none()
                    && self.flight.is_none()
                    && !self.picking_file
                    && self.dragging_file.is_none()
                {
                    self.blur_at = Some(self.now + 150);
                }
            }
        } else {
            self.blur_at = None;
            if which == Place::Island
                && self.page == Page::Chat
                && self.center.is_none()
                && self.review.is_none()
            {
                self.ui.invoke_focus_ui();
            }
        }
    }
    pub(super) fn visible(&mut self) {
        let visible = !self.hidden && !self.obscured;
        self.ui
            .window()
            .with_winit_window(|w| w.set_visible(visible));
        if visible {
            self.place(true);
        } else {
            self.pointer(false);
            self.quick.exit();
        }
    }
    pub(super) fn set_page(&mut self, page: Page, raise: bool) {
        if page != Page::Compact {
            if self.center.is_some() {
                self.close_center();
            }
            self.banner = None;
            self.alarm = false;
            if self.hidden || self.obscured {
                self.hidden = false;
                self.obscured = false;
                self.tray.hidden(false);
                self.visible();
            }
        }
        self.hover_at = None;
        self.hover_open = false;
        self.blur_at = None;
        self.quick.exit();
        self.ui.global::<Host>().set_toast("".into());
        self.page = page;
        self.ui.set_page(page as i32);
        self.talk().set_tools(false);
        self.talk().set_history(false);
        if page != Page::Chat {
            if self.weather.searching(weather::Search::Chat) {
                self.weather.clear_search();
                self.status.clear();
            }
            self.chat.interrupt();
            self.sync_chat();
        }
        if page == Page::Compact {
            self.hover_lock = self.hovering;
            self.sync_compact();
        }
        if page == Page::Widgets {
            self.refresh_widget();
        }
        self.place(false);
        if page == Page::Compact {
            self.ui.invoke_focus_ui();
        } else {
            self.focus(raise);
        }
    }
    pub(super) fn fold(&mut self) {
        if self.review.is_some() {
            self.cancel_review();
            return;
        }
        if self.flight.is_some() || self.voice.is_some() {
            self.stop();
        }
        self.cancel_grab();
        self.set_page(Page::Compact, false);
    }
    pub(super) fn open_chat(&mut self) {
        if self.review.is_some() {
            self.focus(true);
            return;
        }
        self.set_page(Page::Chat, true);
        self.begin_chat();
        self.sync_chat();
        self.ui.invoke_bottom();
    }
    pub(super) fn widgets(&mut self, tab: i32, hover: bool) {
        if self.busy() {
            self.toast("Сначала останови текущую задачу.");
            return;
        }
        if (0..=3).contains(&tab) {
            self.dash().set_tab(tab);
        }
        if self.dash().get_tab() == 1 && (self.timer.active() || self.stopwatch.active()) {
            self.dash().set_watch(
                !self.alarm
                    && (!self.timer.active() || self.timer.finished)
                    && self.stopwatch.active(),
            );
        }
        self.set_page(Page::Widgets, !hover);
        self.hover_open = hover;
    }
    pub(super) fn options(&mut self) {
        if self.flight.is_some() || self.voice.is_some() {
            self.toast("Сначала останови текущую задачу.");
            return;
        }
        if self.page == Page::Options {
            self.widgets(-1, false);
        } else {
            self.set_page(Page::Options, true);
        }
    }
    pub(super) fn escape(&mut self) {
        if self.desktop.dragging() {
            self.cancel_grab();
        } else if self.dragging_file.is_some() {
            self.cancel_drag_file();
        } else if self.talk().get_tools() {
            self.chat_command("tools", 0);
        } else if self.chat.tour.is_some() {
            self.chat_command("end-tour", 0);
        } else if self.talk().get_history() {
            self.chat_command("history", 0);
        } else if self.busy() {
            self.stop();
        } else if self.page == Page::Compact {
            self.alarm = false;
            self.banner = None;
            self.hover_lock = true;
            self.quick.exit();
        } else {
            self.fold();
        }
    }
    pub(super) fn grab(&mut self, handle: i32) {
        self.hover_at = None;
        self.quick.cancel_hold();
        if self.desktop.dragging() || self.dragging_file.is_some() {
            return;
        }
        self.desktop.start(
            self.chat.settings.layout,
            if handle == 4 { 0 } else { handle },
            self.pressed_at.take(),
        );
        self.grabbed = Some(handle);
        self.dispatch.schedule(&self.tick, 12);
    }
    pub(super) fn cancel_grab(&mut self) {
        self.grabbed = None;
        if self.desktop.cancel(&mut self.chat.settings.layout) {
            self.place(true);
        }
    }
    pub(super) fn release(&mut self) {
        self.drag(true);
    }
    fn drag(&mut self, released: bool) {
        if !self.desktop.dragging() {
            return;
        }
        let (moved, done) = self.desktop.drag(&mut self.chat.settings.layout, released);
        if moved {
            self.place(false);
        }
        if done {
            let handle = self.grabbed.take();
            if moved {
                self.sync_settings();
            } else if handle == Some(4) {
                if self.alarm {
                    self.widgets(1, false);
                } else if self.banner.as_ref().is_some_and(|b| b.icon == "music") {
                    self.widgets(0, false);
                } else if self.banner.as_ref().is_some_and(|b| b.icon == "drop") {
                    self.open_center(Section::Updates);
                } else {
                    self.open_chat();
                }
            }
        }
    }
    pub(super) fn pointer(&mut self, inside: bool) {
        self.hovering = inside;
        if !inside {
            self.hover_lock = false;
            self.hover_at = None;
            if self.quick.open {
                self.quick.leave(self.now);
            }
            if self.hover_open {
                self.blur_at = Some(self.now + 420);
            }
        } else if self.hover_open {
            self.blur_at = None;
        } else if self.page == Page::Compact
            && !self.hover_lock
            && self.center.is_none()
            && !self.hidden
            && !self.obscured
            && self.review.is_none()
            && !self.desktop.dragging()
            && !self.alarm
        {
            if self.banner.as_ref().is_none_or(|b| b.icon == "music")
                && self.quick.session()
                && self.settings().music.quick
            {
                self.banner = None;
                if let Some((x, y, _)) = self.desktop.cursor() {
                    self.quick.enter(&self.chat.settings.music, (x, y));
                }
                self.sync_compact();
                self.place(false);
            } else if self.settings().hover && self.banner.is_none() {
                self.hover_at = Some(self.now + 150);
            }
        }
    }
    fn hover_tick(&mut self) {
        if self.blur_at.is_some_and(|t| self.now >= t) {
            self.blur_at = None;
            if !self.pinned
                && self.center.is_none()
                && self.review.is_none()
                && self.flight.is_none()
                && !self.picking_file
                && self.dragging_file.is_none()
                && !self.desktop.dragging()
            {
                self.fold();
            }
        }
        if self.hover_at.is_some_and(|t| self.now >= t) {
            self.hover_at = None;
            if self.hovering
                && self.page == Page::Compact
                && !self.desktop.dragging()
                && self.center.is_none()
                && self.banner.is_none()
            {
                self.open_chat();
                self.hover_open = true;
            }
        }
        if self.quick.open {
            let Some((x, y, pressed)) = self.desktop.cursor() else {
                self.quick.exit();
                return;
            };
            let mut over = false;
            if let Some(p) = self.bounds
                && self.hovering
                && p.outer.contains(x, y)
            {
                self.quick.moved((x, y));
                let local_x = (x - p.outer.left) as f32 / p.scale;
                let local_y = (y - p.outer.top) as f32 / p.scale;
                over = (152. ..302.).contains(&local_x) && (5. ..55.).contains(&local_y);
            }
            let hold = self.quick.hover(
                &self.chat.settings.music,
                self.now,
                over,
                pressed || self.desktop.dragging(),
            );
            self.dash().set_hold(hold);
            self.dash().set_allow_quick(self.quick.can_click());
            if hold >= 1. {
                self.widgets(0, true);
            }
        }
    }
    pub(super) fn tray_event(&mut self, event: tray::Event) {
        use tray::Event::*;
        if let Online(live) = event {
            self.tray_live = live;
            if !live && self.hidden {
                self.hidden = false;
                self.visible();
            }
            self.sync_settings();
            return;
        }
        if event == Quit {
            self.exit();
            return;
        }
        if self.review.is_some() {
            self.focus(true);
            return;
        }
        match event {
            Chat => self.open_chat(),
            Widgets => self.widgets(-1, false),
            Section(i) => {
                if let Some(s) = atleyra_core::coach::Section::ALL.get(i as usize) {
                    self.open_center(*s);
                }
            }
            Options => self.options(),
            Dock => {
                self.chat.settings.layout.monitor = 0;
                self.chat.settings.layout.dock(0.5, false);
                self.hidden = false;
                self.tray.hidden(false);
                self.visible();
            }
            Hide => {
                if !self.hidden {
                    self.fold();
                }
                self.hidden = !self.hidden;
                self.tray.hidden(self.hidden);
                self.visible();
            }
            _ => {}
        }
    }
    fn face(&self) {
        if self.hidden || self.obscured {
            return;
        }
        let h = self.ui.global::<Host>();
        if !self.animate() {
            return;
        }
        let t = self.now as f32 / 1000.;
        let playing = self.track.as_ref().is_some_and(|v| v.playing);
        if playing {
            h.set_beat((t * 1.6).fract());
        }
        if !self.settings().face {
            return;
        }
        let phase = self.now % 13800;
        let distance = [3100, 7900, 11400]
            .map(|at| phase.abs_diff(at))
            .into_iter()
            .min()
            .unwrap_or(124);
        let v = (distance as f32 / 124.).min(1.);
        let blink = 0.09 + 0.91 * v * v * (3. - 2. * v);
        let eye = if let (Some(p), Some((x, y, _))) = (self.bounds, self.desktop.cursor()) {
            let (cx, cy) = match self.page {
                Page::Compact => (
                    p.outer.width as f32 - 34. * p.scale,
                    p.outer.height as f32 / 2.,
                ),
                Page::Chat => (36. * p.scale, 32. * p.scale),
                _ => (353. * p.scale, 30. * p.scale),
            };
            let (dx, dy) = (
                (x - p.outer.left) as f32 - cx,
                (y - p.outer.top) as f32 - cy,
            );
            let d = dx.hypot(dy).hypot(70. * p.scale);
            (dx / d, dy / d)
        } else {
            (0., 0.)
        };
        let update = |g: Host<'_>| {
            g.set_phase(t);
            g.set_look_x(eye.0);
            g.set_look_y(eye.1);
            g.set_blink(blink.max(0.06));
            g.set_lift((t * 1.9).sin());
        };
        update(h);
        if self.section == Section::Appearance
            && let Some(c) = &self.center
        {
            update(c.global::<Host>());
        }
    }
    pub(super) fn window_tick(&mut self, second: bool) {
        self.drag(false);
        if second {
            if self.desktop.refresh(&mut self.chat.settings.layout) {
                self.place(true);
                self.place_center();
                self.sync_settings();
            }
            if self.page == Page::Compact && !self.hidden && self.center.is_none() {
                let obscure = self.settings().fullscreen && self.desktop.fullscreen();
                if obscure != self.obscured {
                    self.obscured = obscure;
                    self.visible();
                }
            }
        }
        self.hover_tick();
        self.face();
        if self.page == Page::Compact && !self.hidden && !self.obscured && !self.desktop.dragging()
        {
            self.sync_compact();
            self.place(false);
        }
        if self.toast_until > 0 && self.now >= self.toast_until {
            self.toast_until = 0;
            self.host().set_toast("".into());
        }
    }
}
