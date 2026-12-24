//! Same immutable model catalogue and memory budget as Hardware.cs.
//! The only platform-specific payloads are the pinned Linux runtimes.
use crate::{
    profile,
    system::{GIB, Hardware},
    transfer::{Asset, Cancel, Result, Source},
};
use serde::Deserialize;
use std::{
    path::{Path, PathBuf},
    sync::LazyLock,
};

pub const OLLAMA: &str = "ollama:qwen3.5:4b";
pub fn brain_name(key: &str) -> &'static str {
    match key {
        OLLAMA => "Ollama · Qwen 3.5 4B",
        "rules" => "Команды Linux",
        _ => find(key).map_or("Orbit Mini", |m| m.name.as_str()),
    }
}
pub fn neural(key: &str) -> bool {
    key == OLLAMA || find(key).is_some()
}
#[derive(Deserialize, Debug)]
pub struct ModelFile {
    pub rfilename: String,
    pub size: u64,
    pub digest: String,
}
#[derive(Deserialize, Debug)]
pub struct Model {
    pub key: String,
    pub name: String,
    pub id: String,
    pub sha: String,
    pub license: String,
    pub files: Vec<ModelFile>,
}
pub static ALL: LazyLock<Vec<Model>> = LazyLock::new(|| {
    serde_json::from_slice(include_bytes!("../../../models/catalog.json"))
        .expect("models/catalog.json")
});
pub fn find(key: &str) -> Option<&'static Model> {
    ALL.iter().find(|m| m.key == key)
}

