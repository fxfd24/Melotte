//! Linux memory, CPU time and dedicated Vulkan heaps. No elevation.
use std::{fs, path::Path, process::Command};

pub const GIB: f64 = 1_073_741_824.;
pub fn bytes(n: u64) -> String {
    if n < 1 << 30 {
        format!("{} МБ", n.div_ceil(1 << 20))
    } else {
        gb(n as f64 / GIB)
    }
}
pub fn gb(value: f64) -> String {
    format!("{:.1} ГБ", value.max(0.))
        .replace(".0 ", " ")
        .replace('.', ",")
}
pub fn disk(path: &Path) -> Option<u64> {
    let p = path.ancestors().find(|p| p.exists())?;
    let info = rustix::fs::statvfs(p).ok()?;
    Some(info.f_bavail.saturating_mul(info.f_frsize))
}
#[derive(Clone, Copy, Debug, Eq, PartialEq)]
pub struct Battery {
    pub percent: u8,
    pub power: bool,
}
pub fn battery() -> Option<Battery> {
    let mut supplies = fs::read_dir("/sys/class/power_supply")
        .ok()?
        .flatten()
        .map(|e| e.path())
        .collect::<Vec<_>>();
    supplies.sort();
    supplies.into_iter().find_map(|p| {
        if fs::read_to_string(p.join("type")).ok()?.trim() != "Battery"
            || fs::read_to_string(p.join("scope")).is_ok_and(|v| v.trim() == "Device")
        {
            return None;
        }
        let percent = fs::read_to_string(p.join("capacity"))
            .ok()?
            .trim()
            .parse::<u8>()
            .ok()?;
        let power = matches!(
            fs::read_to_string(p.join("status")).ok()?.trim(),
            "Full" | "Charging" | "Not charging"
        );
        (percent <= 100).then_some(Battery { percent, power })
    })
}
fn ram(text: &str) -> (f64, f64) {
    let kib = |key: &str| {
        text.lines()
            .find_map(|s| {
                s.strip_prefix(key)?
                    .split_whitespace()
                    .next()?
                    .parse::<u64>()
                    .ok()
            })
            .unwrap_or_default() as f64
            / (1 << 20) as f64
    };
    let total = kib("MemTotal:");
    (total, kib("MemAvailable:").min(total))
}
fn memory() -> (f64, f64) {
    ram(&fs::read_to_string("/proc/meminfo").unwrap_or_default())
}
#[derive(Debug, Default, Clone, PartialEq)]
pub struct Hardware {
    pub ram: f64,
    pub free: f64,
    pub vram: f64,
    pub disk: u64,
    pub threads: usize,
    pub gpu: String,
    pub cpu: String,
}
impl Hardware {
    pub fn detect(path: &Path) -> Self {
        let threads = std::thread::available_parallelism().map_or(1, usize::from);
        let cpu = fs::read_to_string("/proc/cpuinfo")
            .ok()
            .and_then(|cpu| {
                cpu.lines()
                    .find(|s| s.starts_with("model name"))?
                    .split_once(':')
                    .map(|(_, n)| n.trim().to_string())
            })
            .unwrap_or_default();
        let mut h = Self {
            threads,
            cpu,
            ..Default::default()
        };
        h.refresh(path);
        h
    }
    pub fn adapters(&mut self) {
        if let Some((name, size)) = dedicated() {
            self.gpu = name;
            self.vram = if size >= 0.75 { size } else { 0. };
        }
    }
    pub fn refresh(&mut self, path: &Path) {
        (self.ram, self.free) = memory();
        self.disk = disk(path).unwrap_or_default();
    }
    pub fn small(&self) -> bool {
        self.threads <= 2 || (self.ram > 0. && self.ram < 6.)
    }
    pub fn gpu_fits(&self, need: f64) -> bool {
        self.vram * 0.91 >= need
    }
    pub fn cpu_fits(&self, need: f64) -> bool {
        self.ram - 2.5_f64.max(self.ram * 0.16) >= need
    }
    pub fn fit(&self, need: f64) -> &'static str {
        if self.gpu_fits(need) {
            "На видеокарте"
        } else if !self.cpu_fits(need) {
            "Мало памяти"
        } else if self.free < need + 0.5 {
            "Освободи ОЗУ"
        } else {
            "На процессоре"
        }
    }
}
fn dedicated() -> Option<(String, f64)> {
    use ash::{Entry, vk};
    // SAFETY: all handles are scoped to this probe, no device or queues created.
    unsafe {
        let entry = Entry::load().ok()?;
        let instance = entry
            .create_instance(&vk::InstanceCreateInfo::default(), None)
            .ok()?;
        let mut best = None;
        for device in instance.enumerate_physical_devices().unwrap_or_default() {
            let props = instance.get_physical_device_properties(device);
            if props.device_type != vk::PhysicalDeviceType::DISCRETE_GPU {
                continue;
            }
            let mem = instance.get_physical_device_memory_properties(device);
            let size = mem
                .memory_heaps_as_slice()
                .iter()
                .filter(|h| h.flags.contains(vk::MemoryHeapFlags::DEVICE_LOCAL))
                .map(|h| h.size)
                .max()
                .unwrap_or_default() as f64
                / GIB;
            if best.as_ref().is_none_or(|(_, n)| *n < size)
                && let Ok(name) = props.device_name_as_c_str()
            {
                best = Some((name.to_string_lossy().into_owned(), size));
            }
        }
        instance.destroy_instance(None);
        best
    }
}

