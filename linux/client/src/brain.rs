//! Single local inference worker. No proxy, redirects, tools, global endpoints
//! or implicit network fallback. Stale generations are discarded on Stop.
use crate::{
    catalog::{self, OLLAMA},
    runtime,
    system::Hardware,
    transfer::{Cancel, Result, STOP, hex},
};
use atleyra_core::{dialogue::Line, stream::Stream};
use reqwest::{Client, Response};
use ring::rand::{SecureRandom, SystemRandom};
use serde_json::{Value, json};
use std::{
    net::{Ipv4Addr, TcpListener},
    os::unix::process::CommandExt,
    path::{Path, PathBuf},
    process::{Child, Command, Stdio},
    sync::mpsc,
    time::{Duration, Instant},
};
use tempfile::TempDir;
const FAILED: &str =
    "Нет ответа локальной модели. Попробуй короткий запрос или выбери другую модель.";
const UNAVAILABLE: &str =
    "Не удалось запустить llama.cpp. Проверь файлы модели и свободную память.";
const OLLAMA_OFF: &str =
    "В запущенной Ollama нужна локальная модель qwen3.5:4b. Можно вернуться к Aylbi Mini.";

pub fn kill_on_exit(program: &mut Command) {
    // SAFETY: this pre-exec callback uses only prctl(2), no allocation or locks.
    unsafe {
        program.pre_exec(|| {
            rustix::process::set_parent_process_death_signal(Some(rustix::process::Signal::KILL))?;
            Ok(())
        });
    }
}
struct Server {
    child: Child,
    _folder: TempDir,
    token: String,
    port: u16,
    key: String,
}
impl Drop for Server {
    fn drop(&mut self) {
        let _ = self.child.kill();
        let _ = self.child.wait();
    }
}
impl Server {
    fn launch(root: &Path, job: &Job) -> Result<Self> {
        let model = catalog::find(&job.key).ok_or("Выбери модель в каталоге.")?;
        let gpu = job.machine.gpu_fits(model.need());
        if !gpu && !job.machine.cpu_fits(model.need()) {
            return Err("Для этой модели мало памяти.");
        }
        let model_path = model.check(root, &job.cancel)?;
        let folder = runtime::llama(root, gpu, &job.cancel)?;
        Self::spawn(job, model_path, folder, gpu)
    }

    fn spawn(job: &Job, model_path: PathBuf, folder: TempDir, gpu: bool) -> Result<Self> {
        let mut secret = [0; 32];
        SystemRandom::new()
            .fill(&mut secret)
            .map_err(|_| UNAVAILABLE)?;
        let token = hex(&secret);
        let port = TcpListener::bind((Ipv4Addr::LOCALHOST, 0))
            .and_then(|l| l.local_addr())
            .map_err(|_| UNAVAILABLE)?
            .port();
        let mut program = Command::new(folder.path().join("llama-server"));
        program
            .current_dir(folder.path())
            .env_clear()
            .env("HOME", folder.path())
            .env("PATH", "/usr/bin:/bin")
            .env("LD_LIBRARY_PATH", folder.path())
            .env("LLAMA_API_KEY", &token)
            .stdin(Stdio::null())
            .stdout(Stdio::null())
            .stderr(Stdio::null())
            .arg("--model")
            .arg(model_path)
            .args(["--alias", "atleyra", "--host", "127.0.0.1", "--port"])
            .arg(port.to_string())
            .args(["--ctx-size", "4096", "--parallel", "1", "--threads"])
            .arg((job.machine.threads / 2).clamp(1, 8).to_string())
            .args([
                "--no-agent",
                "--no-webui",
                "--offline",
                "--no-mmproj",
                "--no-cache-prompt",
                "--no-slots",
                "--no-warmup",
                "--log-disable",
                "--reasoning",
                "off",
            ]);
        if gpu {
            program.args(["--gpu-layers", "99"]);
        } else {
            program.args(["--device", "none", "--gpu-layers", "0"]);
        }
        kill_on_exit(&mut program);
        job.cancel.check()?;
        let child = program.spawn().map_err(|_| UNAVAILABLE)?;
        Ok(Self {
            child,
            _folder: folder,
            token,
            port,
            key: job.key.clone(),
        })
    }
    fn running(&mut self) -> bool {
        matches!(self.child.try_wait(), Ok(None))
    }
    async fn ready(&mut self, http: &Client) -> Result<()> {
        let now = Instant::now();
        let url = format!("http://127.0.0.1:{}/health", self.port);
        while self.running() && now.elapsed() < Duration::from_secs(180) {
            if http
                .get(&url)
                .timeout(Duration::from_secs(2))
                .bearer_auth(&self.token)
                .send()
                .await
                .is_ok_and(|r| r.status().is_success())
                && self.running()
            {
                return Ok(());
            }
            tokio::time::sleep(Duration::from_millis(200)).await;
        }
        Err(UNAVAILABLE)
    }
}
fn local_client() -> Result<Client> {
    Client::builder()
        .no_proxy()
        .redirect(reqwest::redirect::Policy::none())
        .connect_timeout(Duration::from_secs(2))
        .timeout(Duration::from_secs(360))
        .build()
        .map_err(|_| FAILED)
}
async fn limited(mut r: Response, max: usize) -> Result<Value> {
    if !r.status().is_success() {
        return Err(FAILED);
    }
    let mut bytes = Vec::new();
    while let Some(chunk) = r.chunk().await.map_err(|_| FAILED)? {
        if bytes.len() + chunk.len() > max {
            return Err(FAILED);
        }
        bytes.extend_from_slice(&chunk);
    }
    serde_json::from_slice(&bytes).map_err(|_| FAILED)
}
const OLLAMA_MODEL: &str = "qwen3.5:4b";

