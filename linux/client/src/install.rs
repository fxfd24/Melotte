//! Per-user install transaction. Fixed destinations only, with an on-disk
//! rollback journal. Reopening the installer after interruption restores the
//! previous generation before making any more changes.
use crate::{
    profile::{self, Paths},
    transfer,
};
use serde::{Deserialize, Serialize};
use std::{
    fs::{self, File},
    io::{self, Read, Write},
    os::unix::fs::PermissionsExt,
    path::{Path, PathBuf},
};
const BAD: &str = "Файлы установки изменены. Чужие файлы оставлены на месте.";
const MAX: u64 = 250 * 1024 * 1024;
#[derive(Serialize, Deserialize)]
struct Receipt {
    schema: u8,
    files: [String; 3],
}
pub struct Installer {
    folder: PathBuf,
    previous_binary: PathBuf,
    files: [PathBuf; 5],
    lite: bool,
}
impl Installer {
    pub fn new(paths: &Paths, lite: bool) -> Self {
        let variant = if lite { "lite" } else { "full" };
        let folder = paths.data_home.join("atleyra/app").join(variant);
        let name = if lite { "Atleyra-Lite" } else { "Atleyra" };
        let desktop = paths
            .data_home
            .join("applications")
            .join(format!("io.github.fxfd24.{name}.desktop"));
        let files = [
            folder.join(name),
            folder.join("aylbi.svg"),
            desktop,
            folder.join("installed.json"),
            paths.autostart.clone(),
        ];
        Self {
            folder,
            previous_binary: paths
                .data_home
                .join("orbit/app")
                .join(variant)
                .join(if lite { "Orbit-Lite" } else { "Orbit" }),
            files,
            lite,
        }
    }
    pub fn binary(&self) -> &Path {
        &self.files[0]
    }
    fn lock(&self) -> io::Result<File> {
        profile::ensure_dir(&self.folder)?;
        let lock = File::options()
            .create(true)
            .truncate(false)
            .write(true)
            .open(self.folder.parent().unwrap().join(".install.lock"))?;
        lock.try_lock()
            .map_err(|_| io::Error::other("Установка уже выполняется."))?;
        self.recover()?;
        Ok(lock)
    }
    fn backup(&self) -> PathBuf {
        self.folder.join(".rollback")
    }
    fn recover(&self) -> io::Result<()> {
        let journal = self.backup();
        if !journal.exists() {
            return Ok(());
        }
        let map = profile::read_bounded(&journal.join("index"), 5)?;
        if map.len() != 5 || map.iter().any(|b| *b > 2) {
            return Err(io::Error::other(BAD));
        }
        for (i, (path, action)) in self.files.iter().zip(map).enumerate() {
            if action == 1 {
                replace(&journal.join(i.to_string()), path, i == 0)?;
            } else if action == 2 {
                profile::remove(path)?;
            }
        }
        self.commit()
    }
    fn begin(&self, auto: bool) -> io::Result<()> {
        let staging = tempfile::tempdir_in(&self.folder)?;
        let mut map = [0; 5];
        for (i, path) in self.files.iter().enumerate() {
            if i == 4 && !auto {
                continue;
            }
            if path.exists() {
                replace(path, &staging.path().join(i.to_string()), i == 0)?;
                map[i] = 1;
            } else {
                map[i] = 2;
            }
        }
        profile::atomic(&staging.path().join("index"), &map)?;
        fs::rename(staging.path(), self.backup())?;
        File::open(&self.folder)?.sync_all()
    }
    fn commit(&self) -> io::Result<()> {
        let trash = tempfile::tempdir_in(&self.folder)?;
        fs::rename(self.backup(), trash.path().join("old"))?;
        File::open(&self.folder)?.sync_all()?;
        Ok(())
    }
    fn check(&self) -> io::Result<bool> {
        if self.files[..4]
            .iter()
            .all(|p| p.symlink_metadata().is_err())
        {
            return Ok(false);
        }
        let receipt: Receipt =
            serde_json::from_slice(&profile::read_bounded(&self.files[3], 4096)?)
                .map_err(|_| io::Error::other(BAD))?;
        if receipt.schema != 1 {
            return Err(io::Error::other(BAD));
        }
        for (path, hash) in self.files.iter().zip(&receipt.files) {
            if path.exists() && checksum(path)? != *hash {
                return Err(io::Error::other(BAD));
            }
        }
        Ok(true)
    }
    fn auto_points_to(&self, path: &Path) -> bool {
        profile::read_bounded(&self.files[4], 8192)
            .is_ok_and(|file| profile::matches_autostart(&file, path))
    }
    pub fn install(&self, source: &Path) -> io::Result<()> {
        self.apply(source, None)
    }
    fn apply(&self, source: &Path, fail_at: Option<usize>) -> io::Result<()> {
        let _lock = self.lock()?;
        self.check()?;
        let auto = (source != self.binary() && self.auto_points_to(source))
            || self.auto_points_to(&self.previous_binary);
        let exec = profile::desktop_exec(self.binary())?;
        let name = if self.lite { "Atleyra Lite" } else { "Atleyra" };
        let icon = self.files[1]
            .to_str()
            .filter(|s| !s.chars().any(char::is_control))
            .ok_or(io::ErrorKind::InvalidInput)?
            .replace('\\', "\\\\");
        let desktop = format!(
            "{}Type=Application\nName={name}\nExec={exec}\nIcon={icon}\nTerminal=false\nCategories=Utility;\nStartupWMClass=Atleyra\n",
            profile::HEADER
        );
        self.begin(auto)?;
        let result = (|| -> io::Result<()> {
            replace(source, self.binary(), true)?;
            if fail_at == Some(1) {
                return Err(io::Error::other("Сбой записи"));
            }
            profile::atomic(&self.files[1], include_bytes!("aylbi.svg"))?;
            profile::atomic(&self.files[2], desktop.as_bytes())?;
            if auto {
                profile::atomic(&self.files[4], &profile::autostart_file(self.binary())?)?;
            }
            let receipt = Receipt {
                schema: 1,
                files: [
                    checksum(self.binary())?,
                    checksum(&self.files[1])?,
                    checksum(&self.files[2])?,
                ],
            };
            profile::atomic(&self.files[3], &serde_json::to_vec(&receipt)?)?;
            if fail_at == Some(4) {
                return Err(io::Error::other("Сбой ярлыка"));
            }
            self.check()?;
            self.commit()
        })();
        if result.is_err() {
            self.recover()?;
        }
        result
    }
    pub fn uninstall(&self) -> io::Result<()> {
        let _lock = self.lock()?;
        if !self.check()? {
            return Ok(());
        }
        let auto = self.auto_points_to(self.binary());
        self.begin(auto)?;
        let result = (|| -> io::Result<()> {
            for path in self.files.iter().take(if auto { 5 } else { 4 }) {
                profile::remove(path)?;
            }
            self.commit()
        })();
        if result.is_err() {
            self.recover()?;
        } else {
            let _ = fs::remove_dir(&self.folder);
        }
        result
    }
}
fn checksum(path: &Path) -> io::Result<String> {
    use ring::digest;
    let meta = path.symlink_metadata()?;
    if !meta.is_file() || meta.len() > MAX {
        return Err(io::Error::other(BAD));
    }
    let mut file = File::open(path)?;
    let mut context = digest::Context::new(&digest::SHA256);
    let mut buffer = vec![0; 128 * 1024];
    loop {
        let n = file.read(&mut buffer)?;
        if n == 0 {
            break;
        }
        context.update(&buffer[..n]);
    }
    Ok(transfer::hex(context.finish().as_ref()))
}
pub(crate) fn replace(source: &Path, dest: &Path, executable: bool) -> io::Result<()> {
    let meta = source.symlink_metadata()?;
    if !meta.is_file() || meta.len() > MAX {
        return Err(io::Error::other(BAD));
    }
    let dir = dest.parent().ok_or(io::ErrorKind::InvalidInput)?;
    profile::ensure_dir(dir)?;
    let mut temp = tempfile::NamedTempFile::new_in(dir)?;
    let mut input = File::open(source)?.take(MAX + 1);
    if io::copy(&mut input, &mut temp)? != meta.len() {
        return Err(io::Error::other(BAD));
    }
    temp.flush()?;
    if executable {
        temp.as_file()
            .set_permissions(fs::Permissions::from_mode(0o700))?;
    }
    temp.as_file().sync_all()?;
    temp.persist(dest)?;
    File::open(dir)?.sync_all()
}
#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn migrate_only_the_same_edition_and_exact_autostart() {
        let folder = tempfile::tempdir().unwrap();
        let paths = Paths::at(folder.path(), folder.path(), folder.path());
        let portable = folder.path().join("Atleyra");
        fs::write(&portable, b"example").unwrap();
        let app = Installer::new(&paths, false);
        let lite = Installer::new(&paths, true);
        let old = String::from_utf8(profile::autostart_file(&app.previous_binary).unwrap())
            .unwrap()
            .replace("Name=Atleyra", "Name=Orbit");
        profile::atomic(&paths.autostart, old.as_bytes()).unwrap();
        lite.install(&portable).unwrap();
        assert_eq!(fs::read_to_string(&paths.autostart).unwrap(), old);
        assert!(app.apply(&portable, Some(4)).is_err());
        assert_eq!(fs::read_to_string(&paths.autostart).unwrap(), old);
        app.install(&portable).unwrap();
        assert!(app.auto_points_to(app.binary()));
        let preview = fs::read_to_string(&paths.autostart)
            .unwrap()
            .replace("X-Orbit-", "X-Aylbit-");
        fs::write(&paths.autostart, &preview).unwrap();
        assert!(paths.auto() && app.auto_points_to(app.binary()));
        app.uninstall().unwrap();
        assert!(!paths.autostart.exists());
        let edited = format!("{old}# custom\n");
        fs::write(&paths.autostart, &edited).unwrap();
        app.install(&portable).unwrap();
        app.uninstall().unwrap();
        assert_eq!(fs::read_to_string(&paths.autostart).unwrap(), edited);
    }
    #[test]
    fn setup_rollback_reinstall_remove() {
        let folder = tempfile::tempdir().unwrap();
        let data = folder.path().join("Test % dir");
        let paths = Paths::at(folder.path(), folder.path(), &data);
        let app = Installer::new(&paths, false);
        let portable = folder.path().join("source");
        fs::write(&portable, b"demo1").unwrap();
        profile::atomic(
            &paths.autostart,
            &profile::autostart_file(&portable).unwrap(),
        )
        .unwrap();
        paths.save(&Default::default()).unwrap();
        app.install(&portable).unwrap();
        assert!(app.auto_points_to(app.binary()));
        assert!(fs::read_to_string(&app.files[2]).unwrap().contains("%%"));
        fs::write(&portable, b"demo2").unwrap();
        assert!(app.apply(&portable, Some(4)).is_err());
        assert_eq!(fs::read(app.binary()).unwrap(), b"demo1");
        app.begin(true).unwrap();
        fs::remove_file(app.binary()).unwrap();
        app.recover().unwrap();
        assert_eq!(fs::read(app.binary()).unwrap(), b"demo1");
        app.install(&portable).unwrap();
        assert_eq!(fs::read(app.binary()).unwrap(), b"demo2");
        app.uninstall().unwrap();
        assert!(!paths.autostart.exists() && !app.files[2].exists() && !app.binary().exists());
        assert!(paths.config.join("settings.json").exists());
        app.install(&portable).unwrap();
        fs::write(&app.files[2], "other").unwrap();
        assert!(app.uninstall().is_err() && app.install(&portable).is_err());
        assert_eq!(fs::read_to_string(&app.files[2]).unwrap(), "other");
    }
}
