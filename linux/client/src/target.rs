//! Only enumerate client windows at the user's request. Require a local XRes
//! identity, process start time and EWMH metadata. An XID alone is never a grant.
use crate::desktop::Desktop;
use atleyra_core::{
    layout::Area,
    shield::{self, LOST},
};
use std::{fs, os::unix::fs::MetadataExt};
use x11rb::{
    connection::Connection,
    protocol::{
        Event,
        res::{ClientIdMask, ClientIdSpec, ConnectionExt as _},
        xproto::*,
    },
};
type Result<T> = std::result::Result<T, &'static str>;
pub const WAYLAND: &str =
    "Нужен сеанс Ubuntu на X11. Через XWayland нельзя гарантировать границы одного окна.";
pub const FOCUS: &str = "Активное окно сменилось. Задача остановлена.";
#[derive(Clone, Debug, Eq, PartialEq)]
pub struct Target {
    pub id: u32,
    pub pid: u32,
    pub start: u64,
    pub app: String,
    pub title: String,
    pub bounds: Area,
}
pub fn clean(text: &str, max: usize) -> bool {
    !text.trim().is_empty() && text.chars().count()<=max && !text.chars().any(|c|c.is_control()||matches!(c,'\u{2028}'..='\u{202e}'|'\u{2066}'..='\u{2069}'|'\u{200b}'..='\u{200f}'|'\u{feff}'))
}
fn text(d: &Desktop, id: u32, name: &str) -> Option<Vec<u8>> {
    let r = d
        .conn
        .get_property(false, id, d.atom(name).ok()?, AtomEnum::ANY, 0, 512)
        .ok()?
        .reply()
        .ok()?;
    (r.bytes_after == 0 && r.format == 8).then_some(r.value)
}
fn local_pid(d: &Desktop, id: u32) -> Option<u32> {
    let spec = ClientIdSpec {
        client: id,
        mask: ClientIdMask::LOCAL_CLIENT_PID,
    };
    let answer = d.conn.res_query_client_ids(&[spec]).ok()?.reply().ok()?;
    let actual = answer
        .ids
        .iter()
        .find(|c| c.spec.mask.contains(ClientIdMask::LOCAL_CLIENT_PID))?
        .value
        .first()
        .copied()?;
    if actual < 2 || actual == std::process::id() {
        return None;
    }
    if d.numbers(id, "_NET_WM_PID", AtomEnum::CARDINAL, 1)
        .ok()?
        .first()
        .is_some_and(|p| *p != actual)
    {
        return None;
    }
    Some(actual)
}
pub fn start_time(pid: u32) -> Option<u64> {
    let process = format!("/proc/{pid}");
    if fs::metadata(&process).ok()?.uid() != rustix::process::getuid().as_raw() {
        return None;
    }
    let stat = fs::read_to_string(format!("{process}/stat")).ok()?;
    stat.rsplit_once(')')?
        .1
        .split_whitespace()
        .nth(19)?
        .parse()
        .ok()
}
impl Target {
    pub fn label(&self) -> String {
        format!("{}  ·  {}", self.app, self.title)
    }
    pub fn inspect(d: &Desktop, id: u32) -> Option<Self> {
        if d.xwayland || id == 0 || id == d.root {
            return None;
        }
        let attributes = d.conn.get_window_attributes(id).ok()?.reply().ok()?;
        if attributes.map_state != MapState::VIEWABLE
            || attributes.override_redirect
            || attributes.class != WindowClass::INPUT_OUTPUT
        {
            return None;
        }
        let types = d
            .numbers(id, "_NET_WM_WINDOW_TYPE", AtomEnum::ATOM, 8)
            .ok()?;
        if !types.is_empty()
            && !types.contains(&d.atom("_NET_WM_WINDOW_TYPE_NORMAL").ok()?)
            && !types.contains(&d.atom("_NET_WM_WINDOW_TYPE_DIALOG").ok()?)
        {
            return None;
        }
        let states = d.numbers(id, "_NET_WM_STATE", AtomEnum::ATOM, 64).ok()?;
        if states.contains(&d.atom("_NET_WM_STATE_HIDDEN").ok()?) {
            return None;
        }
        let pid = local_pid(d, id)?;
        let start = start_time(pid)?;
        let geom = d.conn.get_geometry(id).ok()?.reply().ok()?;
        let pos = d
            .conn
            .translate_coordinates(id, d.root, 0, 0)
            .ok()?
            .reply()
            .ok()?;
        let bounds = Area {
            left: pos.dst_x as i32,
            top: pos.dst_y as i32,
            width: geom.width as i32,
            height: geom.height as i32,
        };
        if !d.areas.iter().any(|a| a.intersect(bounds).is_some()) {
            return None;
        }
        let title =
            String::from_utf8(text(d, id, "_NET_WM_NAME").or_else(|| text(d, id, "WM_NAME"))?)
                .ok()?;
        let class = text(d, id, "WM_CLASS")?;
        let app =
            String::from_utf8(class.split(|v| *v == 0).rfind(|s| !s.is_empty())?.to_vec()).ok()?;
        if !clean(&title, 510) || !clean(&app, 120) {
            return None;
        }
        Some(Self {
            id,
            pid,
            start,
            app,
            title,
            bounds,
        })
    }
    pub fn matches(&self, d: &Desktop) -> bool {
        Self::inspect(d, self.id).as_ref() == Some(self)
    }
}
pub fn list(d: &Desktop, lite: bool, capture: bool) -> Result<Vec<Target>> {
    if d.xwayland {
        return Err(WAYLAND);
    }
    let mut ids = d
        .numbers(d.root, "_NET_CLIENT_LIST_STACKING", AtomEnum::WINDOW, 512)
        .map_err(|_| LOST)?;
    if ids.is_empty() {
        ids = d
            .numbers(d.root, "_NET_CLIENT_LIST", AtomEnum::WINDOW, 512)
            .map_err(|_| LOST)?;
    }
    let mut targets = vec![];
    for id in ids.into_iter().rev() {
        if let Some(t) = Target::inspect(d, id)
            && (!capture || shield::dimensions(t.bounds.width, t.bounds.height, lite))
            && !targets.iter().any(|old: &Target| old.id == id)
        {
            targets.push(t);
        }
        if targets.len() == 80 {
            break;
        }
    }
    if targets.is_empty() {
        return Err("Нет подходящих видимых окон X11 с проверяемым владельцем.");
    }
    Ok(targets)
}

