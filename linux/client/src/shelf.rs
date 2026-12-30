//! The shelf holds paths in memory. Export advertises one URI with
//! XdndActionCopy only. Atleyra never renames or deletes the selected item.
use crate::desktop::Result;
use std::{
    io,
    os::unix::ffi::OsStringExt,
    path::{Path, PathBuf},
    process::Command,
    sync::{
        Arc,
        atomic::{AtomicBool, Ordering},
    },
    time::{Duration, Instant},
};
use x11rb::{
    CURRENT_TIME, NONE,
    connection::Connection,
    protocol::{Event, xproto::*},
    rust_connection::RustConnection,
    wrapper::ConnectionExt as _,
};

#[derive(Default)]
pub struct Shelf {
    pub items: Vec<PathBuf>,
}
impl Shelf {
    pub fn add(&mut self, paths: impl IntoIterator<Item = PathBuf>) -> usize {
        let mut added = 0;
        for path in paths {
            if self.items.len() >= 30 {
                break;
            }
            if path.is_absolute()
                && (path.is_dir() || path.is_file())
                && !self.items.contains(&path)
            {
                self.items.insert(0, path);
                added += 1;
            }
        }
        added
    }
    pub fn remove(&mut self, i: usize) {
        if i < self.items.len() {
            self.items.remove(i);
        }
    }
    pub fn clear(&mut self) {
        self.items.clear();
    }
}
pub fn choose() -> io::Result<Vec<PathBuf>> {
    let output = Command::new("/usr/bin/zenity")
        .args([
            "--file-selection",
            "--multiple",
            "--separator=\u{1f}",
            "--title=Добавить на полку Atleyra",
        ])
        .output()?;
    if !output.status.success() {
        return if output.status.code() == Some(1) {
            Ok(vec![])
        } else {
            Err(io::Error::other("Выбор файлов недоступен"))
        };
    }
    let bytes = output.stdout.strip_suffix(b"\n").unwrap_or(&output.stdout);
    Ok(bytes
        .split(|c| *c == 31)
        .take(30)
        .map(|p| std::ffi::OsString::from_vec(p.to_vec()).into())
        .collect())
}
fn uri(path: &Path) -> Result<String> {
    if !path.is_file() && !path.is_dir() {
        return Err("Файла больше нет".into());
    }
    Ok(url::Url::from_file_path(path)
        .map_err(|_| "Неверный путь")?
        .to_string())
}
pub fn reveal(path: &Path) -> Result<()> {
    let url = uri(path)?;
    if let Ok(bus) = zbus::blocking::Connection::session()
        && let Ok(proxy) = zbus::blocking::Proxy::new(
            &bus,
            "org.freedesktop.FileManager1",
            "/org/freedesktop/FileManager1",
            "org.freedesktop.FileManager1",
        )
        && proxy
            .call::<_, _, ()>("ShowItems", &(vec![url], ""))
            .is_ok()
    {
        return Ok(());
    }
    let folder = path
        .parent()
        .filter(|p| p.is_dir())
        .ok_or("Папка не найдена")?;
    if Command::new("/usr/bin/xdg-open")
        .arg(folder)
        .status()?
        .success()
    {
        return Ok(());
    }
    Err("Папка не открылась".into())
}