#[derive(Deserialize)]
struct Package {
    url: String,
    digest: String,
    size: u64,
}
#[derive(Deserialize)]
struct Runtimes {
    cpu: Package,
    vulkan: Package,
    vosk: Package,
    russian: Package,
}
static PACKS: LazyLock<Runtimes> = LazyLock::new(|| {
    serde_json::from_str(include_str!("../runtimes.json")).expect("client/runtimes.json")
});
impl Package {
    fn asset(&self, folder: &Path, source: Source) -> Asset {
        let file = self.url.rsplit('/').next().unwrap();
        Asset {
            path: folder.join(file),
            size: self.size,
            digest: self.digest.clone(),
            url: self.url.clone(),
            source,
        }
    }
}
pub fn runtime(dir: &Path, gpu: bool) -> Asset {
    let pack = if gpu { &PACKS.vulkan } else { &PACKS.cpu };
    pack.asset(dir, Source::Github)
}
pub fn voice(dir: &Path) -> [Asset; 2] {
    [
        PACKS.vosk.asset(dir, Source::Wheel),
        PACKS.russian.asset(dir, Source::Vosk),
    ]
}
pub fn packages(paths: &profile::Paths) -> PathBuf {
    paths.data.join("models")
}
impl Model {
    pub fn size(&self) -> u64 {
        self.files.iter().map(|f| f.size).sum()
    }
    pub fn need(&self) -> f64 {
        ((self.size() as f64 / GIB * 1.12 + 0.85) * 10.).ceil() / 10.
    }
    pub fn assets(&self, dir: &Path) -> Vec<Asset> {
        self.files
            .iter()
            .map(|f| Asset {
                source: Source::HuggingFace,
                url: format!(
                    "https://huggingface.co/{}/resolve/{}/{}",
                    self.id, self.sha, f.rfilename
                ),
                path: dir
                    .join(&self.key)
                    .join(f.rfilename.rsplit('/').next().unwrap()),
                size: f.size,
                digest: f.digest.clone(),
            })
            .collect()
    }
    pub fn bundle(&self, dir: &Path, h: &Hardware) -> Vec<Asset> {
        let mut assets = vec![runtime(dir, h.gpu_fits(self.need()))];
        assets.extend(self.assets(dir));
        assets
    }
    pub fn check(&self, dir: &Path, cancel: &Cancel) -> Result<PathBuf> {
        let files = self.assets(dir);
        for f in &files {
            f.checked(cancel)?;
        }
        Ok(files[0].path.clone())
    }
    pub fn delete(&self, dir: &Path) -> Result<()> {
        for f in self.assets(dir) {
            f.remove()?;
        }
        let _ = std::fs::remove_dir(dir.join(&self.key));
        Ok(())
    }
    pub fn state(&self, dir: &Path, h: &Hardware) -> Local {
        let files = self.assets(dir);
        let pack = runtime(dir, h.gpu_fits(self.need()));
        let downloaded = files.iter().map(Asset::downloaded).sum::<u64>();
        Local {
            ready: pack.present() && files.iter().all(Asset::present),
            downloaded,
            missing: self.size() - downloaded + pack.size - pack.downloaded(),
        }
    }
}
#[derive(Clone, Copy, Debug)]
pub struct Local {
    pub ready: bool,
    pub missing: u64,
    pub downloaded: u64,
}
impl Local {
    pub fn space(self, h: &Hardware) -> bool {
        h.disk > self.missing + 200 * 1024 * 1024
    }
}
pub fn recommend(h: &Hardware) -> Option<&'static Model> {
    let keys = [
        "Qwen3.5-9B",
        "Qwen3.5-4B",
        "Qwen3.5-2B",
        "Qwen3-1.7B",
        "Qwen3-0.6B",
    ];
    let mut list = keys
        .into_iter()
        .filter_map(find)
        .filter(|m| h.disk == 0 || m.size() + 268435456 < h.disk);
    list.clone()
        .find(|m| h.gpu_fits(m.need()) && m.need() <= h.vram * 0.8)
        .or_else(|| {
            list.clone().find(|m| {
                h.cpu_fits(m.need())
                    && m.need() <= (h.free * 0.8).min(if h.threads >= 12 { 4.7 } else { 2.2 })
            })
        })
        .or_else(|| list.rfind(|m| h.cpu_fits(m.need()) && h.free >= m.need() + 0.25))
}
#[cfg(test)]
mod tests {
    use super::*;
    use crate::transfer::valid_hash;
    #[test]
    fn immutable_catalogue() {
        assert_eq!(ALL.len(), 128);
        assert_eq!(ALL.iter().map(|m| m.files.len()).sum::<usize>(), 150);
        let dir = Path::new("/demo");
        let mut keys = std::collections::HashSet::new();
        for m in ALL.iter() {
            assert!(keys.insert(&m.key));
            assert!(
                m.need() > 0. && m.sha.len() == 40 && m.sha.bytes().all(|b| b.is_ascii_hexdigit())
            );
            for f in m.assets(dir) {
                assert!(f.size > 0 && valid_hash(&f.digest));
                assert!(f.path.starts_with(dir));
                assert_eq!(f.path.extension().unwrap(), "gguf");
                assert_eq!(f.path.parent(), Some(dir.join(&m.key).as_path()));
                assert!(!f.url.contains(".."));
                assert!(f.url.contains(&m.sha));
            }
        }
        for f in voice(dir)
            .into_iter()
            .chain([runtime(dir, false), runtime(dir, true)])
        {
            assert!(f.size > 0 && valid_hash(&f.digest));
            assert!(f.url.starts_with("https://"));
        }
    }
    #[test]
    fn modest_machine() {
        let mut h = Hardware {
            ram: 8.,
            free: 3.,
            threads: 4,
            disk: 9 << 30,
            ..Default::default()
        };
        let recommended = recommend(&h).unwrap();
        assert!(recommended.need() <= 2.2);
        h.disk = 100;
        assert!(recommend(&h).is_none());
        h.disk = 20 << 30;
        h.ram = 2.;
        assert!(recommend(&h).is_none());
        h.vram = 12.;
        assert_eq!(recommend(&h).unwrap().key, "Qwen3.5-9B");
    }
}
