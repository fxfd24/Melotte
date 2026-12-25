//! XDG paths, atomic writes and optional per-profile secret storage.
use atleyra_core::{
    Settings,
    dialogue::{Dialogues, MAX_BYTES},
    skills::Book,
};
use ring::{
    aead, digest,
    rand::{SecureRandom, SystemRandom},
};
use secret_service::{EncryptionType, blocking::SecretService};
use std::{
    collections::HashMap,
    env,
    fs::{self, File},
    io::{self, Read, Write},
    os::{
        fd::AsRawFd,
        unix::{ffi::OsStrExt, fs::DirBuilderExt, net::UnixDatagram},
    },
    path::{Path, PathBuf},
};
type Result<T> = std::result::Result<T, Box<dyn std::error::Error>>;

#[derive(Clone, Debug)]
pub struct Paths {
    pub data_home: PathBuf,
    pub config: PathBuf,
    pub cache: PathBuf,
    pub data: PathBuf,
    pub autostart: PathBuf,
    id: String,
}
impl Paths {
    pub fn from_env() -> io::Result<Self> {
        let absolute = |name| {
            env::var_os(name)
                .map(PathBuf::from)
                .filter(|p| p.is_absolute())
        };
        let home = absolute("HOME").ok_or(io::ErrorKind::NotFound)?;
        let config = absolute("XDG_CONFIG_HOME").unwrap_or_else(|| home.join(".config"));
        let cache = absolute("XDG_CACHE_HOME").unwrap_or_else(|| home.join(".cache"));
        let data = absolute("XDG_DATA_HOME").unwrap_or_else(|| home.join(".local/share"));
        Ok(Self::at(&config, &cache, &data))
    }
    pub(crate) fn at(config: &Path, cache: &Path, data: &Path) -> Self {
        let id = digest::digest(&digest::SHA256, config.as_os_str().as_bytes()).as_ref()[..12]
            .iter()
            .map(|b| format!("{b:02x}"))
            .collect::<String>();
        Self {
            data_home: data.into(),
            config: config.join("orbit"),
            cache: cache.join("orbit"),
            data: data.join("orbit/profiles").join(&id),
            autostart: config.join("autostart/orbit.desktop"),
            id,
        }
    }
    pub fn load(&self) -> Settings {
        read_bounded(&self.config.join("settings.json"), 65536)
            .map(|data| Settings::decode(&data))
            .unwrap_or_default()
    }
    pub fn save(&self, s: &Settings) -> io::Result<()> {
        atomic(&self.config.join("settings.json"), &s.encode())
    }
    pub fn auto(&self) -> bool {
        read_bounded(&self.autostart, 8192).is_ok_and(|bytes| {
            [HEADER, PREVIEW_HEADER]
                .iter()
                .any(|header| bytes.starts_with(header.as_bytes()))
        })
    }
    pub fn set_auto(&self, on: bool) -> io::Result<()> {
        if self.autostart.exists() && !self.auto() {
            return Err(io::ErrorKind::AlreadyExists.into());
        }
        if on {
            let path = env::current_exe()?;
            atomic(&self.autostart, &autostart_file(&path)?)
        } else {
            remove(&self.autostart)
        }
    }
}

