//! Explicit dictation. A bounded PCM buffer goes from PulseAudio/PipeWire
//! straight to the verified offline recognizer. Never create an audio file.
use crate::{
    brain, runtime,
    transfer::{Cancel, Result, STOP},
};
use libloading::Library;
use std::{
    ffi::{CStr, CString, c_char, c_int, c_void},
    io::{ErrorKind, Read},
    os::unix::ffi::OsStrExt,
    path::{Path, PathBuf},
    process::{Child, Command, Stdio},
    sync::mpsc,
    time::{Duration, Instant},
};

const MICROPHONE: &str =
    "Нет доступа к микрофону. Проверь источник звука и разрешения. Можно писать вручную.";
const EMPTY: &str = "Не расслышал. Попробуй ещё раз или напиши.";
const ENGINE: &str = "Не удалось открыть Vosk. Проверь голосовой пакет.";
const RATE: usize = 16000;
pub const SECONDS: usize = 12;
const LIMIT: usize = RATE * 2 * SECONDS;

pub enum Event {
    Listening,
    Decoding,
    Done(Result<String>),
}
pub struct Session {
    pub recv: mpsc::Receiver<Event>,
    finish: Cancel,
    cancel: Cancel,
    worker: Option<std::thread::JoinHandle<()>>,
}
impl Session {
    pub fn start(dir: PathBuf) -> Self {
        let finish = Cancel::default();
        let cancel = Cancel::default();
        let (send, recv) = mpsc::channel();
        let (end, abort) = (finish.clone(), cancel.clone());
        let worker = std::thread::spawn(move || {
            let answer = run(&dir, &end, &abort, &send);
            let _ = send.send(Event::Done(answer));
        });
        Self {
            recv,
            finish,
            cancel,
            worker: Some(worker),
        }
    }
    pub fn finish(&self) {
        self.finish.stop();
    }
    pub fn abort(&self) {
        self.cancel.stop();
    }
}
impl Drop for Session {
    fn drop(&mut self) {
        self.abort();
        if let Some(worker) = self.worker.take() {
            let _ = worker.join();
        }
    }
}
struct Recorder(Child);
impl Drop for Recorder {
    fn drop(&mut self) {
        let _ = self.0.kill();
        let _ = self.0.wait();
    }
}
fn capture(finish: &Cancel, cancel: &Cancel, send: &mpsc::Sender<Event>) -> Result<Vec<u8>> {
    finish.check()?;
    cancel.check()?;
    let mut command = Command::new("/usr/bin/parec");
    command
        .args([
            "--raw",
            "--client-name=Atleyra",
            "--format=s16le",
            "--rate=16000",
            "--channels=1",
            "--latency-msec=70",
        ])
        .stdin(Stdio::null())
        .stderr(Stdio::null())
        .stdout(Stdio::piped());
    brain::kill_on_exit(&mut command);
    let mut audio = Vec::with_capacity(LIMIT);
    let begin = Instant::now();
    let mut recorder = Recorder(command.spawn().map_err(|_| MICROPHONE)?);
    let mut out = recorder.0.stdout.take().ok_or(MICROPHONE)?;
    rustix::fs::fcntl_setfl(&out, rustix::fs::OFlags::NONBLOCK).map_err(|_| MICROPHONE)?;
    send.send(Event::Listening).map_err(|_| STOP)?;
    let mut buf = [0; 8192];
    while audio.len() < LIMIT
        && begin.elapsed() < Duration::from_secs(SECONDS as u64)
        && !finish.stopped()
    {
        cancel.check()?;
        match out.read(&mut buf) {
            Ok(0) => return Err(MICROPHONE),
            Ok(n) => audio.extend_from_slice(&buf[..n.min(LIMIT - audio.len())]),
            Err(e) if e.kind() == ErrorKind::WouldBlock => {
                std::thread::sleep(Duration::from_millis(12))
            }
            Err(_) => return Err(MICROPHONE),
        }
    }
    drop(recorder);
    cancel.check()?;
    audio.truncate(audio.len() / 2 * 2);
    if audio.len() < RATE / 4 {
        return Err(EMPTY);
    }
    Ok(audio)
}
fn run(
    root: &Path,
    finish: &Cancel,
    cancel: &Cancel,
    send: &mpsc::Sender<Event>,
) -> Result<String> {
    let folder = runtime::speech(root, cancel)?;
    finish.check()?;
    cancel.check()?;
    let engine = Recognizer::new(folder.path())?;
    let mut audio = capture(finish, cancel, send)?;
    send.send(Event::Decoding).map_err(|_| STOP)?;
    let text = engine.transcribe(&audio, cancel);
    audio.fill(0);
    text
}

