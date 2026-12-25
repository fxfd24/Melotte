//! Bound every hop, range and file. A partial download is never executable.
use crate::{profile, system};
use ring::digest::{self, Context};
use std::{
    fs::{self, File},
    io::{Read, Seek, Write},
    os::unix::fs::OpenOptionsExt,
    path::{Path, PathBuf},
    sync::{
        Arc,
        atomic::{AtomicBool, Ordering},
    },
    time::{Duration, Instant},
};
use url::Url;
pub type Result<T> = std::result::Result<T, &'static str>;
pub const STOP: &str = "Остановлено.";
const INVALID: &str = "Источник загрузки не подтверждён.";
const IO: &str = "Не удалось записать файл. Проверь место и права.";
const SIZE: &str = "Размер файла не совпал. Загрузка отклонена.";
const HASH: &str = "SHA-256 не совпал. Файл отклонён.";
const NETWORK: &str = "Сервер недоступен. Проверь соединение и попробуй продолжить.";
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum Source {
    Github,
    HuggingFace,
    Vosk,
    Wheel,
}
impl Source {
    fn trusted(self, url: &Url) -> bool {
        if url.scheme() != "https"
            || url.port().is_some()
            || !url.username().is_empty()
            || url.password().is_some()
            || url.fragment().is_some()
        {
            return false;
        }
        let Some(host) = url.host_str() else {
            return false;
        };
        match self {
            Self::Github => matches!(
                host,
                "github.com"
                    | "api.github.com"
                    | "release-assets.githubusercontent.com"
                    | "objects.githubusercontent.com"
                    | "github-releases.githubusercontent.com"
            ),
            Self::HuggingFace => {
                host == "huggingface.co"
                    || host.ends_with(".hf.co")
                    || host.ends_with(".huggingface.co")
            }
            Self::Vosk => host == "alphacephei.com",
            Self::Wheel => host == "files.pythonhosted.org",
        }
    }
}
#[derive(Clone, Default)]
pub struct Cancel(Arc<AtomicBool>);
impl Cancel {
    pub fn stop(&self) {
        self.0.store(true, Ordering::Release);
    }
    pub fn stopped(&self) -> bool {
        self.0.load(Ordering::Acquire)
    }
    pub fn check(&self) -> Result<()> {
        if self.stopped() { Err(STOP) } else { Ok(()) }
    }
}
pub fn hex(bytes: &[u8]) -> String {
    bytes.iter().map(|b| format!("{b:02x}")).collect()
}
pub fn hash(bytes: &[u8]) -> String {
    hex(digest::digest(&digest::SHA256, bytes).as_ref())
}
pub fn valid_hash(s: &str) -> bool {
    s.len() == 64
        && s.bytes()
            .all(|b| b.is_ascii_hexdigit() && !b.is_ascii_uppercase())
}
#[derive(Clone, Debug)]
pub struct Asset {
    pub url: String,
    pub source: Source,
    pub path: PathBuf,
    pub size: u64,
    pub digest: String,
}
impl Asset {
    pub fn partial(&self) -> PathBuf {
        let mut os = self.path.as_os_str().to_owned();
        os.push(".part");
        os.into()
    }
    pub fn present(&self) -> bool {
        length(&self.path) == Some(self.size)
    }
    pub fn downloaded(&self) -> u64 {
        if self.present() {
            self.size
        } else {
            length(&self.partial())
                .filter(|n| *n <= self.size)
                .unwrap_or_default()
        }
    }
    pub fn remove(&self) -> Result<()> {
        profile::remove(&self.partial())
            .and_then(|_| profile::remove(&self.path))
            .map_err(|_| "Не удалось удалить файл.")
    }
    pub fn checked(&self, cancel: &Cancel) -> Result<File> {
        verify(&self.path, self.size, &self.digest, cancel)
    }
    pub fn download(&self, cancel: &Cancel, mut report: impl FnMut(u64)) -> Result<()> {
        cancel.check()?;
        if self.size == 0 || !valid_hash(&self.digest) {
            return Err(INVALID);
        }
        let parent = self.path.parent().ok_or(IO)?;
        profile::ensure_dir(parent).map_err(|_| IO)?;
        if self.present() && self.checked(cancel).is_ok() {
            report(self.size);
            return Ok(());
        }
        cancel.check()?;
        let temp = self.partial();
        let mut offset = length(&temp).unwrap_or_default();
        if offset > self.size {
            profile::remove(&temp).map_err(|_| IO)?;
            offset = 0;
        }
        if offset < self.size {
            let mut r = request(&self.url, self.source, offset, cancel)?;
            let header = |key: &str| r.headers().get(key).and_then(|h| h.to_str().ok());
            offset = range(
                r.status().as_u16(),
                offset,
                self.size,
                header("Content-Range"),
                header("Content-Length"),
            )?;
            if system::disk(parent).is_none_or(|space| space < self.size - offset + 8 * 1024 * 1024)
            {
                return Err("Недостаточно места для загрузки.");
            }
            let mut input = r.body_mut().as_reader();
            self.receive(&mut input, offset, cancel, &mut report)?;
        }
        report(self.size);
        self.commit(cancel)
    }
    fn receive(
        &self,
        input: &mut impl Read,
        offset: u64,
        cancel: &Cancel,
        mut report: impl FnMut(u64),
    ) -> Result<()> {
        let mut fs = File::options()
            .write(true)
            .create(true)
            .mode(0o600)
            .custom_flags(rustix::fs::OFlags::NOFOLLOW.bits() as i32)
            .truncate(offset == 0)
            .append(offset != 0)
            .open(self.partial())
            .map_err(|_| IO)?;
        if fs.metadata().map_err(|_| IO)?.len() != offset {
            return Err(SIZE);
        }
        let mut buffer = vec![0; 128 * 1024];
        let mut bytes = offset;
        let mut last = Instant::now();
        loop {
            cancel.check()?;
            let n = input.read(&mut buffer).map_err(|_| NETWORK)?;
            cancel.check()?;
            if n == 0 {
                break;
            }
            if n as u64 > self.size - bytes {
                return Err(SIZE);
            }
            fs.write_all(&buffer[..n]).map_err(|_| IO)?;
            bytes += n as u64;
            if last.elapsed() >= Duration::from_millis(130) {
                report(bytes);
                last = Instant::now();
            }
        }
        if bytes != self.size {
            return Err("Загрузка прервалась. Можно продолжить.");
        }
        fs.sync_all().map_err(|_| IO)?;
        Ok(())
    }
    fn commit(&self, cancel: &Cancel) -> Result<()> {
        let temp = self.partial();
        if let Err(e) = verify(&temp, self.size, &self.digest, cancel) {
            if e == HASH || e == SIZE {
                let _ = profile::remove(&temp);
            }
            return Err(e);
        }
        cancel.check()?;
        fs::rename(temp, &self.path).map_err(|_| IO)
    }
}
fn range(
    status: u16,
    offset: u64,
    size: u64,
    range: Option<&str>,
    length: Option<&str>,
) -> Result<u64> {
    let offset = match status {
        206 if offset < size
            && range == Some(format!("bytes {offset}-{}/{size}", size - 1).as_str()) =>
        {
            offset
        }
        200 => 0,
        _ => return Err("Сервер вернул неверный диапазон файла."),
    };
    if length.is_some_and(|s| s.parse::<u64>().ok() != Some(size - offset)) {
        return Err(SIZE);
    }
    Ok(offset)
}
fn length(path: &Path) -> Option<u64> {
    let meta = path.symlink_metadata().ok()?;
    meta.is_file().then_some(meta.len())
}
pub fn verify(path: &Path, size: u64, digest: &str, cancel: &Cancel) -> Result<File> {
    cancel.check()?;
    if length(path) != Some(size) {
        return Err(SIZE);
    }
    let mut file = File::options()
        .read(true)
        .custom_flags(rustix::fs::OFlags::NOFOLLOW.bits() as i32)
        .open(path)
        .map_err(|_| "Файл недоступен.")?;
    let mut context = Context::new(&digest::SHA256);
    let mut buf = vec![0; 256 * 1024];
    let mut bytes = 0;
    loop {
        cancel.check()?;
        let n = file.read(&mut buf).map_err(|_| "Файл не прочитан.")?;
        if n == 0 {
            break;
        }
        bytes += n as u64;
        if bytes > size {
            return Err(SIZE);
        }
        context.update(&buf[..n]);
    }
    if bytes != size || hex(context.finish().as_ref()) != digest {
        return Err(HASH);
    }
    file.rewind().map_err(|_| IO)?;
    Ok(file)
}