pub fn autostart_file(path: &Path) -> io::Result<Vec<u8>> {
    autostart_entry(path, HEADER, "Atleyra")
}
fn autostart_entry(path: &Path, header: &str, name: &str) -> io::Result<Vec<u8>> {
    let exec = desktop_exec(path)?;
    Ok(format!("{header}Type=Application\nName={name}\nExec={exec} --tray\nTerminal=false\nX-GNOME-Autostart-enabled=true\n").into_bytes())
}
// The Linux preview in Melotte 2.3.0 shipped a different internal spelling.
// Recognize its exact entries without taking ownership of edited launchers.
pub const HEADER: &str = "[Desktop Entry]\nX-Orbit-Managed=true\n";
const PREVIEW_HEADER: &str = "[Desktop Entry]\nX-Aylbit-Managed=true\n";
pub(crate) fn matches_autostart(bytes: &[u8], path: &Path) -> bool {
    [
        (HEADER, "Atleyra"),
        (HEADER, "Orbit"),
        (PREVIEW_HEADER, "Atleyra"),
    ]
    .into_iter()
    .any(|(header, name)| autostart_entry(path, header, name).is_ok_and(|ours| bytes == ours))
}
pub fn desktop_exec(path: &Path) -> io::Result<String> {
    let s = path
        .to_str()
        .filter(|s| !s.chars().any(char::is_control))
        .ok_or(io::ErrorKind::InvalidInput)?;
    let mut exec = String::from("\"");
    for c in s.chars() {
        match c {
            '"' | '$' | '`' => exec.push_str("\\\\"),
            '\\' => {
                exec.push_str("\\\\\\\\");
                continue;
            }
            '%' => exec.push('%'),
            _ => {}
        }
        exec.push(c);
    }
    exec.push('"');
    Ok(exec)
}
pub fn ensure_dir(dir: &Path) -> io::Result<()> {
    fs::DirBuilder::new()
        .recursive(true)
        .mode(0o700)
        .create(dir)
}
pub fn atomic(path: &Path, bytes: &[u8]) -> io::Result<()> {
    let dir = path.parent().ok_or(io::ErrorKind::InvalidInput)?;
    ensure_dir(dir)?;
    let mut tmp = tempfile::NamedTempFile::new_in(dir)?;
    tmp.write_all(bytes)?;
    tmp.as_file().sync_all()?;
    tmp.persist(path)?;
    File::open(dir)?.sync_all()
}
pub fn read_bounded(path: &Path, max: usize) -> io::Result<Vec<u8>> {
    let m = path.symlink_metadata()?;
    if !m.is_file() || m.len() > max as u64 {
        return Err(io::ErrorKind::InvalidData.into());
    }
    let mut data = Vec::new();
    File::open(path)?
        .take(max as u64 + 1)
        .read_to_end(&mut data)?;
    if data.len() > max {
        return Err(io::ErrorKind::InvalidData.into());
    }
    Ok(data)
}
pub fn remove(path: &Path) -> io::Result<()> {
    match fs::remove_file(path) {
        Err(e) if e.kind() == io::ErrorKind::NotFound => Ok(()),
        r => r,
    }
}

// The second process can ask only to show the island. No text or task crosses IPC.
pub struct Instance {
    _lock: File,
    socket: UnixDatagram,
    path: PathBuf,
}
impl Instance {
    pub fn claim(paths: &Paths) -> io::Result<Option<Self>> {
        ensure_dir(&paths.config)?;
        let lock = File::options()
            .create(true)
            .truncate(false)
            .write(true)
            .open(paths.config.join("instance.lock"))?;
        // sockaddr_un has a 108-byte limit, including the terminating NUL.
        // Keep the socket in the private profile, even for long XDG paths.
        let path = paths.config.join("reopen.sock");
        let dir;
        let address = if path.as_os_str().as_bytes().len() >= 108 {
            dir = File::open(&paths.config)?;
            PathBuf::from(format!("/proc/self/fd/{}/reopen.sock", dir.as_raw_fd()))
        } else {
            path.clone()
        };
        match lock.try_lock() {
            Ok(()) => {}
            Err(std::fs::TryLockError::WouldBlock) => {
                let socket = UnixDatagram::unbound()?;
                socket.set_nonblocking(true)?;
                for _ in 0..15 {
                    if socket.send_to(b"open", &address).is_ok() {
                        return Ok(None);
                    }
                    std::thread::sleep(std::time::Duration::from_millis(20));
                }
                return Err(io::ErrorKind::WouldBlock.into());
            }
            Err(std::fs::TryLockError::Error(e)) => return Err(e),
        }
        remove(&path)?;
        let socket = UnixDatagram::bind(&address)?;
        socket.set_nonblocking(true)?;
        Ok(Some(Self {
            _lock: lock,
            socket,
            path,
        }))
    }
    pub fn reopen(&self) -> bool {
        let mut bytes = [0; 5];
        matches!(self.socket.recv(&mut bytes), Ok(4)) && &bytes[..4] == b"open"
    }
}
impl Drop for Instance {
    fn drop(&mut self) {
        let _ = remove(&self.path);
    }
}

