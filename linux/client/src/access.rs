//! AT-SPI is opened only for an explicitly approved local process. We use the
//! registry only for bus identities, never collect a desktop accessibility tree.
use crate::{
    target::{Guard, Target},
    transfer::{Cancel, Result},
};
use atleyra_core::{
    layout::Area,
    permit::{self, Bound, CHANGED, Control, Kind, Op, PROTECTED, Scene},
    task,
};
use std::{
    collections::{HashSet, VecDeque},
    time::{Duration, Instant},
};
use x11rb::protocol::xproto::AtomEnum;
use zbus::{
    blocking::{Connection, Proxy, connection::Builder},
    zvariant::{OwnedObjectPath, OwnedValue, Value},
};
const UNAVAILABLE: &str = "AT-SPI не предоставил доступ к этому окну. Выполни шаг вручную.";
const INCOMPLETE: &str = "Не удалось безопасно прочитать все доступные элементы окна.";
const FAILED: &str = "Приложение не подтвердило действие. Не буду повторять.";
const ACCESSIBLE: &str = "org.a11y.atspi.Accessible";
const COMPONENT: &str = "org.a11y.atspi.Component";
const ACTION: &str = "org.a11y.atspi.Action";
const TEXT: &str = "org.a11y.atspi.Text";
const EDITABLE: &str = "org.a11y.atspi.EditableText";
const SELECTION: &str = "org.a11y.atspi.Selection";
const VALUE: &str = "org.a11y.atspi.Value";
const PROPS: &str = "org.freedesktop.DBus.Properties";
type Object = (String, OwnedObjectPath);
#[derive(Debug, Clone)]
struct Entry {
    object: Object,
    parent: Object,
    index: i32,
    action: Option<i32>,
    selectable: bool,
}
pub struct Access {
    bus: Connection,
    frame: Object,
    target: Target,
    entries: Vec<(String, Entry)>,
}
fn proxy<'a>(bus: &'a Connection, node: &'a Object, interface: &'static str) -> Result<Proxy<'a>> {
    Proxy::new(bus, node.0.as_str(), node.1.as_str(), interface).map_err(|_| UNAVAILABLE)
}
fn property(bus: &Connection, obj: &Object, interface: &str, name: &str) -> Result<OwnedValue> {
    proxy(bus, obj, PROPS)?
        .call("Get", &(interface, name))
        .map_err(|_| INCOMPLETE)
}
fn label(bus: &Connection, node: &Object) -> Result<String> {
    String::try_from(property(bus, node, ACCESSIBLE, "Name")?).map_err(|_| INCOMPLETE)
}
fn children(bus: &Connection, node: &Object) -> Result<Vec<Object>> {
    proxy(bus, node, ACCESSIBLE)?
        .call("GetChildren", &())
        .map_err(|_| INCOMPLETE)
}
fn state(bus: &Connection, node: &Object) -> Result<Vec<u32>> {
    proxy(bus, node, ACCESSIBLE)?
        .call("GetState", &())
        .map_err(|_| INCOMPLETE)
}
fn flag(states: &[u32], i: usize) -> bool {
    states.get(i / 32).is_some_and(|v| v & (1 << (i % 32)) != 0)
}
fn role(bus: &Connection, node: &Object) -> Result<u32> {
    proxy(bus, node, ACCESSIBLE)?
        .call("GetRole", &())
        .map_err(|_| INCOMPLETE)
}
fn interfaces(bus: &Connection, node: &Object) -> Result<Vec<String>> {
    proxy(bus, node, ACCESSIBLE)?
        .call("GetInterfaces", &())
        .map_err(|_| INCOMPLETE)
}
fn rect(bus: &Connection, node: &Object) -> Result<Area> {
    let (left, top, width, height): (i32, i32, i32, i32) = proxy(bus, node, COMPONENT)?
        .call("GetExtents", &(0u32,))
        .map_err(|_| INCOMPLETE)?;
    if width > 131072 || height > 131072 || width < 0 || height < 0 || left > 131072 || top > 131072
    {
        return Err(INCOMPLETE);
    }
    Ok(Area {
        left,
        top,
        width,
        height,
    })
}
fn frame_box(guard: &Guard) -> Area {
    let b = guard.target.bounds;
    if let Ok(v) =
        guard
            .desktop
            .numbers(guard.target.id, "_NET_FRAME_EXTENTS", AtomEnum::CARDINAL, 4)
        && let [l, r, t, d] = v[..]
        && v.iter().all(|n| *n < 256)
    {
        Area {
            left: b.left - l as i32,
            top: b.top - t as i32,
            width: b.width + (l + r) as i32,
            height: b.height + (t + d) as i32,
        }
    } else {
        b
    }
}
fn action(bus: &Connection, node: &Object) -> Option<i32> {
    let options: Vec<(String, String, String)> = proxy(bus, node, ACTION)
        .ok()?
        .call("GetActions", &())
        .ok()?;
    let mut list = options.iter().enumerate().filter(|(_, a)| {
        matches!(
            a.0.to_lowercase().as_str(),
            "click" | "press" | "activate" | "open" | "нажать" | "активировать" | "открыть"
        )
    });
    let (index, _) = list.next()?;
    list.next().is_none().then_some(index as i32)
}
fn open_bus() -> Result<Connection> {
    let session = Builder::session()
        .and_then(|b| b.method_timeout(Duration::from_secs(2)).build())
        .map_err(|_| UNAVAILABLE)?;
    let address: String = Proxy::new(&session, "org.a11y.Bus", "/org/a11y/bus", "org.a11y.Bus")
        .map_err(|_| UNAVAILABLE)?
        .call("GetAddress", &())
        .map_err(|_| UNAVAILABLE)?;
    if !address.starts_with("unix:") || address.contains(';') {
        return Err(UNAVAILABLE);
    }
    Builder::address(address.as_str())
        .and_then(|b| b.method_timeout(Duration::from_millis(650)).build())
        .map_err(|_| UNAVAILABLE)
}
fn frame(bus: &Connection, guard: &Guard, cancel: &Cancel) -> Result<Object> {
    let registry = (
        "org.a11y.atspi.Registry".to_string(),
        OwnedObjectPath::try_from("/org/a11y/atspi/accessible/root").map_err(|_| UNAVAILABLE)?,
    );
    let daemon = Proxy::new(
        bus,
        "org.freedesktop.DBus",
        "/org/freedesktop/DBus",
        "org.freedesktop.DBus",
    )
    .map_err(|_| UNAVAILABLE)?;
    let outside = frame_box(guard);
    let target = &guard.target;
    let mut matching = None;
    let apps = children(bus, &registry)?;
    if apps.len() > 256 {
        return Err(INCOMPLETE);
    }
    for app in apps {
        cancel.check()?;
        if !app.0.starts_with(':') {
            continue;
        }
        let pid: zbus::Result<u32> = daemon.call("GetConnectionUnixProcessID", &(app.0.as_str(),));
        if pid.ok() != Some(target.pid) {
            continue;
        }
        let windows = children(bus, &app)?;
        if windows.len() > 128 {
            return Err(INCOMPLETE);
        }
        for node in windows {
            cancel.check()?;
            if app.0 != node.0 || !matches!(role(bus, &node)?, 16 | 23 | 69) {
                continue;
            }
            let bounds = rect(bus, &node)?;
            if bounds != target.bounds && bounds != outside {
                continue;
            }
            if label(bus, &node)? != target.title {
                continue;
            }
            if matching.is_some() {
                return Err(CHANGED);
            }
            matching = Some(node);
        }
    }
    matching.ok_or(UNAVAILABLE)
}
impl Access {
    pub fn connect(guard: &mut Guard, cancel: &Cancel) -> Result<Self> {
        guard.validate()?;
        cancel.check()?;
        let bus = open_bus()?;
        let frame = frame(&bus, guard, cancel)?;
        guard.validate()?;
        Ok(Self {
            bus,
            frame,
            target: guard.target.clone(),
            entries: vec![],
        })
    }
    pub fn snapshot(&mut self, guard: &mut Guard, bound: &Bound, cancel: &Cancel) -> Result<Scene> {
        guard.validate()?;
        cancel.check()?;
        let target = &self.target;
        if guard.target != *target
            || bound.window != target.id
            || bound.pid != target.pid
            || bound.started != target.start
        {
            return Err(CHANGED);
        }
        let outer = rect(&self.bus, &self.frame)?;
        if outer != target.bounds && outer != frame_box(guard)
            || label(&self.bus, &self.frame)? != target.title
        {
            return Err(CHANGED);
        }
        if task::sensitive(&target.title) {
            return Err(PROTECTED);
        }
        let mut scene = Scene {
            bound: bound.clone(),
            app: target.app.clone(),
            title: target.title.clone(),
            controls: vec![],
            truncated: false,
            protected: false,
        };
        self.entries.clear();
        let mut visited = HashSet::new();
        let mut queue = VecDeque::from([(self.frame.clone(), false, false)]);
        let start = Instant::now();
        while let Some((parent, inside_row, can_select)) = queue.pop_front() {
            cancel.check()?;
            if start.elapsed() > Duration::from_secs(4) {
                return Err(INCOMPLETE);
            }
            let list = children(&self.bus, &parent)?;
            if list.len() + visited.len() > 360 {
                scene.truncated = true;
                break;
            }
            for (index, obj) in list.into_iter().enumerate() {
                cancel.check()?;
                if obj.0 != self.frame.0 || !visited.insert(obj.1.clone()) {
                    return Err(INCOMPLETE);
                }
                let state = state(&self.bus, &obj)?;
                if flag(&state, 6) || flag(&state, 27) {
                    return Err(CHANGED);
                }
                let role = role(&self.bus, &obj)?;
                // AT-SPI ROLE_PASSWORD_TEXT / ROLE_TERMINAL. Never read names or values.
                if matches!(role, 40 | 60) {
                    return Err(PROTECTED);
                }
                if !flag(&state, 25) || !flag(&state, 30) {
                    continue;
                }
                let ifaces = interfaces(&self.bus, &obj)?;
                let has = |name: &str| ifaces.iter().any(|i| i == name);
                if !has(COMPONENT) {
                    return Err(INCOMPLETE);
                }
                let bounds = rect(&self.bus, &obj)?;
                // Reject offscreen virtualized rows and inspect geometry before names.
                let Some(visible) = target.bounds.intersect(bounds) else {
                    continue;
                };
                if visible != bounds && (flag(&state, 7) || matches!(role, 32 | 56 | 90 | 91)) {
                    return Err(INCOMPLETE);
                }
                let edit = flag(&state, 7) && has(EDITABLE) && has(TEXT);
                let kind = if edit {
                    Kind::Edit
                } else {
                    match role {
                        32 | 56 | 90 | 91 => Kind::Row,
                        7 | 35 | 37 | 43 | 44 | 62 | 88 | 129 => Kind::Button,
                        48 if has(VALUE) && flag(&state, 29) => Kind::Scroll,
                        _ => Kind::Label,
                    }
                };
                if !matches!(role, 40 | 60 | 79 | 61 | 29 | 116) && !edit {
                    queue.push_back((obj.clone(), inside_row || kind == Kind::Row, has(SELECTION)));
                }
                if inside_row && !edit {
                    continue;
                }
                if kind == Kind::Label && !matches!(role, 29 | 61 | 71 | 83 | 116 | 104 | 73) {
                    continue;
                }
                let raw = label(&self.bus, &obj)?;
                let name = if kind == Kind::Row {
                    permit::row_name(&raw)
                } else {
                    raw.trim().to_owned()
                };
                if task::sensitive(&name) {
                    return Err(PROTECTED);
                }
                if !name.is_empty() && !task::safe(&name, 240) {
                    return Err(INCOMPLETE);
                }
                let value = if edit {
                    if kind == Kind::Edit && !matches!(role, 61 | 79 | 77 | 94 | 76) {
                        return Err(PROTECTED);
                    }
                    let attrs: std::collections::HashMap<String, String> =
                        proxy(&self.bus, &obj, ACCESSIBLE)?
                            .call("GetAttributes", &())
                            .map_err(|_| INCOMPLETE)?;
                    if attrs
                        .iter()
                        .any(|(k, v)| task::sensitive(k) || task::sensitive(v))
                    {
                        return Err(PROTECTED);
                    }
                    let length = i32::try_from(property(&self.bus, &obj, TEXT, "CharacterCount")?)
                        .map_err(|_| INCOMPLETE)?;
                    if !(0..=2048).contains(&length) {
                        return Err(INCOMPLETE);
                    }
                    let text: String = proxy(&self.bus, &obj, TEXT)?
                        .call("GetText", &(0i32, -1i32))
                        .map_err(|_| INCOMPLETE)?;
                    if text.chars().count() != length as usize || task::sensitive(&text) {
                        return Err(PROTECTED);
                    }
                    text
                } else {
                    String::new()
                };
                if name.is_empty() && kind == Kind::Label {
                    continue;
                }
                let enabled = flag(&state, 8) && flag(&state, 24);
                let action = if has(ACTION) && enabled {
                    action(&self.bus, &obj)
                } else {
                    None
                };
                let selectable = can_select && flag(&state, 22) && kind == Kind::Row;
                let key = format!("{}{}", obj.0, obj.1);
                scene.controls.push(Control {
                    key: key.clone(),
                    kind,
                    name,
                    value,
                    bounds,
                    selected: flag(&state, 23),
                    focused: flag(&state, 12),
                    enabled,
                    actionable: action.is_some() || selectable,
                });
                self.entries.push((
                    key,
                    Entry {
                        object: obj,
                        parent: parent.clone(),
                        index: index as i32,
                        action,
                        selectable,
                    },
                ));
                if scene.controls.len() > 100 {
                    return Err(INCOMPLETE);
                }
            }
        }
        guard.validate()?;
        cancel.check()?;
        Ok(scene)
    }
    fn entry(&self, c: &Control) -> Result<&Entry> {
        self.entries
            .iter()
            .find(|(key, _)| key == &c.key)
            .map(|(_, e)| e)
            .ok_or(CHANGED)
    }
    pub fn focus(&self, c: &Control) -> Result<()> {
        if !c.edit() {
            return Err(permit::FIELD);
        }
        let node = &self.entry(c)?.object;
        let success: bool = proxy(&self.bus, node, COMPONENT)?
            .call("GrabFocus", &())
            .map_err(|_| FAILED)?;
        if !success {
            return Err(permit::FIELD);
        }
        Ok(())
    }
    /// Called only after final permit consumption and a fresh focus check.
    pub(crate) fn perform(&self, op: &Op, guard: &mut Guard, cancel: &Cancel) -> Result<()> {
        let control = op.control().ok_or(CHANGED)?;
        let entry = self.entry(control)?;
        let obj = &entry.object;
        let flags = state(&self.bus, obj)?;
        if !flag(&flags, 8)
            || !flag(&flags, 24)
            || !flag(&flags, 25)
            || !flag(&flags, 30)
            || matches!(role(&self.bus, obj)?, 40 | 60)
            || rect(&self.bus, obj)? != control.bounds
        {
            return Err(CHANGED);
        }
        guard.active(&[])?;
        cancel.check()?;
        let done: bool = match op {
            Op::Type(_, s) => {
                if !flag(&flags, 12) || !flag(&flags, 7) || !control.value.is_empty() {
                    return Err(permit::FIELD);
                }
                proxy(&self.bus, obj, EDITABLE)?
                    .call("SetTextContents", &(s.as_str(),))
                    .map_err(|_| FAILED)?
            }
            Op::Select(_) if entry.action.is_none() && entry.selectable => {
                proxy(&self.bus, &entry.parent, SELECTION)?
                    .call("SelectChild", &(entry.index,))
                    .map_err(|_| FAILED)?
            }
            Op::Click(_) | Op::Select(_) | Op::Send { .. } => {
                let index = entry.action.ok_or(UNAVAILABLE)?;
                if let Op::Send { button: None, .. } = op
                    && !flag(&flags, 12)
                {
                    return Err(permit::FIELD);
                }
                proxy(&self.bus, obj, ACTION)?
                    .call("DoAction", &(index,))
                    .map_err(|_| FAILED)?
            }
            Op::Scroll(_, down) => {
                let number = |name: &str| -> Result<f64> {
                    f64::try_from(property(&self.bus, obj, VALUE, name)?).map_err(|_| INCOMPLETE)
                };
                let min = number("MinimumValue")?;
                let max = number("MaximumValue")?;
                let now = number("CurrentValue")?;
                if !min.is_finite() || !max.is_finite() || !now.is_finite() || min >= max {
                    return Err(FAILED);
                }
                let next = (now + (max - min) * if *down { 0.25 } else { -0.25 }).clamp(min, max);
                guard.active(&[])?;
                cancel.check()?;
                proxy(&self.bus, obj, PROPS)?
                    .call::<_, _, ()>("Set", &(VALUE, "CurrentValue", Value::F64(next)))
                    .map_err(|_| FAILED)?;
                true
            }
            _ => return Err(UNAVAILABLE),
        };
        if done { Ok(()) } else { Err(FAILED) }
    }
}
