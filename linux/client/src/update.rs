//! Independent Linux update channel. Never interpret a Windows manifest as
//! Linux, run a download on check, or install without a second user action.
use crate::{
    install::Installer,
    profile::Paths,
    transfer::{self, Asset, Cancel, Result, Source},
};
use base64::{Engine, engine::general_purpose::STANDARD};
use serde::Deserialize;
use std::{
    fs::{self, File},
    io::{Read, Seek},
    os::unix::fs::PermissionsExt,
    path::{Path, PathBuf},
    sync::LazyLock,
};
pub const VERSION: &str = env!("CARGO_PKG_VERSION");
pub const LITE: bool = cfg!(feature = "lite");
pub const MARKER: &str = if LITE {
    concat!("Orbit/Linux/x86_64/", env!("CARGO_PKG_VERSION"), "/lite\0")
} else {
    concat!("Orbit/Linux/x86_64/", env!("CARGO_PKG_VERSION"), "/full\0")
};
const ROOT: &str = "https://github.com/fxfd24/Orbit/releases";
const INVALID: &str =
    "Не удалось проверить выпуск Orbit для Linux. Текущая версия остаётся на месте.";
const CHANNEL: &str = "Выпуск Linux недоступен. Проверь сеть.";
const BINARY: &str = "Версия, формат или редакция файла не совпали с выпуском.";
const IO: &str = "Не удалось сохранить обновление. Проверь место и права.";
pub static INSTALLED: LazyLock<News> = LazyLock::new(|| {
    serde_json::from_slice(include_bytes!("../../../releases/2.2.1.json")).expect("release notes")
});
pub const COVER: &[u8] = include_bytes!("../../../docs/message-221.png");
#[derive(Deserialize, Clone, Debug)]
pub struct Item {
    pub title: String,
    pub body: String,
    pub example: String,
    pub media: String,
    pub alt: String,
}
#[derive(Deserialize, Clone, Debug)]
pub struct News {
    pub version: String,
    pub date: String,
    pub title: String,
    pub summary: String,
    pub highlights: Vec<Item>,
    pub fixes: Vec<String>,
}
#[derive(Deserialize, Clone, Debug)]
pub struct Package {
    pub size: u64,
    pub sha256: String,
}
#[derive(Deserialize, Clone, Debug)]
pub struct Release {
    schema: u32,
    repository: String,
    platform: String,
    pub notes: News,
    portable: Package,
    lite: Package,
    art: Option<Package>,
}
#[derive(Deserialize)]
struct Envelope {
    payload: String,
    signature: String,
}
fn version(s: &str) -> Option<[u16; 3]> {
    let mut parts = s.split('.');
    let mut next = || {
        let text = parts.next()?;
        let n = text.parse::<u16>().ok()?;
        (n < 65535 && n.to_string() == text).then_some(n)
    };
    let number = [next()?, next()?, next()?];
    parts.next().is_none().then_some(number)
}
impl News {
    fn valid(&self) -> bool {
        let clean = |s: &str, n: usize| {
            !s.trim().is_empty()
                && s.chars().count() <= n
                && !s.chars().any(|c| {
                    c.is_control() || matches!(c,'\u{202a}'..='\u{202e}'|'\u{2066}'..='\u{2069}')
                })
        };
        version(&self.version).is_some()
            && clean(&self.title, 96)
            && clean(&self.summary, 340)
            && clean(&self.date, 10)
            && (1..=10).contains(&self.highlights.len())
            && self.fixes.len() <= 20
            && self.fixes.iter().all(|s| clean(s, 340))
            && self.highlights.iter().all(|i| {
                clean(&i.title, 75)
                    && clean(&i.body, 520)
                    && clean(&i.example, 300)
                    && clean(&i.media, 80)
                    && clean(&i.alt, 150)
            })
    }
}
fn key() -> Result<(Vec<u8>, Vec<u8>)> {
    let xml = include_str!("../../../src/update-public.xml");
    let field = |tag: &str| -> Result<Vec<u8>> {
        let s = xml
            .split_once(&format!("<{tag}>"))
            .ok_or(INVALID)?
            .1
            .split_once(&format!("</{tag}>"))
            .ok_or(INVALID)?
            .0;
        STANDARD.decode(s).map_err(|_| INVALID)
    };
    Ok((field("Modulus")?, field("Exponent")?))
}
fn signed(bytes: &[u8], n: &[u8], e: &[u8]) -> Result<Release> {
    if n.len() != 384 || n[0] & 128 == 0 || bytes.len() > 65536 {
        return Err(INVALID);
    }
    let envelope: Envelope = serde_json::from_slice(bytes).map_err(|_| INVALID)?;
    let data = STANDARD.decode(envelope.payload).map_err(|_| INVALID)?;
    let sig = STANDARD.decode(envelope.signature).map_err(|_| INVALID)?;
    let rsa = ring::signature::RsaPublicKeyComponents { n, e };
    rsa.verify(&ring::signature::RSA_PKCS1_2048_8192_SHA256, &data, &sig)
        .map_err(|_| INVALID)?;
    parse(&data)
}
fn parse(bytes: &[u8]) -> Result<Release> {
    let package = |p: &Package, mb: u64| {
        p.size > 0 && p.size <= mb * 1024 * 1024 && transfer::valid_hash(&p.sha256)
    };
    let r: Release = serde_json::from_slice(bytes).map_err(|_| INVALID)?;
    if r.schema != 1
        || r.repository != "fxfd24/Orbit"
        || r.platform != "linux-x86_64"
        || !r.notes.valid()
        || !package(&r.portable, 200)
        || !package(&r.lite, 200)
        || r.art.as_ref().is_some_and(|p| !package(p, 10))
    {
        return Err(INVALID);
    }
    Ok(r)
}
pub fn check(cancel: &Cancel) -> Result<Release> {
    let bytes = transfer::metadata(
        &format!("{ROOT}/latest/download/Orbit-Linux.update.json"),
        65536,
        cancel,
    )
    .map_err(|_| CHANNEL)?;
    cancel.check()?;
    let (n, e) = key()?;
    signed(&bytes, &n, &e)
}
impl Release {
    pub fn available(&self) -> bool {
        version(&self.notes.version) > version(VERSION)
    }
    pub fn package(&self) -> &Package {
        if LITE { &self.lite } else { &self.portable }
    }
    fn asset(&self, paths: &Paths, package: &Package, name: &str) -> Asset {
        let v = &self.notes.version;
        Asset {
            path: paths.cache.join("updates").join(v).join(name),
            url: format!("{ROOT}/download/v{v}/{name}"),
            source: Source::Github,
            size: package.size,
            digest: package.sha256.clone(),
        }
    }
    fn binary(&self, paths: &Paths) -> Asset {
        self.asset(
            paths,
            self.package(),
            if LITE {
                "Orbit-Linux-Lite-x86_64"
            } else {
                "Orbit-Linux-x86_64"
            },
        )
    }
    pub fn download(&self, paths: &Paths, cancel: &Cancel, report: impl FnMut(u64)) -> Result<()> {
        if !self.available() {
            return Err(INVALID);
        }
        self.binary(paths).download(cancel, report)?;
        self.verify(paths, cancel)?;
        Ok(())
    }
    fn verify(&self, paths: &Paths, cancel: &Cancel) -> Result<File> {
        if !self.available() {
            return Err(INVALID);
        }
        let mut file = self.binary(paths).checked(cancel)?;
        let mark = format!(
            "Orbit/Linux/x86_64/{}/{}\0",
            self.notes.version,
            if LITE { "lite" } else { "full" }
        );
        let mut header = [0; 20];
        file.read_exact(&mut header).map_err(|_| BINARY)?;
        if &header[..6] != b"\x7fELF\x02\x01"
            || !matches!(header[16], 2 | 3)
            || header[17] != 0
            || header[18..] != [62, 0]
        {
            return Err(BINARY);
        }
        let mut data = Vec::new();
        let mut buf = vec![0; 128 * 1024];
        loop {
            cancel.check()?;
            let n = file.read(&mut buf).map_err(|_| BINARY)?;
            if n == 0 {
                break;
            }
            data.extend_from_slice(&buf[..n]);
            if data.windows(mark.len()).any(|w| w == mark.as_bytes()) {
                file.rewind().map_err(|_| BINARY)?;
                return Ok(file);
            }
            data.drain(..data.len().saturating_sub(mark.len()));
        }
        Err(BINARY)
    }
    pub fn apply(
        &self,
        paths: &Paths,
        portable: Option<&Path>,
        cancel: &Cancel,
    ) -> Result<PathBuf> {
        let mut verified = self.verify(paths, cancel)?;
        let installer = Installer::new(paths, LITE);
        let installed = std::env::current_exe().ok().as_deref() == Some(installer.binary());
        let target = if installed {
            installer.binary()
        } else {
            portable.ok_or(IO)?
        };
        let folder = target.parent().ok_or(IO)?;
        let mut copy = tempfile::NamedTempFile::new_in(folder).map_err(|_| IO)?;
        std::io::copy(&mut verified, &mut copy).map_err(|_| IO)?;
        copy.as_file()
            .set_permissions(fs::Permissions::from_mode(0o700))
            .map_err(|_| IO)?;
        copy.as_file().sync_all().map_err(|_| IO)?;
        let package = self.package();
        transfer::verify(copy.path(), package.size, &package.sha256, cancel)?;
        cancel.check()?;
        if installed {
            installer.install(copy.path()).map_err(|_| IO)?;
        } else {
            copy.persist_noclobber(target)
                .map_err(|_| "Выбери новое имя. Файл уже существует или недоступен.")?;
        }
        Ok(target.to_path_buf())
    }
    pub fn artwork(&self, paths: &Paths, index: usize, cancel: &Cancel) -> Result<Vec<Vec<u8>>> {
        let package = self.art.as_ref().ok_or(INVALID)?;
        let asset = self.asset(paths, package, "Orbit-News.zip");
        if !self.available() || index >= self.notes.highlights.len() {
            return Err(INVALID);
        }
        asset.download(cancel, |_| {})?;
        let mut zip = zip::ZipArchive::new(asset.checked(cancel)?).map_err(|_| INVALID)?;
        if zip.len() > 128 {
            return Err(INVALID);
        }
        let mut names: Vec<_> = zip
            .file_names()
            .filter(|n| n.starts_with(&format!("{index}-")) && n.ends_with(".jpg"))
            .map(str::to_string)
            .collect();
        names.sort();
        let mut frames = vec![];
        for name in names.iter().take(32) {
            cancel.check()?;
            let file = zip.by_name(name).map_err(|_| INVALID)?;
            if file.size() > 524288 {
                return Err(INVALID);
            }
            let mut data = vec![];
            file.take(524289)
                .read_to_end(&mut data)
                .map_err(|_| INVALID)?;
            if data.len() > 524288 {
                return Err(INVALID);
            }
            frames.push(data);
        }
        Ok(frames)
    }
}
#[cfg(test)]
mod tests {
    use super::*;
    use serde_json::json;
    fn release(data: &[u8]) -> serde_json::Value {
        let mut notes: serde_json::Value =
            serde_json::from_slice(include_bytes!("../../../releases/2.2.1.json")).unwrap();
        notes["version"] = json!("2.3.0");
        let p = json!({"size":data.len(),"sha256":transfer::hash(data)});
        json!({"schema":1,"repository":"fxfd24/Orbit","platform":"linux-x86_64","notes":notes,"portable":p,"lite":p})
    }
    #[test]
    fn release_guard() {
        assert_eq!(INSTALLED.version, VERSION);
        assert!(INSTALLED.valid());
        for v in [
            "1.00.3",
            "1.2",
            "../2.3.4",
            "2.3.65535",
            "2.3.4-alpha",
            "-1.0.0",
        ] {
            assert!(version(v).is_none());
        }
        let mut data = release(b"demo");
        let (n, e) = key().unwrap();
        assert_eq!(n.len(), 384);
        let envelope = json!({"payload":STANDARD.encode(data.to_string()),"signature":STANDARD.encode([0;384])});
        assert!(signed(envelope.to_string().as_bytes(), &n, &e).is_err());
        data["repository"] = json!("demo/Other");
        assert!(parse(data.to_string().as_bytes()).is_err());
    }
    // Generate a disposable signer. No publisher secret or production
    // verification bypass is needed to exercise a positive update-review.
    #[test]
    #[ignore = "requires openssl CLI, run by tests/check.sh"]
    fn signed_manifest_roundtrip() {
        let dir = tempfile::tempdir().unwrap();
        let openssl = |args: &[&str]| {
            let result = std::process::Command::new("/usr/bin/openssl")
                .args(args)
                .current_dir(dir.path())
                .output()
                .unwrap();
            assert!(result.status.success());
            result.stdout
        };
        openssl(&[
            "genpkey",
            "-algorithm",
            "RSA",
            "-pkeyopt",
            "rsa_keygen_bits:3072",
            "-out",
            "ephemeral.pem",
        ]);
        let public = String::from_utf8(openssl(&[
            "rsa",
            "-in",
            "ephemeral.pem",
            "-modulus",
            "-noout",
        ]))
        .unwrap();
        let n: Vec<u8> = public
            .trim()
            .strip_prefix("Modulus=")
            .unwrap()
            .as_bytes()
            .chunks_exact(2)
            .map(|pair| u8::from_str_radix(std::str::from_utf8(pair).unwrap(), 16).unwrap())
            .collect();
        let payload = release(b"synthetic").to_string();
        fs::write(dir.path().join("notes.json"), &payload).unwrap();
        let signature = openssl(&["dgst", "-sha256", "-sign", "ephemeral.pem", "notes.json"]);
        fs::remove_file(dir.path().join("ephemeral.pem")).unwrap();
        let mut envelope =
            json!({"payload":STANDARD.encode(payload),"signature":STANDARD.encode(signature)});
        let e = [1, 0, 1];
        let verified = signed(envelope.to_string().as_bytes(), &n, &e).unwrap();
        assert!(verified.available());
        assert!(!verified.notes.highlights[0].example.is_empty());
        let publisher = key().unwrap();
        assert!(signed(envelope.to_string().as_bytes(), &publisher.0, &publisher.1).is_err());
        envelope["payload"] = json!(STANDARD.encode(release(b"other").to_string()));
        assert!(signed(envelope.to_string().as_bytes(), &n, &e).is_err());
    }

