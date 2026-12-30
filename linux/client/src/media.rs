//! MPRIS over the user's session bus. No URL is opened, no audio is read.
//! Commands never start an application and are bound to a live unique owner.
use crate::system::{Sound, Volume};
use atleyra_core::commands::MediaCommand;
use std::{
    collections::HashMap,
    io::Cursor,
    os::unix::fs::MetadataExt,
    sync::{Arc, mpsc},
    time::{Duration, Instant},
};
use zbus::{
    blocking::{Connection, Proxy, connection::Builder},
    zvariant::OwnedValue,
};
type Props = HashMap<String, OwnedValue>;
const PATH: &str = "/org/mpris/MediaPlayer2";
const PLAYER: &str = "org.mpris.MediaPlayer2.Player";
const PREFIX: &str = "org.mpris.MediaPlayer2.";

#[derive(Clone, Debug, PartialEq, Eq)]
pub struct Cover {
    pub width: u32,
    pub height: u32,
    pub data: Vec<u8>,
}
#[derive(Clone, Debug)]
pub struct Track {
    pub owner: String,
    pub service: String,
    pub title: String,
    pub artist: String,
    pub playing: bool,
    pub can_play: bool,
    pub can_pause: bool,
    pub next: bool,
    pub previous: bool,
    pub duration: i64,
    pub position: i64,
    measured: Instant,
    track_id: Option<zbus::zvariant::OwnedObjectPath>,
    pub can_seek: bool,
    pub art: Option<Arc<Cover>>,
    art_url: String,
}
impl Track {
    pub fn fraction(&self) -> f32 {
        if self.duration <= 0 {
            return 0.;
        }
        let elapsed = if self.playing {
            self.measured.elapsed().as_micros() as i64
        } else {
            0
        };
        (self.position.saturating_add(elapsed) as f32 / self.duration as f32).clamp(0., 1.)
    }
    pub fn method(&self, action: MediaCommand) -> Option<&'static str> {
        match action {
            MediaCommand::Next if self.next => Some("Next"),
            MediaCommand::Previous if self.previous => Some("Previous"),
            MediaCommand::Pause if self.can_pause => Some("Pause"),
            MediaCommand::Play if self.can_play => Some("Play"),
            MediaCommand::Toggle
                if if self.playing {
                    self.can_pause
                } else {
                    self.can_play
                } =>
            {
                Some("PlayPause")
            }
            _ => None,
        }
    }
    fn parse(name: String, owner: String, mut props: Props) -> Option<Self> {
        let state = String::try_from(props.remove("PlaybackStatus")?).ok()?;
        if !matches!(state.as_str(), "Playing" | "Paused") {
            return None;
        }
        let mut meta = Props::try_from(props.remove("Metadata")?).ok()?;
        let title = clean(String::try_from(meta.remove("xesam:title")?).ok()?);
        if title.is_empty() {
            return None;
        }
        let artist = clean(
            meta.remove("xesam:artist")
                .and_then(|v| Vec::<String>::try_from(v).ok())
                .unwrap_or_default()
                .into_iter()
                .take(6)
                .collect::<Vec<_>>()
                .join(", "),
        );
        let art_url = meta
            .remove("mpris:artUrl")
            .and_then(|v| String::try_from(v).ok())
            .filter(|s| s.len() <= 3_000_000)
            .unwrap_or_default();
        let duration = meta
            .remove("mpris:length")
            .and_then(|v| i64::try_from(v).ok())
            .unwrap_or_default()
            .max(0);
        let position = props
            .remove("Position")
            .and_then(|v| i64::try_from(v).ok())
            .unwrap_or_default()
            .max(0);
        let flag = |name: &str| {
            props
                .get(name)
                .and_then(|v| bool::try_from(v).ok())
                .unwrap_or(false)
        };
        let control = flag("CanControl");
        let track_id = meta
            .remove("mpris:trackid")
            .and_then(|v| zbus::zvariant::OwnedObjectPath::try_from(v).ok())
            .filter(|id| {
                !matches!(
                    id.as_str(),
                    "/org/mpris/MediaPlayer2/TrackList/NoTrack" | "/"
                )
            });
        let can_seek = control && flag("CanSeek") && track_id.is_some() && duration > 0;
        Some(Self {
            service: name,
            owner,
            title,
            artist,
            playing: state == "Playing",
            duration,
            position,
            measured: Instant::now(),
            track_id,
            can_seek,
            can_play: control && flag("CanPlay"),
            can_pause: control && flag("CanPause"),
            next: control && flag("CanGoNext"),
            previous: control && flag("CanGoPrevious"),
            art: None,
            art_url,
        })
    }
}
fn clean(text: String) -> String {
    text.chars()
        .filter(|c| !c.is_control() && !matches!(c,'\u{202a}'..='\u{202e}'|'\u{2066}'..='\u{2069}'))
        .take(240)
        .collect::<String>()
        .trim()
        .to_string()
}
fn cover(url: &str) -> Option<Cover> {
    use base64::Engine;
    let data = if url.starts_with("data:image/") {
        let (kind, encoded) = url.split_once(',')?;
        if !matches!(
            kind,
            "data:image/jpeg;base64" | "data:image/png;base64" | "data:image/webp;base64"
        ) {
            return None;
        }
        base64::engine::general_purpose::STANDARD
            .decode(encoded)
            .ok()?
    } else {
        let file = url::Url::parse(url).ok()?.to_file_path().ok()?;
        // Never follow arbitrary URLs or paths in player metadata. Only local
        // per-user caches and temporary artwork files are eligible.
        let path = file.canonicalize().ok()?;
        let cache = std::env::var_os("XDG_CACHE_HOME")
            .map(std::path::PathBuf::from)
            .or_else(|| {
                std::env::var_os("HOME").map(|h| std::path::PathBuf::from(h).join(".cache"))
            })?;
        if !path.starts_with(cache)
            && !path.starts_with("/tmp")
            && !std::env::var_os("XDG_RUNTIME_DIR").is_some_and(|p| path.starts_with(p))
        {
            return None;
        }
        let metadata = path.metadata().ok()?;
        if !metadata.is_file()
            || metadata.uid() != rustix::process::getuid().as_raw()
            || metadata.len() > 4_194_304
        {
            return None;
        }
        crate::profile::read_bounded(&path, 4_194_304).ok()?
    };
    let mut image = image::ImageReader::new(Cursor::new(data))
        .with_guessed_format()
        .ok()?;
    let mut limits = image::Limits::default();
    limits.max_image_width = Some(4096);
    limits.max_image_height = Some(4096);
    limits.max_alloc = Some(72 * 1024 * 1024);
    image.limits(limits);
    let art = image.decode().ok()?.thumbnail(320, 320).into_rgba8();
    Some(Cover {
        width: art.width(),
        height: art.height(),
        data: art.into_raw(),
    })
}
fn bus(c: &Connection) -> zbus::Result<Proxy<'_>> {
    Proxy::new(
        c,
        "org.freedesktop.DBus",
        "/org/freedesktop/DBus",
        "org.freedesktop.DBus",
    )
}
fn inspect(c: &Connection, name: &str) -> Option<Track> {
    if !name.starts_with(PREFIX) {
        return None;
    }
    let owner: String = bus(c).ok()?.call("GetNameOwner", &(name,)).ok()?;
    if !owner.starts_with(':') {
        return None;
    }
    let props = Proxy::new(c, owner.as_str(), PATH, "org.freedesktop.DBus.Properties")
        .ok()?
        .call("GetAll", &(PLAYER,))
        .ok()?;
    Track::parse(name.to_string(), owner, props)
}
fn snapshot(c: &Connection, last: Option<&Track>) -> Option<Track> {
    let mut names: Vec<String> = bus(c).ok()?.call("ListNames", &()).ok()?;
    names.retain(|n| n.starts_with(PREFIX));
    names.sort_by_key(|name| last.is_none_or(|t| t.service != *name));
    let mut selected = None;
    for name in names.iter().take(10) {
        if let Some(t) = inspect(c, name) {
            if t.playing {
                selected = Some(t);
                break;
            }
            if selected.is_none() {
                selected = Some(t);
            }
        }
    }
    let mut t = selected?;
    t.art = if let Some(prev) = last
        && prev.owner == t.owner
        && prev.art_url == t.art_url
        && prev.title == t.title
    {
        prev.art.clone()
    } else {
        cover(&t.art_url).map(Arc::new)
    };
    Some(t)
}
fn perform(c: &Connection, old: &Track, cmd: MediaCommand) -> Option<()> {
    let t = inspect(c, &old.service)?;
    if !same_track(&t, old) {
        return None;
    }
    let method = t.method(cmd)?;
    Proxy::new(c, t.owner.as_str(), PATH, PLAYER)
        .ok()?
        .call(method, &())
        .ok()
}
fn same_track(t: &Track, old: &Track) -> bool {
    t.owner == old.owner
        && t.title == old.title
        && t.artist == old.artist
        && t.track_id == old.track_id
}
fn seek(c: &Connection, old: &Track, percent: u16) -> Option<()> {
    let t = inspect(c, &old.service)?;
    if !same_track(&t, old) || !old.can_seek || !t.can_seek || percent > 10_000 {
        return None;
    }
    let position = (i128::from(t.duration) * i128::from(percent) / 10_000) as i64;
    Proxy::new(c, t.owner.as_str(), PATH, PLAYER)
        .ok()?
        .call("SetPosition", &(t.track_id?, position))
        .ok()
}
#[derive(Debug)]
pub enum Request {
    Poll,
    Media(Track, MediaCommand),
    Seek(Track, u16),
    ReadOutput,
    Sound(Volume),
}
#[derive(Debug)]
pub enum Event {
    Track(Option<Track>),
    Failed,
    Sound(Option<Sound>, bool),
}

