//! Window placement, click-through geometry and three fixed shortcuts.
//! No XRecord listener. The compact island only needs the work area and a
//! fullscreen bit. Reading window contents belongs to a separately approved task.
use atleyra_core::layout::{Area, Layout, Placement, Surface};
use raw_window_handle::{HasWindowHandle, RawWindowHandle};
use slint::{
    PhysicalPosition, PhysicalSize, Window, platform::WindowEvent, winit_030::WinitWindowAccessor,
};
use x11rb::{
    connection::Connection,
    protocol::{
        Event,
        randr::ConnectionExt as _,
        shape::{ConnectionExt as _, SK, SO},
        xkb::{self, ConnectionExt as _},
        xproto::{
            AtomEnum, ClientMessageEvent, ClipOrdering, ConnectionExt as _, EventMask, GrabMode,
            KeyButMask, ModMask, Rectangle,
        },
    },
    rust_connection::RustConnection,
};

pub type Result<T> = std::result::Result<T, Box<dyn std::error::Error>>;

pub fn id(window: &Window) -> Result<u32> {
    Ok(match window.window_handle().window_handle()?.as_raw() {
        RawWindowHandle::Xlib(h) => h.window as u32,
        RawWindowHandle::Xcb(h) => h.window.get(),
        _ => return Err("Требуется X11 или XWayland".into()),
    })
}

fn wayland() -> bool {
    std::env::var("XDG_SESSION_TYPE").is_ok_and(|s| s.eq_ignore_ascii_case("wayland"))
        || std::env::var_os("WAYLAND_DISPLAY").is_some_and(|s| !s.is_empty())
}
#[derive(Clone, Copy, Debug, Eq, PartialEq)]
pub enum Hotkey {
    Open,
    Voice,
    Shield,
}
impl Hotkey {
    pub fn label(self) -> &'static str {
        match self {
            Self::Open => "Ctrl+Alt+O",
            Self::Voice => "Ctrl+Alt+Пробел",
            Self::Shield => "Ctrl+Alt+H",
        }
    }
}
#[derive(Clone, Copy)]
struct Gesture {
    handle: i32,
    start: (i32, i32),
    saved: Layout,
    bounds: Placement,
    moved: bool,
}
pub struct Desktop {
    pub conn: RustConnection,
    pub root: u32,
    pub areas: Vec<Area>,
    pub scale: f32,
    pub xwayland: bool,
    pub shortcuts: Vec<(Hotkey, u8)>,
    pub failed: Vec<Hotkey>,
    pub composited: bool,
    task_escape: Option<u8>,
    stop: bool,
    held: Vec<u8>,
    last: Option<Placement>,
    drag: Option<Gesture>,
}