const CHATS: &str = "chats.dat";
const SKILLS: &str = "skills.dat";
#[derive(Default)]
pub struct Vault {
    key: Option<aead::LessSafeKey>,
    pub broken_chats: bool,
    pub broken_skills: bool,
}

fn session_key(id: &str, create: bool) -> Result<aead::LessSafeKey> {
    let service = SecretService::connect(EncryptionType::Dh)?;
    let attrs = HashMap::from([("application", "io.github.fxfd24.Orbit"), ("profile", id)]);
    let mut items = service.search_items(attrs.clone())?;
    // Both releases use the same profile directory. Reuse an existing key
    // under either identifier. Never replace, duplicate or guess between keys.
    let preview = service.search_items(HashMap::from([
        ("application", "io.github.fxfd24.Aylbit"),
        ("profile", id),
    ]))?;
    items.unlocked.extend(preview.unlocked);
    if !items.locked.is_empty() || !preview.locked.is_empty() || items.unlocked.len() > 1 {
        return Err("Хранилище закрыто или неоднозначно".into());
    }
    let mut raw = if let Some(item) = items.unlocked.first() {
        item.get_secret()?
    } else {
        if !create {
            return Err("Ключ этого профиля недоступен".into());
        }
        let collection = service.get_default_collection()?;
        if collection.is_locked()? {
            return Err("Хранилище закрыто".into());
        }
        let mut bytes = vec![0; 32];
        SystemRandom::new()
            .fill(&mut bytes)
            .map_err(|_| "Нет источника случайных данных")?;
        collection.create_item(
            "Atleyra · данные профиля",
            attrs,
            &bytes,
            false,
            "application/octet-stream",
        )?;
        bytes
    };
    let key = aead::UnboundKey::new(&aead::AES_256_GCM, &raw);
    raw.fill(0);
    Ok(aead::LessSafeKey::new(
        key.map_err(|_| "Неизвестный формат ключа")?,
    ))
}