/// Keep a separate event queue so a change and restoration between two
/// snapshots still revokes the grant. Dropping the guard drops all watches.
pub struct Guard {
    pub desktop: Desktop,
    pub target: Target,
    names: [u32; 3],
    lost: bool,
}
impl Guard {
    pub fn new(target: &Target) -> Result<Self> {
        let d = Desktop::new().map_err(|_| LOST)?;
        if !target.matches(&d) {
            return Err(LOST);
        }
        let names = [
            d.atom("_NET_WM_NAME").map_err(|_| LOST)?,
            d.atom("WM_NAME").map_err(|_| LOST)?,
            d.atom("_NET_WM_PID").map_err(|_| LOST)?,
        ];
        d.conn
            .change_window_attributes(
                target.id,
                &ChangeWindowAttributesAux::default()
                    .event_mask(EventMask::PROPERTY_CHANGE | EventMask::STRUCTURE_NOTIFY),
            )
            .map_err(|_| LOST)?
            .check()
            .map_err(|_| LOST)?;
        let mut guard = Self {
            desktop: d,
            target: target.clone(),
            names,
            lost: false,
        };
        guard.validate()?;
        Ok(guard)
    }
    pub fn events(&mut self) -> Result<()> {
        if self.lost {
            return Err(LOST);
        }
        loop {
            let stale = match self.desktop.conn.poll_for_event() {
                Ok(Some(
                    Event::DestroyNotify(_) | Event::UnmapNotify(_) | Event::ReparentNotify(_),
                )) => true,
                Ok(Some(Event::PropertyNotify(e))) => self.names.contains(&e.atom),
                Ok(Some(Event::ConfigureNotify(e))) => {
                    i32::from(e.width) != self.target.bounds.width
                        || i32::from(e.height) != self.target.bounds.height
                }
                Ok(Some(_)) => false,
                Ok(None) => return Ok(()),
                Err(_) => true,
            };
            if stale {
                self.lost = true;
                return Err(LOST);
            }
        }
    }
    pub fn validate(&mut self) -> Result<()> {
        self.events()?;
        if !self.target.matches(&self.desktop) {
            self.lost = true;
            return Err(LOST);
        }
        self.events()
    }
    fn focus_owner(&mut self, also: &[u32], handoff: bool) -> Result<u32> {
        self.validate()?;
        match self.desktop.active_id() {
            Some(0) if handoff => Ok(0),
            Some(id) if id != 0 && (id == self.target.id || also.contains(&id)) => Ok(id),
            _ => {
                self.lost = true;
                Err(FOCUS)
            }
        }
    }
    pub fn active(&mut self, also: &[u32]) -> Result<u32> {
        self.focus_owner(also, false)
    }
    /// Only while waiting for an activation we just requested. The WM can
    /// release the old focus first. A gap never authorizes reading or input.
    pub(crate) fn activation_ready(&mut self, also: &[u32]) -> Result<bool> {
        Ok(self.focus_owner(also, true)? == self.target.id)
    }
}
