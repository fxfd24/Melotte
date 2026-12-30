use super::*;
use slint::{
    CloseRequestResponse,
    platform::WindowEvent as SlintEvent,
    winit_030::{
        EventResult,
        winit::event::{ElementState, MouseButton, MouseScrollDelta, WindowEvent},
        winit::keyboard::{Key, KeyCode, ModifiersState, PhysicalKey},
    },
};
use std::{cell::Cell, rc::Weak};

// Slint matches editing shortcuts by Latin text. On a Russian layout the
// physical copy key produces Cyrillic "с". Keep ordinary input, alternative
// Latin layouts, AltGr and system shortcuts on their normal path.
fn editing_key(
    modifiers: ModifiersState,
    physical: PhysicalKey,
    key: &Key,
) -> Option<&'static str> {
    if !matches!(key, Key::Character(c) if !c.is_ascii()) {
        return None;
    }
    let PhysicalKey::Code(code) = physical else {
        return None;
    };
    if modifiers == (ModifiersState::CONTROL | ModifiersState::SHIFT) && code == KeyCode::KeyZ {
        return Some("z");
    }
    if modifiers != ModifiersState::CONTROL {
        return None;
    }
    match code {
        KeyCode::KeyA => Some("a"),
        KeyCode::KeyC => Some("c"),
        KeyCode::KeyV => Some("v"),
        KeyCode::KeyX => Some("x"),
        KeyCode::KeyZ => Some("z"),
        _ => None,
    }
}