    #[test]
    fn update_review() {
        let dir = tempfile::tempdir().unwrap();
        let paths = Paths::at(dir.path(), dir.path(), dir.path());
        let mut fake = b"\x7fELF\x02\x01".to_vec();
        fake.resize(16, 0);
        fake.extend([3, 0, 62, 0]);
        fake.extend_from_slice(MARKER.replace(VERSION, "2.3.0").as_bytes());
        let r = parse(release(&fake).to_string().as_bytes()).unwrap();
        assert!(r.available() && !r.notes.highlights[0].example.is_empty());
        let package = r.binary(&paths);
        let current = dir.path().join("current");
        fs::write(&current, b"unchanged").unwrap();
        assert!(!package.path.exists());
        crate::profile::atomic(&package.path, &fake).unwrap();
        let cancel = Cancel::default();
        assert!(r.verify(&paths, &cancel).is_ok());
        assert!(r.apply(&paths, Some(&current), &cancel).is_err());
        let portable = dir.path().join("Portable");
        let stopped = Cancel::default();
        stopped.stop();
        assert!(r.apply(&paths, Some(&portable), &stopped).is_err());
        assert!(!portable.exists());
        assert_eq!(r.apply(&paths, Some(&portable), &cancel).unwrap(), portable);
        assert_eq!(fs::read(&portable).unwrap(), fake);
        fake[8] = 42;
        fs::write(&package.path, &fake).unwrap();
        assert!(r.verify(&paths, &cancel).is_err());
        assert_eq!(fs::read(current).unwrap(), b"unchanged");
    }
}