impl Desktop {
    pub fn new() -> Result<Self> {
        let (conn, index) = x11rb::connect(None)?;
        let root = conn.setup().roots[index].root;
        let selection = conn
            .intern_atom(false, format!("_NET_WM_CM_S{index}").as_bytes())?
            .reply()?
            .atom;
        let composited = conn.get_selection_owner(selection)?.reply()?.owner != 0;
        // Desktop launchers and autostart may not pass either session
        // variable. Keep the same access boundary on an XWayland server.
        let xwayland = wayland() || conn.query_extension(b"XWAYLAND")?.reply()?.present;
        let mut d = Self {
            conn,
            root,
            scale: 1.,
            areas: Vec::new(),
            last: None,
            drag: None,
            shortcuts: Vec::new(),
            failed: Vec::new(),
            held: Vec::new(),
            xwayland,
            composited,
            task_escape: None,
            stop: false,
        };
        d.areas = d.monitors()?;
        Ok(d)
    }
    pub fn register(&mut self) {
        // Distinguish a held shortcut from a second deliberate press. This is
        // a per-connection setting, independent of the desktop repeat rate.
        let _ = self.detect_repeats();
        for (command, key) in [
            (Hotkey::Open, b'o'),
            (Hotkey::Voice, b' '),
            (Hotkey::Shield, b'h'),
        ] {
            if let Ok(code) = self.grab(u32::from(key), ModMask::CONTROL | ModMask::M1) {
                self.shortcuts.push((command, code))
            } else {
                self.failed.push(command);
            }
        }
    }
    fn detect_repeats(&self) -> Result<()> {
        if self.conn.xkb_use_extension(1, 0)?.reply()?.supported {
            let flag = xkb::PerClientFlag::DETECTABLE_AUTO_REPEAT;
            self.conn
                .xkb_per_client_flags(
                    xkb::ID::USE_CORE_KBD.into(),
                    flag,
                    flag,
                    Default::default(),
                    Default::default(),
                    Default::default(),
                )?
                .reply()?;
        }
        Ok(())
    }
    fn grab(&self, key: u32, modifiers: ModMask) -> Result<u8> {
        let setup = self.conn.setup();
        let reply = self
            .conn
            .get_keyboard_mapping(setup.min_keycode, setup.max_keycode - setup.min_keycode + 1)?
            .reply()?;
        let n = usize::from(reply.keysyms_per_keycode).max(1);
        let find = |symbol| {
            reply
                .keysyms
                .chunks(n)
                .position(|row| row.contains(&symbol))
        };
        // A Russian-only layout has no Latin keysyms; use the corresponding
        // positions of O and H on ЙЦУКЕН when the Latin group is absent.
        let code = find(key)
            .or_else(|| match key {
                0x6f => find(0x06dd),
                0x68 => find(0x06d2),
                _ => None,
            })
            .ok_or("Нет клавиши")? as u8
            + setup.min_keycode;
        let mut masks = Vec::new();
        for extra in [
            ModMask::default(),
            ModMask::LOCK,
            ModMask::M2,
            ModMask::LOCK | ModMask::M2,
        ] {
            let mask = modifiers | extra;
            let grab = self
                .conn
                .grab_key(
                    false,
                    self.root,
                    mask,
                    code,
                    GrabMode::ASYNC,
                    GrabMode::ASYNC,
                )?
                .check();
            if let Err(e) = grab {
                for old in masks {
                    let _ = self.conn.ungrab_key(code, self.root, old);
                }
                self.conn.flush()?;
                return Err(e.into());
            }
            masks.push(mask);
        }
        Ok(code)
    }
    // Outside the Atleyra window, Esc is only registered while an approved
    // task is live. Other keystrokes remain with the foreground application.
    pub fn escape(&mut self, enable: bool) -> bool {
        if enable {
            if self.task_escape.is_none() && !self.xwayland {
                self.task_escape = self.grab(0xff1b, ModMask::default()).ok();
            }
        } else if let Some(code) = self.task_escape.take() {
            for mask in [
                ModMask::default(),
                ModMask::LOCK,
                ModMask::M2,
                ModMask::LOCK | ModMask::M2,
            ] {
                let _ = self.conn.ungrab_key(code, self.root, mask);
            }
            let _ = self.conn.flush();
            self.stop = false;
        }
        self.task_escape.is_some()
    }
    pub fn take_stop(&mut self) -> bool {
        std::mem::take(&mut self.stop)
    }
    pub fn keys(&mut self) -> Vec<Hotkey> {
        let mut keys = vec![];
        while let Ok(Some(event)) = self.conn.poll_for_event() {
            match event {
                Event::KeyPress(e)
                    if e.response_type & 128 == 0 && !self.held.contains(&e.detail) =>
                {
                    if self.task_escape == Some(e.detail) {
                        self.stop = true;
                    }
                    if let Some((key, _)) =
                        self.shortcuts.iter().find(|(_, code)| *code == e.detail)
                    {
                        if !keys.contains(key) {
                            keys.push(*key);
                        }
                        self.held.push(e.detail);
                    }
                }
                Event::KeyRelease(e) => self.held.retain(|code| *code != e.detail),
                _ => {}
            }
        }
        keys
    }
    pub fn atom(&self, name: &str) -> Result<u32> {
        Ok(self.conn.intern_atom(false, name.as_bytes())?.reply()?.atom)
    }
    pub fn numbers(&self, id: u32, name: &str, ty: AtomEnum, max: u32) -> Result<Vec<u32>> {
        let r = self
            .conn
            .get_property(false, id, self.atom(name)?, ty, 0, max)?
            .reply()?;
        Ok(r.value32().map(|iter| iter.collect()).unwrap_or_default())
    }
    pub fn active(&self) -> Option<u32> {
        self.active_id().filter(|v| *v != 0)
    }
    // Keep an explicit X11 None (0) distinct from a missing property or a
    // failed read. A WM can briefly publish 0 when switching between clients.
    pub(crate) fn active_id(&self) -> Option<u32> {
        self.numbers(self.root, "_NET_ACTIVE_WINDOW", AtomEnum::WINDOW, 1)
            .ok()?
            .first()
            .copied()
    }
    pub fn fullscreen(&self) -> bool {
        if self.xwayland {
            return false;
        }
        self.active().is_some_and(|id| {
            self.numbers(id, "_NET_WM_STATE", AtomEnum::ATOM, 64)
                .is_ok_and(|state| {
                    self.atom("_NET_WM_STATE_FULLSCREEN")
                        .is_ok_and(|fs| state.contains(&fs))
                })
        })
    }
    pub fn activate(&self, xid: u32) -> Result<()> {
        let message =
            ClientMessageEvent::new(32, xid, self.atom("_NET_ACTIVE_WINDOW")?, [2, 0, 0, 0, 0]);
        self.conn
            .send_event(
                false,
                self.root,
                EventMask::SUBSTRUCTURE_NOTIFY | EventMask::SUBSTRUCTURE_REDIRECT,
                message,
            )?
            .check()?;
        Ok(())
    }
    pub fn focus(&self, w: &Window) {
        let _ = id(w).and_then(|x| self.activate(x));
        w.with_winit_window(|native| native.focus_window());
    }
    fn monitors(&self) -> Result<Vec<Area>> {
        let work = self.numbers(self.root, "_NET_WORKAREA", AtomEnum::CARDINAL, 256)?;
        let desk = self
            .numbers(self.root, "_NET_CURRENT_DESKTOP", AtomEnum::CARDINAL, 1)?
            .first()
            .copied()
            .unwrap_or_default();
        let work = work.chunks_exact(4).nth(desk as usize).map(|w| Area {
            left: w[0] as i32,
            top: w[1] as i32,
            width: w[2] as i32,
            height: w[3] as i32,
        });
        let mut areas = Vec::new();
        if let Some(monitors) = self
            .conn
            .randr_get_monitors(self.root, true)
            .ok()
            .and_then(|c| c.reply().ok())
        {
            let mut list = monitors.monitors;
            list.sort_by_key(|m| !m.primary);
            for m in list {
                let a = Area {
                    left: m.x as i32,
                    top: m.y as i32,
                    width: m.width as i32,
                    height: m.height as i32,
                };
                if a.width > 0 && a.height > 0 {
                    areas.push(work.and_then(|w| a.intersect(w)).unwrap_or(a));
                }
            }
        }
        if areas.is_empty() {
            let geom = self.conn.get_geometry(self.root)?.reply()?;
            areas.push(Area {
                left: 0,
                top: 0,
                width: geom.width as i32,
                height: geom.height as i32,
            });
        }
        Ok(areas)
    }
    pub fn refresh(&mut self, layout: &mut Layout) -> bool {
        if let Ok(areas) = self.monitors()
            && self.areas != areas
        {
            self.cancel(layout);
            self.areas = areas;
            if layout.monitor >= self.areas.len() {
                layout.monitor = 0;
            }
            return true;
        }
        false
    }
    pub fn area(&self, layout: &Layout) -> Area {
        self.areas
            .get(layout.monitor)
            .copied()
            .unwrap_or(self.areas[0])
    }
    pub fn place(
        &mut self,
        w: &Window,
        layout: &Layout,
        surface: Surface,
        force: bool,
    ) -> Result<Placement> {
        let placed = layout.place(self.area(layout), self.scale, surface);
        if force || self.last != Some(placed) {
            self.apply(w, placed, false)?;
            self.last = Some(placed);
        }
        Ok(placed)
    }
    pub fn apply(&self, w: &Window, p: Placement, transparent: bool) -> Result<()> {
        let bounds = p.outer;
        if (w.scale_factor() - p.scale).abs() > 0.0001 {
            w.try_dispatch_event(WindowEvent::ScaleFactorChanged {
                scale_factor: p.scale,
            })?;
        }
        let size = PhysicalSize::new(bounds.width as u32, bounds.height as u32);
        if w.size() != size {
            w.set_size(size);
        }
        let mask = if transparent {
            vec![]
        } else {
            rounded(bounds.width as u16, bounds.height as u16, p.radius)
        };
        self.conn
            .shape_rectangles(
                SO::SET,
                SK::INPUT,
                ClipOrdering::YX_SORTED,
                id(w)?,
                0,
                0,
                &mask,
            )?
            .check()?;
        if !self.composited && !transparent {
            self.conn
                .shape_rectangles(
                    SO::SET,
                    SK::BOUNDING,
                    ClipOrdering::YX_SORTED,
                    id(w)?,
                    0,
                    0,
                    &mask,
                )?
                .check()?;
        }
        w.set_position(PhysicalPosition::new(bounds.left, bounds.top));
        Ok(())
    }
    pub fn cursor(&self) -> Option<(i32, i32, bool)> {
        let r = self.conn.query_pointer(self.root).ok()?.reply().ok()?;
        Some((
            r.root_x as i32,
            r.root_y as i32,
            r.mask.contains(KeyButMask::BUTTON1),
        ))
    }
    pub fn dragging(&self) -> bool {
        self.drag.is_some()
    }
    pub fn start(&mut self, layout: Layout, handle: i32, press: Option<(i32, i32)>) {
        let start = press.or_else(|| self.cursor().map(|(x, y, _)| (x, y)));
        if let (Some(start), Some(bounds)) = (start, self.last) {
            self.drag = Some(Gesture {
                handle,
                start,
                saved: layout,
                bounds,
                moved: false,
            });
        }
    }
    pub fn cancel(&mut self, layout: &mut Layout) -> bool {
        if let Some(g) = self.drag.take() {
            *layout = g.saved;
            true
        } else {
            false
        }
    }
    pub fn drag(&mut self, layout: &mut Layout, release: bool) -> (bool, bool) {
        let Some(mut g) = self.drag else {
            return (false, false);
        };
        let Some((x, y, down)) = self.cursor() else {
            self.cancel(layout);
            return (true, true);
        };
        let (dx, dy) = (x - g.start.0, y - g.start.1);
        g.moved |= dx.abs().max(dy.abs()) >= 4;
        if g.moved {
            *layout = g.saved;
            if g.handle == 0 {
                layout.monitor = self
                    .areas
                    .iter()
                    .position(|a| a.contains(x, y))
                    .unwrap_or(layout.monitor);
                layout.move_to(
                    self.area(layout),
                    g.bounds,
                    g.bounds.outer.left + dx,
                    g.bounds.outer.top + dy,
                );
            } else {
                layout.resize(
                    g.bounds,
                    self.area(layout),
                    (g.handle & 1 != 0).then_some(dx),
                    (g.handle & 2 != 0).then_some(dy),
                );
            }
        }
        let done = release || !down;
        self.drag = (!done).then_some(g);
        (g.moved, done)
    }
}

fn rounded(w: u16, h: u16, r: u16) -> Vec<Rectangle> {
    let r = r.min(h / 2).min(w / 2);
    let mut rows = Vec::new();
    for y in 0..h {
        let dy = f32::from(r.saturating_sub(y.min(h - 1 - y))) - 0.5;
        let inset = if dy > 0. {
            (r as f32 - ((r as f32).powi(2) - dy * dy).sqrt()).round() as u16
        } else {
            0
        };
        rows.push(Rectangle {
            x: inset as i16,
            y: y as i16,
            width: w - 2 * inset,
            height: 1,
        });
    }
    rows
}
#[test]
fn click_through_corners() {
    for (w, h, r) in [(68, 48, 24), (156, 42, 21), (394, 604, 33)] {
        let rows = rounded(w, h, r);
        assert!(rows[0].x > 0 && rows[0].width < w);
        assert_eq!(rows[0].x, rows[h as usize - 1].x);
        assert_eq!(rows[h as usize / 2].width, w);
    }
}