fn request(
    raw: &str,
    source: Source,
    offset: u64,
    cancel: &Cancel,
) -> Result<ureq::http::Response<ureq::Body>> {
    let mut url = Url::parse(raw).map_err(|_| INVALID)?;
    let config = ureq::Agent::config_builder()
        .max_redirects(0)
        .max_redirects_will_error(false)
        .https_only(true)
        .user_agent(concat!("Atleyra/", env!("CARGO_PKG_VERSION")))
        .timeout_connect(Some(Duration::from_secs(12)))
        .timeout_recv_response(Some(Duration::from_secs(25)))
        .timeout_per_read(Some(Duration::from_secs(12)))
        .build();
    let agent = ureq::Agent::new_with_config(config);
    for _ in 0..6 {
        cancel.check()?;
        if !source.trusted(&url) {
            return Err(INVALID);
        }
        let mut request = agent
            .get(url.as_str())
            .header("Accept-Encoding", "identity");
        if offset > 0 {
            request = request.header("Range", format!("bytes={offset}-"));
        }
        let r = request.call().map_err(|_| NETWORK)?;
        if r.status().is_redirection() {
            let location = r
                .headers()
                .get("location")
                .and_then(|s| s.to_str().ok())
                .ok_or(INVALID)?;
            url = url.join(location).map_err(|_| INVALID)?;
        } else if r.status().is_success() {
            return Ok(r);
        } else {
            return Err(NETWORK);
        }
    }
    Err(INVALID)
}
pub fn metadata(url: &str, max: u64, cancel: &Cancel) -> Result<Vec<u8>> {
    let mut response = request(url, Source::Github, 0, cancel)?;
    if response.status().as_u16() != 200 {
        return Err(NETWORK);
    }
    let mut data = Vec::new();
    response
        .body_mut()
        .as_reader()
        .take(max + 1)
        .read_to_end(&mut data)
        .map_err(|_| NETWORK)?;
    cancel.check()?;
    if data.len() as u64 > max {
        return Err(SIZE);
    }
    Ok(data)
}
pub fn series(assets: &[Asset], cancel: &Cancel, mut report: impl FnMut(u64, u64)) -> Result<()> {
    let total = assets.iter().map(|a| a.size).sum();
    let mut done = 0;
    for asset in assets {
        asset.download(cancel, |n| report(done + n, total))?;
        done += asset.size;
    }
    Ok(())
}
#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn hosts() {
        for raw in [
            "http://github.com/x",
            "https://api.github.com@bad.test",
            "https://github.com:9090",
            "https://github.com.fake.test",
            "https://github.com/#x",
            "https://bad@github.com",
            "https://huggingface.co",
        ] {
            assert!(!Source::Github.trusted(&Url::parse(raw).unwrap()));
        }
        assert!(Source::HuggingFace.trusted(&Url::parse("https://cdn-lfs.hf.co/x").unwrap()));
        assert!(
            Source::Github
                .trusted(&Url::parse("https://release-assets.githubusercontent.com/x").unwrap())
        );
    }
    #[test]
    fn restart_and_tamper() {
        let d = tempfile::tempdir().unwrap();
        let asset = Asset {
            url: String::new(),
            source: Source::Vosk,
            path: d.path().join("test"),
            size: 6,
            digest: hash(b"abcdef"),
        };
        let cancel = Cancel::default();
        assert!(asset.receive(&mut &b"abc"[..], 0, &cancel, |_| {}).is_err());
        assert_eq!(asset.downloaded(), 3);
        assert!(range(206, 3, 6, Some("bytes 2-5/6"), None).is_err());
        assert_eq!(range(206, 3, 6, Some("bytes 3-5/6"), Some("3")), Ok(3));
        assert_eq!(range(200, 3, 6, None, Some("6")), Ok(0));
        asset.receive(&mut &b"def"[..], 3, &cancel, |_| {}).unwrap();
        cancel.stop();
        assert_eq!(asset.commit(&cancel), Err(STOP));
        assert!(!asset.present());
        let next = Cancel::default();
        asset.commit(&next).unwrap();
        assert!(asset.checked(&next).is_ok());
        fs::write(asset.partial(), b"abcdeg").unwrap();
        assert_eq!(asset.commit(&next), Err(HASH));
        assert!(!asset.partial().exists());
        assert!(asset.checked(&next).is_ok());
        assert!(
            asset
                .receive(&mut &b"abcdeff"[..], 0, &next, |_| {})
                .is_err()
        );
        asset.remove().unwrap();
        assert!(!asset.path.exists());
    }
}
