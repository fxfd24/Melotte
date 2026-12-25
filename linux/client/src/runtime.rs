//! Runtimes are kept as verified archives. Each launch extracts only a fixed
//! set of files to a new 0700 directory. No path or link from the archive is trusted.
use crate::{
    catalog, profile,
    transfer::{Asset, Cancel, Result},
};
use std::{
    fs::File,
    io::{Read, Write},
    os::unix::fs::OpenOptionsExt,
    path::Path,
};
use tempfile::TempDir;

const INVALID: &str = "Движок повреждён или имеет неизвестный формат. Загрузи его заново.";
const SPACE: &str = "Не удалось распаковать движок. Проверь место на диске.";
const LIBS: &[(&str, &str)] = &[
    ("libggml", "1.3.0"),
    ("libggml-base", "1.3.0"),
    ("libllama", "1.2.0"),
    ("libllama-common", "1.2.0"),
    ("libmtmd", "1.2.0"),
];
const CPUS: &[&str] = &[
    "x64",
    "sse42",
    "sandybridge",
    "ivybridge",
    "piledriver",
    "haswell",
    "skylakex",
    "alderlake",
    "cannonlake",
    "cascadelake",
    "cooperlake",
    "icelake",
    "sapphirerapids",
    "zen4",
];
const RUSSIAN: &[(&str, u64)] = &[
    ("graph/phones/word_boundary.int", 2166),
    ("graph/Gr.fst", 32288259),
    ("graph/HCLr.fst", 32993810),
    ("graph/disambig_tid.int", 25),
    ("am/final.mdl", 15862383),
    ("README", 660),
    ("conf/model.conf", 289),
    ("conf/mfcc.conf", 131),
    ("ivector/final.dubm", 168048),
    ("ivector/global_cmvn.stats", 1077),
    ("ivector/final.ie", 9927287),
    ("ivector/final.mat", 44975),
    ("ivector/splice.conf", 35),
    ("ivector/online_cmvn.conf", 95),
];
fn temp(root: &Path) -> Result<TempDir> {
    let dir = root.join("runtime");
    profile::ensure_dir(&dir).map_err(|_| SPACE)?;
    tempfile::Builder::new()
        .prefix("engine-")
        .tempdir_in(dir)
        .map_err(|_| SPACE)
}
fn save(
    path: &Path,
    input: &mut impl Read,
    expected: u64,
    exe: bool,
    cancel: &Cancel,
) -> Result<()> {
    let parent = path.parent().ok_or(INVALID)?;
    profile::ensure_dir(parent).map_err(|_| SPACE)?;
    let mut out = File::options()
        .create_new(true)
        .write(true)
        .mode(if exe { 0o700 } else { 0o600 })
        .open(path)
        .map_err(|_| SPACE)?;
    let mut buffer = vec![0; 64 * 1024];
    let mut count = 0;
    loop {
        cancel.check()?;
        let n = input.read(&mut buffer).map_err(|_| INVALID)?;
        if n == 0 {
            break;
        }
        count += n as u64;
        if count > expected {
            return Err(INVALID);
        }
        out.write_all(&buffer[..n]).map_err(|_| SPACE)?;
    }
    if expected != count {
        return Err(INVALID);
    }
    Ok(())
}
pub fn llama(root: &Path, gpu: bool, cancel: &Cancel) -> Result<TempDir> {
    let asset = catalog::runtime(root, gpu);
    let mut archive = tar::Archive::new(flate2::read::GzDecoder::new(asset.checked(cancel)?));
    let dir = temp(root)?;
    let mut names = vec![
        "llama-server".to_string(),
        "libllama-server-impl.so".to_string(),
    ];
    names.extend(LIBS.iter().map(|(lib, v)| format!("{lib}.so.{v}")));
    names.extend(CPUS.iter().map(|cpu| format!("libggml-cpu-{cpu}.so")));
    if gpu {
        names.push("libggml-vulkan.so".into());
    }
    let mut budget = 180 * 1024 * 1024u64;
    for entry in archive.entries().map_err(|_| INVALID)? {
        cancel.check()?;
        let mut entry = entry.map_err(|_| INVALID)?;
        if !entry.header().entry_type().is_file() {
            continue;
        }
        let path = entry.path().map_err(|_| INVALID)?;
        let Ok(name) = path.strip_prefix("llama-b13368") else {
            continue;
        };
        let Some(file) = names.iter().find(|literal| Path::new(literal) == name) else {
            continue;
        };
        let size = entry.size();
        budget = budget.checked_sub(size).ok_or(INVALID)?;
        save(
            &dir.path().join(file),
            &mut entry,
            size,
            file == "llama-server",
            cancel,
        )?;
    }
    for file in names {
        if !dir.path().join(&file).is_file()
            && (!file.starts_with("libggml-cpu-") || file == "libggml-cpu-x64.so")
        {
            return Err(INVALID);
        }
    }
    for (lib, v) in LIBS {
        let full = dir.path().join(format!("{lib}.so.{v}"));
        for alias in [format!("{lib}.so.1"), format!("{lib}.so")] {
            std::fs::hard_link(&full, dir.path().join(alias)).map_err(|_| SPACE)?;
        }
    }
    cancel.check()?;
    Ok(dir)
}
fn zip_files(
    asset: &Asset,
    folder: &Path,
    prefix: &str,
    entries: &[(&str, u64)],
    cancel: &Cancel,
) -> Result<()> {
    let mut archive = zip::ZipArchive::new(asset.checked(cancel)?).map_err(|_| INVALID)?;
    for (name, size) in entries {
        let mut file = archive
            .by_name(&format!("{prefix}/{name}"))
            .map_err(|_| INVALID)?;
        if !file.is_file() || file.is_symlink() || file.size() != *size {
            return Err(INVALID);
        }
        save(&folder.join(name), &mut file, *size, false, cancel)?;
    }
    Ok(())
}
pub fn speech(root: &Path, cancel: &Cancel) -> Result<TempDir> {
    let dir = temp(root)?;
    let [engine, model] = catalog::voice(root);
    zip_files(
        &engine,
        dir.path(),
        "vosk",
        &[("libvosk.so", 25986496)],
        cancel,
    )?;
    zip_files(
        &model,
        &dir.path().join("model"),
        "vosk-model-small-ru-0.22",
        RUSSIAN,
        cancel,
    )?;
    Ok(dir)
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn limit_extraction() {
        let d = tempfile::tempdir().unwrap();
        let p = d.path().join("file");
        assert_eq!(
            save(&p, &mut &b"excess"[..], 4, false, &Cancel::default()),
            Err(INVALID)
        );
        assert!(save(&p, &mut &b"data"[..], 4, false, &Cancel::default()).is_err());
    }
    #[test]
    #[ignore = "requires verified Linux engine archives in ORBIT_ENGINE_FIXTURES, no models or microphone"]
    fn linux_binaries() {
        let root = std::env::var_os("ORBIT_ENGINE_FIXTURES").unwrap();
        let dir = Path::new(&root);
        let cancel = Cancel::default();
        for gpu in [false, true] {
            let tmp = llama(dir, gpu, &cancel).unwrap();
            let output = std::process::Command::new(tmp.path().join("llama-server"))
                .env_clear()
                .env("LD_LIBRARY_PATH", tmp.path())
                .env("HOME", tmp.path())
                .env("PATH", "/usr/bin:/bin")
                .current_dir(tmp.path())
                .arg("--help")
                .output()
                .unwrap();
            let out = String::from_utf8_lossy(&output.stdout);
            let err = String::from_utf8_lossy(&output.stderr);
            assert!(output.status.success(), "{err}");
            for arg in [
                "--no-agent",
                "--no-webui",
                "--no-mmproj",
                "--offline",
                "--no-cache-prompt",
                "--no-slots",
                "--no-warmup",
                "--log-disable",
                "--reasoning",
                "LLAMA_API_KEY",
            ] {
                assert!(out.contains(arg) || err.contains(arg), "missing {arg}");
            }
        }
        let tmp = temp(dir).unwrap();
        zip_files(
            &catalog::voice(dir)[0],
            tmp.path(),
            "vosk",
            &[("libvosk.so", 25986496)],
            &cancel,
        )
        .unwrap();
        // SAFETY: this is the pinned wheel re-verified above. No recording or recognition.
        let _lib = unsafe { libloading::Library::new(tmp.path().join("libvosk.so")).unwrap() };
    }
}