type Handle = *mut c_void;
type Release = unsafe extern "C" fn(Handle);
type Recognize = unsafe extern "C" fn(Handle, *const c_char, c_int) -> c_int;
type Output = unsafe extern "C" fn(Handle) -> *const c_char;
struct Recognizer {
    model: Handle,
    recognizer: Handle,
    free_model: Release,
    free_recognizer: Release,
    recognize: Recognize,
    result: Output,
    final_result: Output,
    _library: Library,
}
impl Recognizer {
    fn new(dir: &Path) -> Result<Self> {
        let path = CString::new(dir.join("model").as_os_str().as_bytes()).map_err(|_| ENGINE)?;
        // SAFETY: this library was extracted from the pinned 0.3.45 manylinux
        // wheel into this session's private directory. Signatures match vosk_api.h.
        // The library stays loaded until both handles have been released.
        unsafe {
            let library = Library::new(dir.join("libvosk.so")).map_err(|_| ENGINE)?;
            macro_rules! function {
                ($name:literal,$ty:ty) => {
                    *library.get::<$ty>($name).map_err(|_| ENGINE)?
                };
            }
            let set_log = function!(b"vosk_set_log_level", unsafe extern "C" fn(c_int));
            let load = function!(
                b"vosk_model_new",
                unsafe extern "C" fn(*const c_char) -> Handle
            );
            let create = function!(
                b"vosk_recognizer_new",
                unsafe extern "C" fn(Handle, f32) -> Handle
            );
            let free_model = function!(b"vosk_model_free", Release);
            let free_recognizer = function!(b"vosk_recognizer_free", Release);
            let recognize = function!(b"vosk_recognizer_accept_waveform", Recognize);
            let result = function!(b"vosk_recognizer_result", Output);
            let final_result = function!(b"vosk_recognizer_final_result", Output);
            set_log(-1);
            let model = load(path.as_ptr());
            if model.is_null() {
                return Err(ENGINE);
            }
            let recognizer = create(model, RATE as f32);
            if recognizer.is_null() {
                free_model(model);
                return Err(ENGINE);
            }
            Ok(Self {
                model,
                recognizer,
                free_model,
                free_recognizer,
                recognize,
                result,
                final_result,
                _library: library,
            })
        }
    }
    fn transcribe(&self, pcm: &[u8], cancel: &Cancel) -> Result<String> {
        let mut words = Vec::new();
        // SAFETY: the PCM slice lives for the call. Vosk owns and terminates
        // the result string. Copy its contents before the next recognizer call.
        unsafe {
            for chunk in pcm.chunks(8000) {
                cancel.check()?;
                match (self.recognize)(self.recognizer, chunk.as_ptr().cast(), chunk.len() as c_int)
                {
                    0 => continue,
                    1 => append(&mut words, (self.result)(self.recognizer))?,
                    _ => return Err(ENGINE),
                }
            }
            append(&mut words, (self.final_result)(self.recognizer))?;
        }
        cancel.check()?;
        if words.is_empty() {
            Err(EMPTY)
        } else {
            Ok(words.join(" "))
        }
    }
}
impl Drop for Recognizer {
    fn drop(&mut self) {
        // SAFETY: each handle was created successfully and is released once.
        unsafe {
            (self.free_recognizer)(self.recognizer);
            (self.free_model)(self.model);
        }
    }
}
unsafe fn append(words: &mut Vec<String>, ptr: *const c_char) -> Result<()> {
    if ptr.is_null() {
        return Err(EMPTY);
    }
    // SAFETY: the caller provides a live Vosk result or a test CString.
    let bytes = unsafe { CStr::from_ptr(ptr) }.to_bytes();
    let data: serde_json::Value = serde_json::from_slice(bytes).map_err(|_| EMPTY)?;
    if let Some(text) = data["text"]
        .as_str()
        .map(str::trim)
        .filter(|s| !s.is_empty())
    {
        words.push(
            text.chars()
                .filter(|c| !c.is_control())
                .take(2048)
                .collect(),
        );
    }
    Ok(())
}
#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    #[ignore = "only via tests/voice.sh with a private PulseAudio null sink"]
    fn silent_monitor() {
        let home = std::env::var("ORBIT_TEST_HOME").unwrap();
        assert_eq!(std::env::var("HOME").unwrap(), home);
        assert_eq!(
            std::env::var("PULSE_SERVER").unwrap(),
            format!("unix:{home}/no-audio")
        );
        assert_eq!(
            std::env::var("PULSE_SOURCE").as_deref(),
            Ok("silent.monitor")
        );
        for abort in [false, true] {
            let finish = Cancel::default();
            let cancel = Cancel::default();
            let stop = if abort {
                cancel.clone()
            } else {
                finish.clone()
            };
            let (send, receive) = mpsc::channel();
            let worker = std::thread::spawn(move || capture(&finish, &cancel, &send));
            assert!(matches!(
                receive.recv_timeout(Duration::from_secs(3)),
                Ok(Event::Listening)
            ));
            // A new PulseAudio null sink primes for up to two seconds.
            std::thread::sleep(Duration::from_millis(if abort { 100 } else { 3200 }));
            let start = Instant::now();
            stop.stop();
            let result = worker.join().unwrap();
            assert!(start.elapsed() < Duration::from_secs(2));
            if abort {
                assert_eq!(result.unwrap_err(), STOP);
            } else {
                let samples = result.unwrap();
                assert!((RATE / 4..LIMIT).contains(&samples.len()));
                assert_eq!(samples.len() % 2, 0);
                assert!(samples.iter().all(|&b| b == 0));
            }
        }
    }

    #[test]
    fn stop_before_record_and_text_only() {
        let end = Cancel::default();
        end.stop();
        assert_eq!(
            capture(&end, &Cancel::default(), &mpsc::channel().0),
            Err(STOP)
        );
        assert_eq!(LIMIT, 384000);
        let mut parts = vec![];
        let demo = CString::new(r#"{"text":"  тестовая фраза  "}"#).unwrap();
        unsafe {
            append(&mut parts, demo.as_ptr()).unwrap();
        }
        assert_eq!(parts, ["тестовая фраза"]);
    }
}