#[derive(Default, Debug)]
pub struct Stats {
    previous: Option<(u64, u64)>,
    pub cpu: Option<u32>,
    pub memory: u32,
    pub ram: String,
    pub uptime: String,
}
impl Stats {
    fn sample(&mut self, line: &str) {
        let n: Vec<u64> = line
            .split_whitespace()
            .skip(1)
            .take(8)
            .filter_map(|s| s.parse().ok())
            .collect();
        if n.len() < 5 {
            return;
        }
        let total = n.iter().sum::<u64>();
        let idle = n[3] + n[4];
        if let Some((old, rest)) = self.previous
            && total > old
            && idle >= rest
        {
            self.cpu = Some(
                (100. * (1. - (idle - rest) as f64 / (total - old) as f64))
                    .round()
                    .clamp(0., 100.) as u32,
            );
        }
        self.previous = Some((total, idle));
    }
    pub fn refresh(&mut self) {
        let data = fs::read_to_string("/proc/stat").unwrap_or_default();
        self.sample(data.lines().next().unwrap_or_default());
        let (total, free) = memory();
        self.memory = if total > 0. {
            (100. * (1. - free / total)).round() as u32
        } else {
            0
        };
        self.ram = if total > 0. {
            let used = gb(total - free);
            format!("{} / {}", used.trim_end_matches(" ГБ"), gb(total))
        } else {
            "—".into()
        };
        if let Ok(data) = fs::read_to_string("/proc/uptime")
            && let Some(s) = data.split('.').next().and_then(|v| v.parse::<u64>().ok())
        {
            self.uptime = format!("{} ч {:02} мин", s / 3600, s / 60 % 60);
        }
    }
}

#[derive(Clone, Debug, Default, PartialEq, Eq)]
pub struct Sound {
    pub device: String,
    pub name: String,
    pub percent: u8,
    pub muted: bool,
}
fn pulse(args: &[&str]) -> Option<String> {
    // Use fixed executable/argv and an upper time bound for a dead Pulse server.
    let output = Command::new("/usr/bin/timeout")
        .args(["--kill-after=1", "3", "/usr/bin/pactl"])
        .args(args)
        .env("LC_ALL", "C")
        .output()
        .ok()?;
    if !output.status.success() || output.stdout.len() > 2_097_152 {
        return None;
    }
    Some(String::from_utf8_lossy(&output.stdout).trim().to_string())
}
impl Sound {
    fn parse(name: &str, value: &serde_json::Value) -> Option<Self> {
        if name.is_empty()
            || name.starts_with('-')
            || name.len() > 256
            || name.chars().any(|c| c.is_control() || c.is_whitespace())
        {
            return None;
        }
        let sink = value.as_array()?.iter().find(|v| v["name"] == name)?;
        let channels = sink["volume"].as_object()?;
        let raw = channels
            .values()
            .filter_map(|v| v.get("value")?.as_u64())
            .max()?;
        let percent = ((raw as f64 / 65536. * 100.).round() as u8).min(100);
        Some(Self {
            device: name.into(),
            name: sink["description"]
                .as_str()
                .unwrap_or("Выход звука")
                .chars()
                .filter(|c| !c.is_control())
                .take(96)
                .collect(),
            percent,
            muted: sink["mute"].as_bool()?,
        })
    }
    pub fn read() -> Option<Self> {
        let name = pulse(&["get-default-sink"])?;
        Self::parse(
            &name,
            &serde_json::from_str(&pulse(&["--format=json", "list", "sinks"])?).ok()?,
        )
    }
    pub fn change(cmd: Volume) -> Option<Self> {
        let mut s = Self::read()?;
        if let Volume::Mute(on) = cmd {
            pulse(&["set-sink-mute", &s.device, if on { "1" } else { "0" }])?;
            s.muted = on;
        } else {
            let value = match cmd {
                Volume::Set(p) => p.min(100),
                Volume::By(step) => (i16::from(s.percent) + i16::from(step)).clamp(0, 100) as u8,
                _ => return None,
            };
            pulse(&["set-sink-volume", &s.device, &format!("{value}%")])?;
            s.percent = value;
        }
        Some(s)
    }
}
#[derive(Clone, Copy, Debug)]
pub enum Volume {
    Set(u8),
    By(i8),
    Mute(bool),
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn resource_math() {
        assert_eq!(
            ram("MemTotal: 8388608 kB\nMemAvailable: 524288 kB"),
            (8., 0.5)
        );
        let mut s = Stats::default();
        s.sample("cpu 10 0 0 10 0 0 0 0 0");
        s.sample("cpu 11 0 0 12 1 0 0 0 0");
        assert_eq!(s.cpu, Some(25));
        let mut h = Hardware {
            ram: 8.,
            free: 3.,
            threads: 4,
            ..Default::default()
        };
        assert!(!h.small());
        assert_eq!(h.fit(6.), "Мало памяти");
        assert_eq!(h.fit(3.), "Освободи ОЗУ");
        h.vram = 8.;
        assert!(h.gpu_fits(6.));
        h.threads = 2;
        assert!(h.small());
    }
    #[test]
    fn named_output() {
        let value = serde_json::json!([{"name":"old"},{"name":"output","volume":{"r":{"value":32768}},"description":"Virtual","mute":true}]);
        let s = Sound::parse("output", &value).unwrap();
        assert_eq!(s.percent, 50);
        assert!(s.muted);
        assert!(Sound::parse("other", &value).is_none());
    }
}