impl Vault {
    fn key(&mut self, paths: &Paths) -> Result<&aead::LessSafeKey> {
        if self.key.is_none() {
            let create = !paths.data.join(CHATS).exists() && !paths.data.join(SKILLS).exists();
            self.key = Some(session_key(&paths.id, create)?);
        }
        self.key.as_ref().ok_or_else(|| "Нет ключа".into())
    }
    fn write(&mut self, paths: &Paths, name: &str, mut bytes: Vec<u8>) -> Result<()> {
        let key = self.key(paths)?;
        let mut nonce = [0; aead::NONCE_LEN];
        SystemRandom::new()
            .fill(&mut nonce)
            .map_err(|_| "Нет источника случайных данных")?;
        key.seal_in_place_append_tag(
            aead::Nonce::assume_unique_for_key(nonce),
            aead::Aad::from(name.as_bytes()),
            &mut bytes,
        )
        .map_err(|_| "Ошибка сохранения")?;
        let sealed = [b"ORB1", &nonce[..], &bytes].concat();
        atomic(&paths.data.join(name), &sealed)?;
        Ok(())
    }
    fn read(&mut self, paths: &Paths, name: &str, max: usize) -> Result<Vec<u8>> {
        let mut data = read_bounded(&paths.data.join(name), max + 32)?;
        let offset = 4 + aead::NONCE_LEN;
        if data.len() < offset || !data.starts_with(b"ORB1") {
            return Err("Неизвестный файл".into());
        }
        let nonce = aead::Nonce::try_assume_unique_for_key(&data[4..offset])
            .map_err(|_| "Неверный формат")?;
        let key = self.key(paths)?;
        let plain = key
            .open_in_place(nonce, aead::Aad::from(name.as_bytes()), &mut data[offset..])
            .map_err(|_| "Проверка данных не прошла")?;
        Ok(plain.to_vec())
    }
    pub fn restore(&mut self, paths: &Paths, history: bool) -> (Dialogues, Book) {
        let chats = if history && paths.data.join(CHATS).exists() {
            self.read(paths, CHATS, MAX_BYTES)
                .ok()
                .and_then(|b| Dialogues::decode(&b))
                .unwrap_or_else(|| {
                    self.broken_chats = true;
                    Dialogues::default()
                })
        } else {
            Dialogues::default()
        };
        let book = if paths.data.join(SKILLS).exists() {
            self.read(paths, SKILLS, 262144)
                .ok()
                .and_then(|b| Book::decode(&b))
                .unwrap_or_else(|| {
                    self.broken_skills = true;
                    Book::default()
                })
        } else {
            Book::default()
        };
        (chats, book)
    }
    pub fn save_chats(&mut self, paths: &Paths, d: &Dialogues) -> Result<()> {
        if self.broken_chats {
            return Err("Сначала отключи сохранение и удали повреждённую копию".into());
        }
        self.write(paths, CHATS, d.encode().ok_or("Превышен размер истории")?)
    }
    pub fn clear_chats(&mut self, paths: &Paths) -> io::Result<()> {
        remove(&paths.data.join(CHATS))?;
        self.broken_chats = false;
        Ok(())
    }
    pub fn save_skills(&mut self, paths: &Paths, book: &Book) -> Result<()> {
        if self.broken_skills {
            return Err("Сначала очисти память".into());
        }
        self.write(paths, SKILLS, serde_json::to_vec(book)?)
    }
    pub fn clear_skills(&mut self, paths: &Paths) -> io::Result<()> {
        remove(&paths.data.join(SKILLS))?;
        self.broken_skills = false;
        Ok(())
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use atleyra_core::{View, dialogue::Origin, skills::Step};
    fn temp() -> (tempfile::TempDir, Paths) {
        let d = tempfile::tempdir().unwrap();
        let paths = Paths::at(d.path(), d.path(), d.path());
        (d, paths)
    }
    #[test]
    fn restart() {
        let (_d, p) = temp();
        let mut s = p.load();
        s.view = View::Clock;
        p.save(&s).unwrap();
        assert_eq!(p.load(), s);
        fs::write(p.config.join("settings.json"), b"{oops").unwrap();
        assert_eq!(p.load(), Settings::default());
        p.save(&Settings::default()).unwrap();
        assert_eq!(fs::read_dir(p.config).unwrap().count(), 1);
    }
    #[test]
    fn one_instance_reopens_and_releases() {
        let (_d, p) = temp();
        let a = Instance::claim(&p).unwrap().unwrap();
        assert!(Instance::claim(&p).unwrap().is_none());
        assert!(a.reopen() && !a.reopen());
        drop(a);
        assert!(Instance::claim(&p).unwrap().is_some());
    }
    #[test]
    fn long_profile_still_accepts_reopen() {
        let d = tempfile::tempdir().unwrap();
        let p = Paths::at(&d.path().join("пример".repeat(12)), d.path(), d.path());
        let a = Instance::claim(&p).unwrap().unwrap();
        assert!(Instance::claim(&p).unwrap().is_none());
        assert!(a.reopen());
        drop(a);
        assert!(!p.config.join("reopen.sock").exists());
    }
    #[test]
    fn autostart_does_not_replace_foreign_files() {
        let (_d, p) = temp();
        p.set_auto(true).unwrap();
        assert!(p.auto());
        assert!(fs::read_to_string(&p.autostart).unwrap().contains("--tray"));
        p.set_auto(false).unwrap();
        assert!(!p.auto());
        fs::write(&p.autostart, "custom").unwrap();
        assert!(p.set_auto(true).is_err());
        assert!(p.set_auto(false).is_err());
        assert_eq!(fs::read_to_string(p.autostart).unwrap(), "custom");
    }
    #[test]
    #[ignore = "only via tests/profile-compat.sh on a private D-Bus and temporary Secret Service"]
    fn preview_key_compatibility() {
        let home = std::env::var("ORBIT_TEST_HOME").unwrap();
        assert_eq!(std::env::var("HOME").unwrap(), home);
        assert!(
            std::env::var("DBUS_SESSION_BUS_ADDRESS")
                .unwrap()
                .contains(&home)
        );
        let (_d, paths) = temp();
        let mut history = Dialogues::default();
        history.add("Орби", "Айлби", Origin::Model);
        let mut book = Book::default();
        for n in 0..3 {
            book.observe(Step::Timer(25), n, true);
        }
        let mut vault = Vault::default();
        vault.save_chats(&paths, &history).unwrap();
        vault.save_skills(&paths, &book).unwrap();
        let saved = fs::read(paths.data.join(CHATS)).unwrap();
        let service = SecretService::connect(EncryptionType::Dh).unwrap();
        let old = HashMap::from([
            ("application", "io.github.fxfd24.Orbit"),
            ("profile", paths.id.as_str()),
        ]);
        let preview = HashMap::from([
            ("application", "io.github.fxfd24.Aylbit"),
            ("profile", paths.id.as_str()),
        ]);
        let items = service.search_items(old.clone()).unwrap();
        assert_eq!(items.unlocked.len(), 1);
        items.unlocked[0].set_attributes(preview.clone()).unwrap();
        let mut reopened = Vault::default();
        let (chats, skills) = reopened.restore(&paths, true);
        assert_eq!(chats.threads.len(), 1);
        assert_eq!(skills.items().len(), 1);
        assert!(
            service
                .search_items(old.clone())
                .unwrap()
                .unlocked
                .is_empty()
        );
        assert_eq!(service.search_items(preview).unwrap().unlocked.len(), 1);
        // A second identity must never silently select the wrong key or overwrite data.
        service
            .get_default_collection()
            .unwrap()
            .create_item("fixture", old, &[0; 32], false, "application/octet-stream")
            .unwrap();
        let mut ambiguous = Vault::default();
        ambiguous.restore(&paths, true);
        assert!(ambiguous.broken_chats && ambiguous.broken_skills);
        assert!(ambiguous.save_chats(&paths, &Dialogues::default()).is_err());
        assert_eq!(fs::read(paths.data.join(CHATS)).unwrap(), saved);
    }
    #[test]
    fn encrypted_roundtrip_and_refusal() {
        let (_d, p) = temp();
        let mut key = [0; 32];
        SystemRandom::new().fill(&mut key).unwrap();
        let mut v = Vault {
            key: Some(aead::LessSafeKey::new(
                aead::UnboundKey::new(&aead::AES_256_GCM, &key).unwrap(),
            )),
            ..Default::default()
        };
        let mut d = Dialogues::default();
        d.add("Test phrase", "Test response", Origin::Model);
        v.save_chats(&p, &d).unwrap();
        let mut b = Book::default();
        for n in 0..3 {
            b.observe(Step::Timer(25), n, true);
        }
        v.save_skills(&p, &b).unwrap();
        assert_eq!(v.restore(&p, false).0.threads.len(), 0);
        let (history, book) = v.restore(&p, true);
        assert_eq!(history.threads.len(), 1);
        assert_eq!(book.items().len(), 1);
        let mut file = fs::read(p.data.join(CHATS)).unwrap();
        assert!(!String::from_utf8_lossy(&file).contains("Test phrase"));
        file[17] ^= 1;
        fs::write(p.data.join(CHATS), file).unwrap();
        assert!(v.restore(&p, true).0.threads.is_empty());
        assert!(v.save_chats(&p, &d).is_err());
        v.clear_chats(&p).unwrap();
        v.clear_skills(&p).unwrap();
        assert!(!p.data.join(CHATS).exists());
    }
}