#[derive(Clone, Copy, Debug, Eq, PartialEq)]
pub(super) enum Place {
    Island,
    Center,
    Output,
}
#[derive(Debug)]
pub(super) enum Signal {
    Act(Place, i32, String, i32),
    Field(Place, i32, String, String),
    Enter(Place, i32, bool, bool),
    Mask(f32, f32, f32, f32),
    Focus(Place, bool),
    Close(Place),
    Mapped(Place),
    PointerReady(u32, Placement),
    Pointer(bool),
    Middle,
    Right,
    Left(Option<(i32, i32)>),
    Wheel(i8, bool),
    Tools,
    Drop(PathBuf),
    Dpi(f32),
}
#[derive(Clone)]
pub(super) struct Dispatch {
    send: mpsc::Sender<Signal>,
    pending: Rc<Cell<bool>>,
    state: Rc<RefCell<Weak<RefCell<App>>>>,
    token: Rc<Cell<i32>>,
}
impl Dispatch {
    pub fn new() -> (Self, mpsc::Receiver<Signal>) {
        let (send, rx) = mpsc::channel();
        (
            Self {
                send,
                pending: Rc::default(),
                state: Rc::default(),
                token: Rc::default(),
            },
            rx,
        )
    }
    pub fn connect(&self, state: Weak<RefCell<App>>) {
        *self.state.borrow_mut() = state;
    }
    pub fn review(&self, token: i32) {
        self.token.set(token);
    }
    pub(super) fn queue(&self, event: Signal) {
        if self.send.send(event).is_err() || self.pending.replace(true) {
            return;
        }
        let weak = self.state.borrow().clone();
        let pending = self.pending.clone();
        // Window callbacks can be nested (e.g. moving or focusing a window).
        // Drain the queue after Slint has finished dispatching the current input.
        Timer::single_shot(Duration::ZERO, move || {
            pending.set(false);
            if let Some(state) = weak.upgrade() {
                state.borrow_mut().drain();
            }
        });
    }
    pub fn bind(&self, h: Host<'_>, place: Place) {
        let icons = RefCell::new(crate::icons::Icons::default());
        h.on_glyph(move |key| icons.borrow_mut().glyph(&key));
        let d = self.clone();
        h.on_act(move |cmd, arg| d.queue(Signal::Act(place, d.token.get(), cmd.to_string(), arg)));
        let d = self.clone();
        h.on_field(move |cmd, text| {
            d.queue(Signal::Field(
                place,
                d.token.get(),
                cmd.to_string(),
                text.to_string(),
            ))
        });
        let d = self.clone();
        h.on_enter(move |down, repeat| d.queue(Signal::Enter(place, d.token.get(), down, repeat)));
        let d = self.clone();
        h.on_mask(move |a, b, c, e| d.queue(Signal::Mask(a, b, c, e)));
    }
    pub fn native(&self, w: &slint::Window, place: Place) {
        let d = self.clone();
        w.on_close_requested(move || {
            d.queue(Signal::Close(place));
            CloseRequestResponse::KeepWindowShown
        });
        let d = self.clone();
        let mut modifiers = ModifiersState::empty();
        let mut cursor = None;
        let mut first_frame = place == Place::Island;
        w.on_winit_window_event(move |window, e| {
            match e {
                WindowEvent::RedrawRequested if first_frame => {
                    // The initial X11 surface can still have the chat dimensions
                    // when the first compact frame is swapped. A static island
                    // (including Lite) has no animation to paint it again.
                    first_frame = false;
                    window.with_winit_window(|w| w.request_redraw());
                }
                WindowEvent::ModifiersChanged(m) => modifiers = m.state(),
                WindowEvent::KeyboardInput {
                    event,
                    is_synthetic: false,
                    ..
                } => {
                    if modifiers == ModifiersState::CONTROL
                        && place == Place::Island
                        && event.physical_key == KeyCode::Comma
                        && event.state == ElementState::Pressed
                    {
                        if !event.repeat {
                            d.queue(Signal::Tools);
                        }
                        return EventResult::PreventDefault;
                    }
                    if let Some(key) =
                        editing_key(modifiers, event.physical_key, &event.logical_key)
                    {
                        let text = key.into();
                        window.dispatch_event(match event.state {
                            ElementState::Pressed if event.repeat => {
                                SlintEvent::KeyPressRepeated { text }
                            }
                            ElementState::Pressed => SlintEvent::KeyPressed { text },
                            ElementState::Released => SlintEvent::KeyReleased { text },
                        });
                        return EventResult::PreventDefault;
                    }
                }
                WindowEvent::Focused(v) => {
                    if !v {
                        modifiers = ModifiersState::empty();
                    }
                    d.queue(Signal::Focus(place, *v));
                }
                WindowEvent::ScaleFactorChanged { scale_factor, .. } if place == Place::Island => {
                    d.queue(Signal::Dpi(*scale_factor as f32))
                }
                WindowEvent::CursorEntered { .. } if place == Place::Island => {
                    d.queue(Signal::Pointer(true))
                }
                WindowEvent::CursorLeft { .. } if place == Place::Island => {
                    cursor = None;
                    d.queue(Signal::Pointer(false))
                }
                WindowEvent::CursorMoved { position, .. } if place == Place::Island => {
                    cursor = Some((position.x.round() as i32, position.y.round() as i32));
                }
                WindowEvent::Moved(_) | WindowEvent::Resized(_) => cursor = None,
                WindowEvent::MouseInput {
                    button: MouseButton::Middle,
                    state: ElementState::Pressed,
                    ..
                } if place == Place::Island => d.queue(Signal::Middle),
                WindowEvent::MouseInput {
                    button: MouseButton::Right,
                    state: ElementState::Released,
                    ..
                } if place == Place::Island => d.queue(Signal::Right),
                WindowEvent::MouseInput {
                    button: MouseButton::Left,
                    state: ElementState::Pressed,
                    ..
                } if place == Place::Island => {
                    // Use the position from the event stream. A pointer query after
                    // dispatch may already see the far end of a fast drag.
                    let press = cursor.map(|(x, y)| {
                        let origin = window.position();
                        (origin.x + x, origin.y + y)
                    });
                    d.queue(Signal::Left(press));
                }
                WindowEvent::MouseWheel { delta, .. } if place == Place::Island => {
                    let n = match delta {
                        MouseScrollDelta::LineDelta(_, y) => *y,
                        MouseScrollDelta::PixelDelta(p) => p.y as f32,
                    };
                    if n != 0. {
                        d.queue(Signal::Wheel(
                            if n > 0. { 2 } else { -2 },
                            modifiers.control_key(),
                        ));
                    }
                    if modifiers.control_key() {
                        return EventResult::PreventDefault;
                    }
                }
                WindowEvent::DroppedFile(path) if place == Place::Island => {
                    d.queue(Signal::Drop(path.clone()))
                }
                _ => {}
            }
            EventResult::Propagate
        });
    }
    pub fn mapped<C: ComponentHandle + 'static>(&self, component: &C, place: Place) {
        let weak = component.as_weak();
        let d = self.clone();
        let _ = slint::spawn_local(async move {
            if let Some(c) = weak.upgrade() {
                if c.window().winit_window().await.is_ok() {
                    d.queue(Signal::Mapped(place));
                } else {
                    d.queue(Signal::Close(place));
                }
            }
        });
    }
    pub fn schedule(&self, timer: &Timer, ms: u64) {
        let weak = self.state.borrow().clone();
        timer.start(
            TimerMode::SingleShot,
            Duration::from_millis(ms),
            move || {
                if let Some(state) = weak.upgrade() {
                    state.borrow_mut().pulse();
                }
            },
        );
    }
}
impl App {
    fn active(&self, place: Place) -> bool {
        if self.center.is_some() {
            place == Place::Center
        } else {
            place == Place::Island
        }
    }
    fn drain(&mut self) {
        self.clock();
        while let Ok(event) = self.receiver.try_recv() {
            if self.exiting {
                return;
            }
            self.receive(event);
            self.changed();
        }
    }
    fn receive(&mut self, event: Signal) {
        match event {
            Signal::Close(Place::Center) => self.close_center(),
            Signal::Close(Place::Output) => self.stop_preview(),
            Signal::Close(Place::Island) => self.exit(),
            Signal::Mapped(place) => self.mapped(place),
            Signal::PointerReady(id, placement) => self.map_glass(id, placement),
            Signal::Dpi(scale) => {
                self.desktop.scale = scale;
                self.place(true);
                self.place_center();
            }
            Signal::Focus(place, on) => self.window_focus(place, on),
            Signal::Pointer(enter) => self.pointer(enter),
            Signal::Mask(x, y, u, v) if self.review.is_none() => self.mask((x, y), (u, v)),
            Signal::Tools
                if self.review.is_none() && self.flight.is_none() && self.page == Page::Chat =>
            {
                self.chat_command("tools", 0)
            }
            Signal::Left(press) => {
                self.pressed_at = press;
                self.hover_open = false;
                self.blur_at = None;
            }
            Signal::Right if self.review.is_none() && self.center.is_none() => {
                self.cancel_grab();
                if self.flight.is_some() {
                    self.stop();
                } else if self.talk().get_tools() {
                    self.chat_command("tools", 0);
                } else if self.page == Page::Options {
                    self.open_chat();
                } else {
                    self.options();
                }
            }
            Signal::Wheel(n, true) if self.page == Page::Chat && self.review.is_none() => {
                self.preference("zoom", i32::from(n))
            }
            Signal::Wheel(n, _)
                if (self.page == Page::Compact || self.page == Page::Widgets)
                    && self.review.is_none() =>
            {
                self.volume(Volume::By(n), false);
            }
            Signal::Middle if self.review.is_none() => self.media(MediaCommand::Toggle),
            Signal::Drop(path)
                if self.review.is_none()
                    && !self.busy()
                    && self.center.is_none()
                    && self.dragging_file.is_none() =>
            {
                self.add_files(vec![path])
            }
            Signal::Enter(place, token, down, repeat) if self.active(place) => {
                let review = (self.review.is_some() && self.token == token).then_some(token as u64);
                let focused = self.focused[place as usize];
                if down {
                    self.keys.press(review, focused, repeat);
                } else if self.keys.release(review, focused && !repeat) {
                    self.confirm(token, None);
                }
            }
            Signal::Field(place, token, cmd, text) if self.active(place) => {
                if self.review.is_some() {
                    if cmd == "confirm-text" && token == self.token {
                        self.confirm(token, Some(text));
                    }
                } else if token == 0 {
                    match cmd.as_str() {
                        "submit" | "tip" => self.submit(&text, cmd == "tip"),
                        "find-city"
                            if place == Place::Center && self.section == Section::Appearance =>
                        {
                            self.search_city(&text, weather::Search::Settings)
                        }
                        "model-search" => self.model_page(true),
                        _ => {}
                    }
                }
            }
            Signal::Act(Place::Island, 0, cmd, n)
                if self.center.is_some()
                    && self.review.is_none()
                    && matches!(cmd.as_str(), "chat" | "grab" | "release" | "cancel-grab") =>
            {
                self.act(&cmd, n)
            }
            Signal::Act(place, token, cmd, n) if self.active(place) => {
                if self.review.is_some() {
                    if token != self.token {
                        return;
                    }
                    match cmd.as_str() {
                        "cancel" | "escape" => self.cancel_review(),
                        "dialog-option" => self.option(n as usize),
                        "confirm" => self.confirm(n, None),
                        "toast-hide" => self.host().set_toast("".into()),
                        _ => {}
                    }
                } else if token == 0 {
                    self.act(&cmd, n);
                }
            }
            _ => {}
        }
    }
    fn act(&mut self, cmd: &str, n: i32) {
        match cmd {
            "quit" => self.exit(),
            "escape" => self.escape(),
            "fold" => self.fold(),
            "chat" => self.open_chat(),
            "pin" => {
                self.pinned = !self.pinned;
                self.sync_settings();
            }
            "grab" => self.grab(n),
            "release" => self.release(),
            "cancel-grab" => self.cancel_grab(),
            "toast-hide" => self.host().set_toast("".into()),
            "widgets" | "widget" => self.widgets(n, false),
            "options" => self.options(),
            "center" | "section" => {
                if let Some(section) = Section::ALL.get(n as usize) {
                    self.open_center(*section);
                }
            }
            "min-center" | "move-center" | "close-center" => self.center_window(cmd),
            "stop" => self.stop(),
            "models" => self.choose_brain(),
            "actions" => self.toggle_actions(),
            "voice" => self.voice(),
            "tools" | "history" | "edited" | "new-chat" | "thread" | "remove-thread"
            | "save-chats" | "tour" | "next" | "pause-tour" | "end-tour" | "choice" | "copy"
            | "handoff" => self.chat_command(cmd, n),
            "clock" | "start-time" | "reset-time" | "lap" | "adjust" | "preset" | "media"
            | "quick" | "volume" | "mute" | "begin-seek" | "seek" | "pick-files"
            | "remove-file" | "clear-files" | "reveal" | "drag-file" => self.widget_command(cmd, n),
            "accent" | "scale" | "dock" | "monitor" | "hover" | "motion" | "show-volume"
            | "track" | "auto" | "fullscreen" | "notifications" | "private" | "format" | "zoom"
            | "view" | "face" | "forget" | "set-city" | "look" | "cover" | "duration"
            | "music-quick" | "dwell" | "hover-title" | "paused" | "performance" => {
                self.preference(cmd, n)
            }
            "mask-undo" | "mask-all" | "shield-choose" | "shield-example" | "shield-pause"
            | "shield-stop" | "shield-output" => self.shield_command(cmd),
            "filter" | "models-page" | "builtin" | "model-info" | "model-action"
            | "remove-model" | "ollama" | "learn" | "skill-plan" | "rename" | "skill-toggle"
            | "skill-delete" | "clear-skills" | "link" => self.center_command(cmd, n),
            "check" | "update" | "auto-updates" | "skip" | "story" | "story-zoom"
            | "story-pause" | "blog" | "stop-download" => self.release_command(cmd, n),
            _ => {}
        }
    }
    fn shortcut(&mut self, key: Hotkey) {
        match key {
            Hotkey::Shield => self.hide_frame(),
            Hotkey::Open if self.review.is_some() => self.focus(true),
            Hotkey::Open => self.open_chat(),
            Hotkey::Voice if self.review.is_none() && (self.voice.is_some() || !self.busy()) => {
                self.open_chat();
                self.voice();
            }
            _ => {}
        }
    }
    pub(super) fn pulse(&mut self) {
        if self.exiting {
            return;
        }
        self.drain();
        if self.exiting {
            return;
        }
        for key in self.desktop.keys() {
            self.shortcut(key);
        }
        if self.desktop.take_stop() && self.flight.is_some() {
            self.dismiss();
            self.stop();
        }
        while let Ok(event) = self.tray.recv.try_recv() {
            self.tray_event(event);
        }
        if self.exiting {
            return;
        }
        if self.instance.reopen() {
            if self.review.is_some() {
                self.focus(true);
            } else {
                self.open_chat();
            }
        }
        let second = self.now / 1000 != self.last_second;
        if second {
            self.last_second = self.now / 1000;
        }
        self.poll_workers();
        self.poll_ai();
        self.poll_task();
        self.poll_preview();
        self.poll_widgets(second);
        self.window_tick(second);
        self.tour_tick();
        self.changed();
        let delay = if self.desktop.dragging() {
            13
        } else if self.page == Page::Widgets && self.dash().get_watch() && self.stopwatch.running()
        {
            32
        } else if self.quick.open
            || self.busy()
            || self.preview.is_some()
            || self.hovering
            || self.review.is_some()
        {
            48
        } else if self.page != Page::Compact || self.center.is_some() {
            78
        } else if self.hidden || self.obscured || !self.animate() {
            195
        } else {
            125
        };
        self.dispatch.schedule(&self.tick, delay);
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn editing_shortcuts_leave_text_and_other_combinations_unchanged() {
        let ctrl = ModifiersState::CONTROL;
        let key =
            |m, code, s: &str| editing_key(m, PhysicalKey::Code(code), &Key::Character(s.into()));
        for (code, letter, mapped) in [
            (KeyCode::KeyA, "ф", "a"),
            (KeyCode::KeyC, "с", "c"),
            (KeyCode::KeyX, "ч", "x"),
            (KeyCode::KeyV, "м", "v"),
            (KeyCode::KeyZ, "я", "z"),
        ] {
            assert_eq!(key(ctrl, code, letter), Some(mapped));
            assert_eq!(key(ModifiersState::empty(), code, letter), None);
            assert_eq!(key(ctrl | ModifiersState::ALT, code, letter), None);
            assert_eq!(key(ctrl | ModifiersState::SUPER, code, letter), None);
            assert_eq!(key(ctrl, code, "q"), None);
        }
        let shifted = ctrl | ModifiersState::SHIFT;
        assert_eq!(key(shifted, KeyCode::KeyZ, "Я"), Some("z"));
        assert_eq!(key(shifted, KeyCode::KeyV, "М"), None);
        assert_eq!(key(ctrl, KeyCode::KeyD, "в"), None);
    }
}
