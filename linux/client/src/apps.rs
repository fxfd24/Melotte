//! Resolve existing desktop entries, never run a model-provided string or path.
use crate::{
    profile,
    target::{FOCUS, Guard, Target},
    transfer::{self, Cancel, Result},
};
use atleyra_core::{
    skills::Utility,
    task::{self, Shortcut},
};
use std::{
    collections::{HashMap, HashSet},
    path::{Path, PathBuf},
    process::{Command, Stdio},
    time::{Duration, Instant},
};
use x11rb::{connection::Connection, protocol::xproto::*};
const MISSING: &str = "Не нашёл подходящее приложение. Выбери его в меню Ubuntu.";
const DENIED: &str = "Системная команда здесь недоступна.";
#[derive(Clone, Debug)]
pub struct App {
    pub name: String,
    path: PathBuf,
    digest: String,
    pub id: String,
}
impl App {
    pub fn label(&self) -> String {
        format!("Открыть · {}  ({})", self.name, self.id)
    }
    pub fn launch(&self) -> Result<()> {
        if !self.matches() {
            return Err("Ярлык изменился. Выбери приложение заново.");
        }
        let mut command = Command::new("/usr/bin/gio");
        command.arg("launch").arg(&self.path);
        detached(command)
    }
    fn matches(&self) -> bool {
        profile::read_bounded(&self.path, 131072)
            .is_ok_and(|data| transfer::hash(&data) == self.digest)
    }
}
fn detached(mut command: Command) -> Result<()> {
    let mut child = command
        .stdin(Stdio::null())
        .stdout(Stdio::null())
        .stderr(Stdio::null())
        .spawn()
        .map_err(|_| MISSING)?;
    std::thread::spawn(move || {
        let _ = child.wait();
    });
    Ok(())
}
pub fn link(url: &str) -> Result<()> {
    let u = url::Url::parse(url).map_err(|_| DENIED)?;
    if !matches!(
        u.host_str(),
        Some(
            "github.com"
                | "fxfd24.github.io"
                | "www.google.com"
                | "huggingface.co"
                | "open-meteo.com"
                | "ollama.com"
                | "www.geonames.org"
                | "obsproject.com"
                | "www.blender.org"
                | "anoma.ly"
        )
    ) || u.scheme() != "https"
        || !u.username().is_empty()
        || u.password().is_some()
        || u.port().is_some()
    {
        return Err(DENIED);
    }
    let mut command = Command::new("/usr/bin/xdg-open");
    command.arg(u.as_str());
    detached(command)
}
pub fn search(query: &str) -> Result<()> {
    if !task::safe(query, 850) || task::sensitive(query) {
        return Err(DENIED);
    }
    let mut u = url::Url::parse("https://www.google.com/search").map_err(|_| DENIED)?;
    u.query_pairs_mut().append_pair("q", query);
    link(u.as_str())
}
fn desktop(path: &Path) -> Option<App> {
    let id = path.file_stem()?.to_str()?;
    if id.is_empty()
        || id.len() > 128
        || !id
            .bytes()
            .all(|c| c.is_ascii_alphanumeric() || b"._-".contains(&c))
        || id.starts_with("io.github.fxfd24.Atleyra")
        || id.starts_with("io.github.fxfd24.Orbit")
    {
        return None;
    }
    let data = profile::read_bounded(path, 131072).ok()?;
    let text = std::str::from_utf8(&data).ok()?;
    let fields: HashMap<_, _> = text
        .lines()
        .skip_while(|line| line.trim() != "[Desktop Entry]")
        .skip(1)
        .take_while(|line| !line.trim().starts_with('['))
        .filter_map(|line| line.split_once('='))
        .collect();
    let get = |key: &str| fields.get(key).map(|s| s.trim()).unwrap_or_default();
    if get("Type") != "Application"
        || ["Hidden", "NoDisplay", "Terminal"]
            .iter()
            .any(|k| get(k).eq_ignore_ascii_case("true"))
    {
        return None;
    }
    let name = ["Name[ru_RU]", "Name[ru]", "Name"]
        .iter()
        .map(|k| get(k))
        .find(|n| task::safe(n, 90))?;
    let exec = get("Exec");
    let program = Path::new(exec.split_whitespace().next()?.trim_matches('"'))
        .file_name()?
        .to_str()?;
    if matches!(
        program,
        "sh" | "dash"
            | "bash"
            | "fish"
            | "zsh"
            | "ksh"
            | "pwsh"
            | "sudo"
            | "pkexec"
            | "xterm"
            | "gnome-terminal"
            | "konsole"
            | "python"
            | "python3"
            | "env"
            | "perl"
            | "ruby"
    ) || exec.contains(" -c ")
        || exec.contains(" --command=")
        || get("Categories").contains("TerminalEmulator")
    {
        return None;
    }
    Some(App {
        name: name.into(),
        path: path.into(),
        digest: transfer::hash(&data),
        id: id.into(),
    })
}
pub fn list(paths: &profile::Paths) -> Vec<App> {
    let mut apps = Vec::new();
    let mut seen = HashSet::new();
    let data = [
        paths.data_home.clone(),
        "/usr/local/share".into(),
        "/usr/share".into(),
        "/var/lib/snapd/desktop".into(),
    ];
    for root in data {
        let Ok(entries) = std::fs::read_dir(root.join("applications")) else {
            continue;
        };
        for entry in entries.flatten().take(2048) {
            let path = entry.path();
            if path.extension().is_none_or(|s| s != "desktop") || !seen.insert(entry.file_name()) {
                continue;
            }
            if let Some(app) = desktop(&path) {
                apps.push(app);
            }
        }
    }
    apps.sort_by_key(|a| a.name.to_lowercase());
    apps
}
pub fn utility(paths: &profile::Paths, kind: Utility) -> Result<App> {
    let ids: &[&str] = match kind {
        Utility::Editor => &[
            "org.gnome.TextEditor",
            "org.gnome.gedit",
            "org.kde.kate",
            "mousepad",
            "org.xfce.mousepad",
        ],
        Utility::Calculator => &[
            "org.gnome.Calculator",
            "org.kde.kcalc",
            "galculator",
            "mate-calc",
        ],
        Utility::Files => &[
            "org.gnome.Nautilus",
            "org.kde.dolphin",
            "thunar",
            "nemo",
            "caja",
        ],
    };
    let apps = list(paths);
    ids.iter()
        .find_map(|id| apps.iter().find(|app| app.id == *id).cloned())
        .ok_or(MISSING)
}
fn alias(s: &str) -> String {
    match s.to_lowercase().as_str() {
        "блокнот" | "редактор" | "текстовый редактор" | "gedit" | "org.gnome.texteditor" => {
            "text editor".into()
        }
        "калькулятор" | "org.gnome.calculator" => "calculator".into(),
        "проводник" | "файлы" | "файловый менеджер" | "org.gnome.nautilus" | "nautilus" => {
            "files".into()
        }
        "гугл хром" | "хром" | "google-chrome" => "google chrome".into(),
        "мозилу" | "фаерфокс" | "файрфокс" | "mozilla firefox" => {
            "firefox".into()
        }
        "спотифай" => "spotify".into(),
        "дискорд" => "discord".into(),
        "телеграм" | "telegram desktop" => "telegram".into(),
        name => name.into(),
    }
}
pub fn score(title: &str, request: &str) -> i32 {
    let a = alias(title);
    let q = alias(request);
    if a == q {
        return 3;
    }
    if a.chars().count() > 2 && q.contains(&a) {
        return 2;
    }
    if q.chars().count() > 2 && a.contains(&q) {
        return 1;
    }
    0
}
pub fn resolve(paths: &profile::Paths, name: &str) -> Result<App> {
    let list = list(paths);
    let mut found = list
        .into_iter()
        .filter(|a| score(&a.name, name) == 3 || score(&a.id, name) == 3);
    let app = found.next().ok_or(MISSING)?;
    if found.next().is_some() {
        return Err("Есть несколько совпадений. Выбери приложение вручную.");
    }
    Ok(app)
}