// A local API endpoint can expose remote models. Verify this exact tag on
// every request, before sending chat history or the accessibility snapshot.
fn local_ollama_tag(tags: &Value) -> bool {
    let Some(models) = tags.get("models").and_then(Value::as_array) else {
        return false;
    };
    let mut matching = models
        .iter()
        .filter(|m| m["name"] == OLLAMA_MODEL || m["model"] == OLLAMA_MODEL);
    let Some(tag) = matching.next() else {
        return false;
    };
    matching.next().is_none()
        && ["name", "model"]
            .iter()
            .all(|k| tag.get(*k).is_none_or(|v| v == OLLAMA_MODEL))
        && ["remote_host", "remote_model"]
            .iter()
            .all(|k| tag.get(*k).is_none_or(|v| v == ""))
}

async fn ollama(client: &Client, port: u16) -> Result<()> {
    let response = client
        .get(format!("http://127.0.0.1:{port}/api/tags"))
        .timeout(Duration::from_secs(3))
        .send()
        .await
        .map_err(|_| OLLAMA_OFF)?;
    let tags = limited(response, 524288).await.map_err(|_| OLLAMA_OFF)?;
    if local_ollama_tag(&tags) {
        Ok(())
    } else {
        Err(OLLAMA_OFF)
    }
}
pub fn ollama_ready() -> Result<()> {
    tokio::runtime::Builder::new_current_thread()
        .enable_all()
        .build()
        .map_err(|_| OLLAMA_OFF)?
        .block_on(async { ollama(&local_client()?, 11434).await })
}
#[derive(Clone, Debug)]
pub enum Mode {
    Chat,
    Plan(Value),
}
struct Job {
    id: u64,
    key: String,
    messages: Vec<Line>,
    machine: Hardware,
    mode: Mode,
    cancel: Cancel,
}
enum Work {
    Answer(Job),
    Unload,
}
#[derive(Debug)]
pub enum Progress {
    Status(&'static str),
    Partial(String),
    End(Result<String>),
}

fn body(messages: &[Line], ollama: bool, mode: &Mode) -> Value {
    let chat = matches!(mode, Mode::Chat);
    let temp = if chat { 0.65 } else { 0. };
    let count = if chat { 960 } else { 384 };
    let mut value = if ollama {
        json!({"model":OLLAMA_MODEL,"messages":messages,"think":false,"stream":chat,"options":{"temperature":temp,"num_ctx":4096,"num_predict":count},"keep_alive":"2m"})
    } else {
        json!({"model":"atleyra","messages":messages,"chat_template_kwargs":{"enable_thinking":false},"temperature":temp,"max_tokens":count,"stream":chat})
    };
    if let Mode::Plan(schema) = mode {
        if ollama {
            value["format"] = schema.clone();
        } else {
            value["response_format"] = json!({"type":"json_schema","json_schema":{"name":"atleyra","strict":true,"schema":schema}});
        }
    }
    value
}
async fn query(
    http: &Client,
    port: u16,
    token: Option<&str>,
    job: &Job,
    notify: impl Fn(Progress),
) -> Result<String> {
    let ollama = token.is_none();
    let route = if ollama {
        "api/chat"
    } else {
        "v1/chat/completions"
    };
    let url = format!("http://127.0.0.1:{port}/{route}");
    let payload = body(&job.messages, ollama, &job.mode);
    let mut req = http.post(url).json(&payload);
    if let Some(key) = token {
        req = req.bearer_auth(key);
    }
    job.cancel.check()?;
    let mut response = req.send().await.map_err(|_| FAILED)?;
    if !response.status().is_success() {
        return Err(FAILED);
    }
    if matches!(job.mode, Mode::Plan(_)) {
        let response = limited(response, 65536).await?;
        let message = if ollama {
            &response["message"]
        } else {
            &response["choices"][0]["message"]
        };
        return message["content"]
            .as_str()
            .filter(|s| s.len() <= 8192)
            .map(str::to_string)
            .ok_or(FAILED);
    }
    let mut stream = Stream::default();
    let mut time = Instant::now();
    while let Some(chunk) = response.chunk().await.map_err(|_| FAILED)? {
        job.cancel.check()?;
        stream.chunk(&chunk, ollama)?;
        if stream.done {
            break;
        }
        if !stream.text.is_empty() && time.elapsed() > Duration::from_millis(85) {
            notify(Progress::Partial(stream.text.clone()));
            time = Instant::now();
        }
    }
    stream.finish(ollama)
}
async fn answer(
    server: &mut Option<Server>,
    root: &Path,
    job: &Job,
    notify: impl Fn(Progress),
) -> Result<String> {
    let http = local_client()?;
    job.cancel.check()?;
    let (port, key) = if job.key == OLLAMA {
        server.take();
        ollama(&http, 11434).await?;
        (11434, None)
    } else {
        if server
            .as_mut()
            .is_none_or(|s| s.key != job.key || !s.running())
        {
            server.take();
            notify(Progress::Status("Проверяю файлы модели…"));
            *server = Some(Server::launch(root, job)?);
            notify(Progress::Status("Запускаю llama.cpp…"));
            server.as_mut().ok_or(UNAVAILABLE)?.ready(&http).await?;
        }
        let s = server.as_ref().ok_or(UNAVAILABLE)?;
        (s.port, Some(s.token.as_str()))
    };
    job.cancel.check()?;
    notify(Progress::Status("Думаю на этом ПК…"));
    query(&http, port, key, job, notify).await
}
async fn cancelled(token: &Cancel) {
    while !token.stopped() {
        tokio::time::sleep(Duration::from_millis(50)).await;
    }
}

pub struct Brain {
    send: mpsc::Sender<Work>,
    recv: mpsc::Receiver<(u64, Progress)>,
    running: Option<Cancel>,
    id: u64,
    worker: Option<std::thread::JoinHandle<()>>,
}
impl Brain {
    pub fn new(root: PathBuf) -> Self {
        let (send, requests) = mpsc::channel::<Work>();
        let (progress, recv) = mpsc::channel();
        let worker = std::thread::spawn(move || {
            let mut server = None;
            loop {
                let request = match requests.recv_timeout(Duration::from_secs(120)) {
                    Ok(job) => job,
                    Err(mpsc::RecvTimeoutError::Disconnected) => break,
                    Err(mpsc::RecvTimeoutError::Timeout) => {
                        server.take();
                        continue;
                    }
                };
                let Work::Answer(job) = request else {
                    server.take();
                    continue;
                };
                if job.cancel.stopped() {
                    continue;
                }
                let notify = |message| {
                    let _ = progress.send((job.id, message));
                };
                let Ok(runtime) = tokio::runtime::Builder::new_current_thread()
                    .enable_all()
                    .build()
                else {
                    notify(Progress::End(Err(FAILED)));
                    continue;
                };
                let result = runtime.block_on(async {
                    tokio::select! {
                        result=answer(&mut server,&root,&job,notify)=>result,
                        _=cancelled(&job.cancel)=>Err(STOP),
                    }
                });
                if result.is_err() || job.cancel.stopped() {
                    server.take();
                }
                notify(Progress::End(result));
            }
        });
        Self {
            send,
            recv,
            running: None,
            id: 0,
            worker: Some(worker),
        }
    }
    pub fn busy(&self) -> bool {
        self.running.is_some()
    }
    pub fn start(
        &mut self,
        key: &str,
        messages: Vec<Line>,
        machine: Hardware,
        mode: Mode,
    ) -> Result<()> {
        if self.busy() {
            return Err("Дождись ответа или нажми «Стоп».");
        }
        if messages.is_empty() || !catalog::neural(key) {
            return Err("Выбери локальную модель.");
        }
        self.id += 1;
        let cancel = Cancel::default();
        self.send
            .send(Work::Answer(Job {
                id: self.id,
                key: key.to_string(),
                messages,
                machine,
                mode,
                cancel: cancel.clone(),
            }))
            .map_err(|_| FAILED)?;
        self.running = Some(cancel);
        Ok(())
    }
    pub fn poll(&mut self) -> Option<Progress> {
        while let Ok((id, event)) = self.recv.try_recv() {
            if self.running.is_none() || id != self.id {
                continue;
            }
            if matches!(event, Progress::End(_)) {
                self.running = None;
            }
            return Some(event);
        }
        if self.busy() && self.worker.as_ref().is_none_or(|w| w.is_finished()) {
            self.running = None;
            return Some(Progress::End(Err(FAILED)));
        }
        None
    }
    pub fn stop(&mut self) {
        if let Some(cancel) = self.running.take() {
            cancel.stop();
        }
        self.id += 1;
        let _ = self.send.send(Work::Unload);
    }
}
impl Drop for Brain {
    fn drop(&mut self) {
        self.stop();
        self.send = mpsc::channel().0;
        if let Some(worker) = self.worker.take() {
            let _ = worker.join();
        }
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use std::io::{BufRead, BufReader, Read, Write};
    fn job() -> Job {
        Job {
            id: 1,
            key: OLLAMA.into(),
            messages: vec![
                Line::new("system", "demo"),
                Line::new("user", "текущий вопрос"),
            ],
            machine: Hardware::default(),
            mode: Mode::Chat,
            cancel: Cancel::default(),
        }
    }
    #[test]
    #[ignore = "private network namespace, Python and verified CPU runtime. See tests/engines.sh"]
    fn llama_protocol() {
        let parent_net = std::env::var("ORBIT_PARENT_NET").unwrap();
        assert_ne!(
            std::fs::read_link("/proc/self/ns/net").unwrap(),
            Path::new(&parent_net)
        );
        let dir = PathBuf::from(std::env::var_os("ORBIT_ENGINE_FIXTURES").unwrap());
        let mut job = job();
        job.key = "fixture".into();
        let folder = runtime::llama(&dir, false, &job.cancel).unwrap();
        let model = folder.path().join("test.gguf");
        let generator = Path::new(env!("CARGO_MANIFEST_DIR")).join("../tests/fixtures/model.py");
        assert!(
            Command::new("/usr/bin/python3")
                .arg(generator)
                .arg(&model)
                .status()
                .unwrap()
                .success()
        );
        let mut server = Server::spawn(&job, model.clone(), folder, false).unwrap();
        let runtime = tokio::runtime::Builder::new_current_thread()
            .enable_all()
            .build()
            .unwrap();
        runtime.block_on(async {
            let http = local_client().unwrap();
            tokio::time::timeout(Duration::from_secs(30), server.ready(&http))
                .await
                .unwrap()
                .unwrap();
            let mut active = Some(server);
            for question in ["текущий вопрос", "другой вопрос"] {
                job.messages[1] = Line::new("user", question);
                let result = answer(&mut active, &dir, &job, |_| {}).await;
                assert_eq!(result.as_deref(), Ok("x"));
            }
            job.cancel.stop();
            assert_eq!(answer(&mut active, &dir, &job, |_| {}).await, Err(STOP));
        });
        assert!(!model.exists());
    }
    #[test]
    fn require_local_tag_before_sending_prompts() {
        let local = json!({"name": OLLAMA_MODEL, "model": OLLAMA_MODEL});
        let cloud = json!({"name": OLLAMA_MODEL, "remote_host": "https://example.test"});
        let check = |models: Value| local_ollama_tag(&json!({"models": models}));
        assert!(check(json!([local])));
        assert!(check(json!([{"model": OLLAMA_MODEL, "remote_host": ""}])));
        assert!(!check(json!([])));
        assert!(!check(json!([cloud])));
        assert!(!check(json!([local, cloud])));
        assert!(!check(
            json!([{"name": OLLAMA_MODEL, "remote_model": "cloud"}])
        ));
        assert!(!check(json!([{"name": OLLAMA_MODEL, "remote_host": null}])));
        assert!(!check(json!([{"name": OLLAMA_MODEL, "model": "other"}])));
    }

    #[test]
    fn local_protocol_and_cancellation() {
        let runtime = tokio::runtime::Builder::new_current_thread()
            .enable_all()
            .build()
            .unwrap();
        let listener = TcpListener::bind((Ipv4Addr::LOCALHOST, 0)).unwrap();
        let port = listener.local_addr().unwrap().port();
        let fixture = std::thread::spawn(move || {
            for i in 0..3 {
                let (mut client, _) = listener.accept().unwrap();
                client
                    .set_read_timeout(Some(Duration::from_secs(3)))
                    .unwrap();
                let mut reader = BufReader::new(&client);
                let mut head = String::new();
                while !head.ends_with("\r\n\r\n") {
                    assert!(reader.read_line(&mut head).unwrap() > 0);
                }
                let len: usize = head
                    .lines()
                    .find_map(|s| {
                        s.to_lowercase()
                            .strip_prefix("content-length: ")?
                            .parse()
                            .ok()
                    })
                    .unwrap();
                let mut data = vec![0; len];
                reader.read_exact(&mut data).unwrap();
                assert_eq!(
                    String::from_utf8_lossy(&data)
                        .matches("текущий вопрос")
                        .count(),
                    1
                );
                match i {
                    0 => {
                        assert!(head.starts_with("POST /api/chat "));
                        let msg = "{\"message\":{\"content\":\"готово\"},\"done\":true}\n";
                        write!(client,"HTTP/1.1 200 OK\r\nContent-Length: {}\r\nConnection: close\r\n\r\n{msg}",msg.len()).unwrap();
                    }
                    1 => {
                        assert!(head.contains("Bearer example"));
                        write!(client,"HTTP/1.1 307 Temporary Redirect\r\nLocation: http://127.0.0.1:{port}/bad\r\nContent-Length: 0\r\nConnection: close\r\n\r\n").unwrap();
                    }
                    _ => {
                        assert!(!head.contains("/bad"));
                        assert_eq!(reader.read(&mut [0]).unwrap(), 0);
                    }
                }
            }
        });
        runtime.block_on(async {
            let c = local_client().unwrap();
            let j = job();
            assert_eq!(query(&c, port, None, &j, |_| {}).await.unwrap(), "готово");
            assert!(query(&c, port, Some("example"), &j, |_| {}).await.is_err());
            let token = j.cancel.clone();
            tokio::spawn(async move {
                tokio::time::sleep(Duration::from_millis(150)).await;
                token.stop();
            });
            tokio::select! {
                _=cancelled(&j.cancel)=>{},
                _=query(&c,port,None,&j,|_|{})=>panic!("Stop did not close the socket"),
            }
        });
        drop(runtime);
        fixture.join().unwrap();
    }
}