pub struct Bridge {
    send: mpsc::SyncSender<Request>,
    pub recv: mpsc::Receiver<Event>,
}
impl Bridge {
    pub fn start() -> Self {
        let (send, requests) = mpsc::sync_channel::<Request>(12);
        let (results, recv) = mpsc::channel();
        std::thread::spawn(move || {
            let mut last = None;
            let mut connection = None;
            while let Ok(req) = requests.recv() {
                let event = match req {
                    Request::ReadOutput => Event::Sound(Sound::read(), false),
                    Request::Sound(action) => Event::Sound(Sound::change(action), true),
                    Request::Poll | Request::Media(_, _) | Request::Seek(_, _) => {
                        if connection.is_none() {
                            connection = Builder::session()
                                .and_then(|b| b.method_timeout(Duration::from_secs(2)).build())
                                .ok();
                        }
                        let done = match req {
                            Request::Media(t, cmd) => {
                                connection.as_ref().and_then(|c| perform(c, &t, cmd))
                            }
                            Request::Seek(t, percent) => {
                                connection.as_ref().and_then(|c| seek(c, &t, percent))
                            }
                            _ => Some(()),
                        };
                        if done.is_none() {
                            let _ = results.send(Event::Failed);
                        }
                        last = connection.as_ref().and_then(|c| snapshot(c, last.as_ref()));
                        Event::Track(last.clone())
                    }
                };
                if results.send(event).is_err() {
                    break;
                }
            }
        });
        Self { send, recv }
    }
    pub fn request(&self, req: Request) -> bool {
        self.send.try_send(req).is_ok()
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use zbus::zvariant::Str;
    fn string(s: &'static str) -> OwnedValue {
        OwnedValue::from(Str::from(s))
    }
    #[test]
    fn stopped_and_unsupported() {
        let mut meta = Props::new();
        meta.insert("xesam:title".into(), string("Demo\n"));
        let mut props = Props::new();
        props.insert("PlaybackStatus".into(), string("Playing"));
        props.insert("CanControl".into(), true.into());
        props.insert("CanGoNext".into(), true.into());
        props.insert("Metadata".into(), meta.into());
        let t = Track::parse("lab".into(), ":1.5".into(), props).unwrap();
        assert_eq!(t.title, "Demo");
        assert!(t.method(MediaCommand::Previous).is_none());
        assert_eq!(t.method(MediaCommand::Next), Some("Next"));
        assert!(Track::parse("lab".into(), ":1.5".into(), Props::new()).is_none());
    }
    #[test]
    fn remote_and_non_art_metadata_are_ignored() {
        assert!(cover("https://example.test/cover").is_none());
        assert!(cover("data:text/plain;base64,QQ==").is_none());
        assert!(cover("file:///nonexistent").is_none());
    }
}