pub fn activate(guard: &mut Guard, allowed: &[u32], cancel: &Cancel) -> Result<()> {
    let active = guard.active(allowed)?;
    cancel.check()?;
    if active == guard.target.id {
        return Ok(());
    }
    let start = Instant::now();
    guard.desktop.activate(guard.target.id).map_err(|_| FOCUS)?;
    while start.elapsed() < Duration::from_millis(1200) {
        cancel.check()?;
        if guard.activation_ready(allowed)? {
            return Ok(());
        }
        std::thread::sleep(Duration::from_millis(25));
    }
    Err(FOCUS)
}
fn browser(t: &Target) -> bool {
    matches!(
        t.app.to_lowercase().as_str(),
        "firefox"
            | "firefox-esr"
            | "chromium"
            | "chromium-browser"
            | "google-chrome"
            | "brave-browser"
            | "microsoft-edge"
            | "vivaldi-stable"
            | "opera"
            | "yandex-browser"
    )
}
/// Navigation uses directed X11 events only, never global fake input.
/// Browsers which ignore synthetic events require the user's manual shortcut.
fn navigate(guard: &mut Guard, key: &Shortcut, cancel: &Cancel) -> Result<()> {
    if !browser(&guard.target) {
        return Err("Выбери окно браузера.");
    }
    let (keysym, mods) = match key {
        Shortcut::NewTab => (b't' as u32, KeyButMask::CONTROL),
        Shortcut::NextTab => (0xff56, KeyButMask::CONTROL),
        Shortcut::PreviousTab => (0xff55, KeyButMask::CONTROL),
        Shortcut::Back => (0xff51, KeyButMask::MOD1),
        Shortcut::Forward => (0xff53, KeyButMask::MOD1),
        _ => return Err(DENIED),
    };
    guard.active(&[])?;
    cancel.check()?;
    let d = &guard.desktop;
    let conn = &d.conn;
    let setup = conn.setup();
    let map = conn
        .get_keyboard_mapping(setup.min_keycode, setup.max_keycode - setup.min_keycode + 1)
        .map_err(|_| DENIED)?
        .reply()
        .map_err(|_| DENIED)?;
    let detail = map
        .keysyms
        .chunks(usize::from(map.keysyms_per_keycode).max(1))
        .position(|k| k.contains(&keysym))
        .ok_or(DENIED)? as u8
        + setup.min_keycode;
    let target = guard.target.id;
    let mut event = KeyPressEvent {
        response_type: KEY_PRESS_EVENT,
        detail,
        sequence: 0,
        time: 0,
        root: d.root,
        event: target,
        child: 0,
        root_x: 0,
        root_y: 0,
        event_x: 0,
        event_y: 0,
        state: mods,
        same_screen: true,
    };
    // A zero event mask addresses just the owner of the verified XID.
    // Modern GTK clients often select XI2, not the core KeyPress mask.
    // Do not broadcast shortcuts to other clients or retry a missed key.
    guard.active(&[])?;
    cancel.check()?;
    let conn = &guard.desktop.conn;
    conn.send_event(false, target, EventMask::NO_EVENT, event)
        .map_err(|_| DENIED)?
        .check()
        .map_err(|_| DENIED)?;
    event.response_type = KEY_RELEASE_EVENT;
    conn.send_event(false, target, EventMask::NO_EVENT, event)
        .map_err(|_| DENIED)?
        .check()
        .map_err(|_| DENIED)?;
    Ok(())
}
pub fn window_action(
    guard: &mut Guard,
    action: &Shortcut,
    allowed: &[u32],
    cancel: &Cancel,
) -> Result<&'static str> {
    activate(guard, allowed, cancel)?;
    guard.active(&[])?;
    cancel.check()?;
    let d = &guard.desktop;
    let target = guard.target.id;
    let (name, data) = match action {
        Shortcut::Switch(_) => return Ok("Окно активно."),
        Shortcut::Minimize => ("WM_CHANGE_STATE", [3, 0, 0, 0, 0]),
        Shortcut::Maximize | Shortcut::Restore => (
            "_NET_WM_STATE",
            [
                u32::from(matches!(action, Shortcut::Maximize)),
                d.atom("_NET_WM_STATE_MAXIMIZED_VERT").map_err(|_| DENIED)?,
                d.atom("_NET_WM_STATE_MAXIMIZED_HORZ").map_err(|_| DENIED)?,
                1,
                0,
            ],
        ),
        Shortcut::Type(_) | Shortcut::Open(_) | Shortcut::Search(_) => return Err(DENIED),
        _ => {
            navigate(guard, action, cancel)?;
            return Ok("Сочетание передано браузеру. Если он не принял его, выполни шаг вручную.");
        }
    };
    let event = ClientMessageEvent::new(32, target, d.atom(name).map_err(|_| DENIED)?, data);
    d.conn
        .send_event(
            false,
            d.root,
            EventMask::SUBSTRUCTURE_NOTIFY | EventMask::SUBSTRUCTURE_REDIRECT,
            event,
        )
        .map_err(|_| DENIED)?
        .check()
        .map_err(|_| DENIED)?;
    Ok("Команда передана оконному менеджеру.")
}
#[test]
fn found_apps_only() {
    let d = tempfile::tempdir().unwrap();
    let path = d.path().join("demo.desktop");
    let write = |exec: &str| {
        std::fs::write(
            &path,
            format!("[Desktop Entry]\nType=Application\nName=Demo\nExec={exec}\n"),
        )
        .unwrap()
    };
    write("/usr/bin/demo");
    let app = desktop(&path).unwrap();
    assert!(app.matches());
    write("sh -c demo");
    assert!(!app.matches());
    assert!(desktop(&path).is_none());
    assert_eq!(score("Firefox", "Фаерфокс"), 3);
    assert_eq!(score("Files", "другое"), 0);
    assert!(link("file:///tmp/test").is_err());
}
