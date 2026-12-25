//! Optional GNOME Shell bridge. No bus sniffing or notification history.
use crate::profile;
use serde::Deserialize;
use std::{
    env, fs, io,
    os::unix::{fs::MetadataExt, net::UnixDatagram},
    path::{Path, PathBuf},
};

const ID: &str = "atleyra-notices@fxfd24.github.io";
#[derive(Deserialize, Default)]
#[serde(default)]
struct Payload {
    app: String,
    title: String,
    body: String,
}

pub struct Notices {
    socket: UnixDatagram,
    dir: PathBuf,
    private: bool,
    _lock: fs::File,
}
fn tidy(s: &str, n: usize) -> String {
    s.chars()
        .filter(|c| !c.is_control() && !matches!(c,'\u{202a}'..='\u{202e}'|'\u{2066}'..='\u{2069}'))
        .take(n)
        .collect::<String>()
        .trim()
        .into()
}
fn name(private: bool) -> &'static str {
    if private {
        "private.sock"
    } else {
        "preview.sock"
    }
}

impl Notices {
    pub fn enabled() -> bool {
        use zbus::{
            blocking::{Proxy, connection::Builder},
            zvariant::OwnedValue,
        };
        let Ok(connection) = Builder::session()
            .and_then(|b| b.method_timeout(std::time::Duration::from_secs(2)).build())
        else {
            return false;
        };
        let Ok(shell) = Proxy::new(
            &connection,
            "org.gnome.Shell.Extensions",
            "/org/gnome/Shell/Extensions",
            "org.gnome.Shell.Extensions",
        ) else {
            return false;
        };
        let info: zbus::Result<std::collections::HashMap<String, OwnedValue>> =
            shell.call("GetExtensionInfo", &(ID,));
        info.is_ok_and(|props| {
            props
                .get("state")
                .is_some_and(|v| f64::try_from(v) == Ok(1.) || u32::try_from(v) == Ok(1))
        })
    }
    pub fn start(private: bool) -> io::Result<Self> {
        let dir = env::var_os("XDG_RUNTIME_DIR")
            .map(PathBuf::from)
            .filter(|p| p.is_absolute())
            .ok_or(io::ErrorKind::NotFound)?;
        Self::bind(&dir.join("atleyra"), private)
    }
    fn bind(dir: &Path, private: bool) -> io::Result<Self> {
        profile::ensure_dir(dir)?;
        let meta = dir.symlink_metadata()?;
        if !meta.is_dir()
            || meta.uid() != rustix::process::getuid().as_raw()
            || meta.mode() & 0o077 != 0
        {
            return Err(io::ErrorKind::PermissionDenied.into());
        }
        let lock = fs::File::options()
            .create(true)
            .truncate(false)
            .write(true)
            .open(dir.join("notices.lock"))?;
        lock.try_lock().map_err(|_| io::ErrorKind::WouldBlock)?;
        for mode in [true, false] {
            profile::remove(&dir.join(name(mode)))?;
        }
        let socket = UnixDatagram::bind(dir.join(name(private)))?;
        socket.set_nonblocking(true)?;
        Ok(Self {
            socket,
            dir: dir.into(),
            private,
            _lock: lock,
        })
    }
    pub fn receive(&self) -> Option<(String, String)> {
        let mut data = [0; 4096];
        let count = self.socket.recv(&mut data).ok()?;
        let p: Payload = serde_json::from_slice(data.get(..count)?).ok()?;
        let app = tidy(&p.app, 100);
        if app.is_empty() || app.eq_ignore_ascii_case("atleyra") {
            return None;
        }
        if self.private {
            return Some((app, "Новое уведомление".into()));
        }
        let title = tidy(&p.title, 160);
        let body = tidy(&p.body, 240);
        Some((
            if title.is_empty() { app.clone() } else { title },
            if body.is_empty() { app } else { body },
        ))
    }
}
impl Drop for Notices {
    fn drop(&mut self) {
        let _ = profile::remove(&self.dir.join(name(self.private)));
    }
}

fn extension_dir() -> Option<PathBuf> {
    let data = env::var_os("XDG_DATA_HOME")
        .map(PathBuf::from)
        .filter(|p| p.is_absolute())
        .or_else(|| env::var_os("HOME").map(|h| PathBuf::from(h).join(".local/share")))?;
    Some(data.join("gnome-shell/extensions").join(ID))
}
pub fn installed() -> bool {
    extension_dir().is_some_and(|d| d.join("extension.js").is_file())
}
/// Explicit install only. Enabling the extension remains a separate GNOME decision.
pub fn install() -> io::Result<()> {
    let dir = extension_dir().ok_or(io::ErrorKind::NotFound)?;
    install_in(&dir)
}
fn install_in(dir: &Path) -> io::Result<()> {
    let root = dir.parent().ok_or(io::ErrorKind::InvalidInput)?;
    profile::ensure_dir(root)?;
    let temp = tempfile::tempdir_in(root)?;
    fs::write(
        temp.path().join("metadata.json"),
        include_bytes!("../../notifications/metadata.json"),
    )?;
    fs::write(
        temp.path().join("extension.js"),
        include_bytes!("../../notifications/extension.js"),
    )?;
    if dir.exists() {
        return Err(io::ErrorKind::AlreadyExists.into());
    }
    fs::rename(temp.path(), dir)
}

#[test]
fn private_by_default() {
    let root = tempfile::tempdir().unwrap();
    let dir = root.path().join("atleyra");
    let sender = UnixDatagram::unbound().unwrap();
    let socket = Notices::bind(&dir, true).unwrap();
    let data = br#"{"app":"Demo","title":"Secret","body":"Private"}"#;
    sender.send_to(data, dir.join(name(true))).unwrap();
    assert_eq!(
        socket.receive(),
        Some(("Demo".into(), "Новое уведомление".into()))
    );
    drop(socket);
    assert!(sender.send_to(data, dir.join(name(true))).is_err());
    let socket = Notices::bind(&dir, false).unwrap();
    sender.send_to(data, dir.join(name(false))).unwrap();
    assert_eq!(socket.receive(), Some(("Secret".into(), "Private".into())));
    let extension = root.path().join(ID);
    install_in(&extension).unwrap();
    assert!(install_in(&extension).is_err());
}