x11rb::atom_manager! {pub Atoms:AtomCookies{
    XdndAware,XdndEnter,XdndPosition,XdndLeave,XdndStatus,XdndActionCopy,XdndDrop,XdndFinished,XdndSelection,XdndActionList,
    TARGETS,URI:b"text/uri-list",
}}
#[derive(Debug, PartialEq, Eq)]
pub enum Outcome {
    Click,
    Cancelled,
    Copied,
}
pub type Cancellation = Arc<AtomicBool>;
// GTK can request the selection from a separate helper window. Only a
// request from the selected destination's X11 client may receive the URI.
fn same_client(conn: &RustConnection, target: u32, requestor: u32) -> bool {
    use x11rb::protocol::res::{ClientIdMask, ClientIdSpec, ConnectionExt as _};
    let owner = |id| {
        let spec = ClientIdSpec {
            client: id,
            mask: ClientIdMask::CLIENT_XID,
        };
        let info = conn.res_query_client_ids(&[spec]).ok()?.reply().ok()?;
        info.ids
            .iter()
            .find(|r| r.spec.mask.contains(ClientIdMask::CLIENT_XID))
            .map(|r| r.spec.client)
            .filter(|c| *c != NONE)
    };
    target == requestor || owner(target).is_some_and(|id| owner(requestor) == Some(id))
}
pub fn drag(path: PathBuf, own: u32, start: (i32, i32), stop: Cancellation) -> Result<Outcome> {
    let payload = format!("{}\r\n", uri(&path)?);
    let (conn, index) = x11rb::connect(None)?;
    let root = conn.setup().roots[index].root;
    let a = Atoms::new(&conn)?.reply()?;
    let source = conn.generate_id()?;
    conn.create_window(
        x11rb::COPY_DEPTH_FROM_PARENT,
        source,
        root,
        0,
        0,
        1,
        1,
        0,
        WindowClass::INPUT_OUTPUT,
        x11rb::COPY_FROM_PARENT,
        &CreateWindowAux::default(),
    )?
    .check()?;
    conn.change_property32(
        PropMode::REPLACE,
        source,
        a.XdndActionList,
        AtomEnum::ATOM,
        &[a.XdndActionCopy],
    )?
    .check()?;
    let send = |target: u32, kind: u32, data: [u32; 5]| -> Result<()> {
        conn.send_event(
            false,
            target,
            EventMask::NO_EVENT,
            ClientMessageEvent::new(32, target, kind, data),
        )?
        .check()?;
        Ok(())
    };
    let mut target = NONE;
    let mut started = false;
    let mut accepted = false;
    let mut drop_at: Option<Instant> = None;
    let mut delivered = false;
    let mut previous = None;
    let now = Instant::now();
    loop {
        if stop.load(Ordering::Acquire) || now.elapsed() > Duration::from_secs(90) {
            if target != NONE {
                let _ = send(target, a.XdndLeave, [source, 0, 0, 0, 0]);
            }
            return Ok(Outcome::Cancelled);
        }
        while let Some(event) = conn.poll_for_event()? {
            match event {
                Event::SelectionClear(_) => return Ok(Outcome::Cancelled),
                Event::ClientMessage(e)
                    if e.window == source && e.data.as_data32()[0] == target =>
                {
                    if e.type_ == a.XdndStatus {
                        let data = e.data.as_data32();
                        accepted =
                            data[1] & 1 != 0 && (data[4] == a.XdndActionCopy || data[4] == NONE);
                    } else if e.type_ == a.XdndFinished && drop_at.is_some() {
                        return if delivered {
                            Ok(Outcome::Copied)
                        } else {
                            Err("Окно не приняло файл".into())
                        };
                    }
                }
                Event::SelectionRequest(e)
                    if e.owner == source && e.selection == a.XdndSelection =>
                {
                    let property = if e.property == NONE {
                        e.target
                    } else {
                        e.property
                    };
                    let mut notify = SelectionNotifyEvent {
                        response_type: SELECTION_NOTIFY_EVENT,
                        sequence: 0,
                        time: e.time,
                        requestor: e.requestor,
                        selection: e.selection,
                        target: e.target,
                        property: NONE,
                    };
                    if e.target == a.TARGETS {
                        conn.change_property32(
                            PropMode::REPLACE,
                            e.requestor,
                            property,
                            AtomEnum::ATOM,
                            &[a.TARGETS, a.URI],
                        )?
                        .check()?;
                        notify.property = property;
                    } else if target != NONE
                        && e.target == a.URI
                        && drop_at.is_some()
                        && same_client(&conn, target, e.requestor)
                        && !stop.load(Ordering::Acquire)
                        && uri(&path).is_ok()
                    {
                        conn.change_property8(
                            PropMode::REPLACE,
                            e.requestor,
                            property,
                            a.URI,
                            payload.as_bytes(),
                        )?
                        .check()?;
                        notify.property = property;
                        delivered = true;
                    }
                    conn.send_event(false, e.requestor, EventMask::NO_EVENT, notify)?
                        .check()?;
                }
                _ => {}
            }
        }
        if let Some(sent) = drop_at {
            if sent.elapsed() > Duration::from_secs(3) {
                return if delivered {
                    Ok(Outcome::Copied)
                } else {
                    Err("Окно не приняло файл".into())
                };
            }
        } else {
            let pointer = conn.query_pointer(root)?.reply()?;
            let point = (pointer.root_x as i32, pointer.root_y as i32);
            let held = pointer.mask.contains(KeyButMask::BUTTON1);
            if !started && ((point.0 - start.0).abs().max((point.1 - start.1).abs()) >= 7) {
                conn.set_selection_owner(source, a.XdndSelection, CURRENT_TIME)?
                    .check()?;
                if conn.get_selection_owner(a.XdndSelection)?.reply()?.owner != source {
                    return Err("Передача занята".into());
                }
                started = true;
            }
            if !started && !held {
                return Ok(Outcome::Click);
            }
            if started && previous != Some(point) {
                let next = destination(&conn, &a, pointer.child, own);
                if next != target {
                    if target != NONE {
                        let _ = send(target, a.XdndLeave, [source, 0, 0, 0, 0]);
                    }
                    accepted = false;
                    delivered = false;
                    target = next;
                    if target != NONE {
                        send(target, a.XdndEnter, [source, 5 << 24, a.URI, 0, 0])?;
                    }
                }
                if target != NONE {
                    let pos = ((point.0 as u16 as u32) << 16) | point.1 as u16 as u32;
                    send(
                        target,
                        a.XdndPosition,
                        [source, 0, pos, CURRENT_TIME, a.XdndActionCopy],
                    )?;
                }
                previous = Some(point);
            }
            if !held {
                if target == NONE {
                    return Ok(Outcome::Cancelled);
                }
                if !accepted || !path.exists() {
                    send(target, a.XdndLeave, [source, 0, 0, 0, 0])?;
                    return Err("Не удалось передать файл".into());
                }
                send(target, a.XdndDrop, [source, 0, CURRENT_TIME, 0, 0])?;
                drop_at = Some(Instant::now());
            }
        }
        std::thread::sleep(Duration::from_millis(15));
    }
}
fn destination(conn: &RustConnection, a: &Atoms, mut child: u32, own: u32) -> u32 {
    for _ in 0..12 {
        if child == NONE || child == own {
            break;
        }
        if conn
            .get_property(false, child, a.XdndAware, AtomEnum::ATOM, 0, 1)
            .ok()
            .and_then(|c| c.reply().ok())
            .and_then(|r| r.value32()?.next())
            .is_some_and(|v| v >= 3)
        {
            return child;
        }
        let Some(p) = conn.query_pointer(child).ok().and_then(|c| c.reply().ok()) else {
            break;
        };
        child = p.child;
    }
    NONE
}
#[test]
fn borrow_files_only() {
    let tmp = tempfile::tempdir().unwrap();
    let mut shelf = Shelf::default();
    let path = tmp.path().join("отчёт #1.txt");
    std::fs::write(&path, "demo").unwrap();
    assert_eq!(shelf.add([path.clone(), path.clone()]), 1);
    assert!(uri(&path).unwrap().ends_with("%20%231.txt"));
    shelf.remove(0);
    assert!(path.exists());
    let paths = (0..35)
        .map(|n| {
            let p = tmp.path().join(n.to_string());
            std::fs::write(&p, "").unwrap();
            p
        })
        .collect::<Vec<_>>();
    assert_eq!(shelf.add(paths), 30);
    let missing = shelf.items[4].clone();
    std::fs::remove_file(&missing).unwrap();
    assert!(uri(&missing).is_err());
    shelf.clear();
    assert!(path.exists());
}
