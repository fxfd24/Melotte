//! Timer and stopwatch share monotonic timestamps supplied by the host, in milliseconds.
#[derive(Clone, Debug, Default)]
pub struct Counter {
    length: u64,
    saved: u64,
    started: Option<u64>,
    pub finished: bool,
    last_lap: u64,
    laps: u32,
    pub lap: String,
}

pub fn format(ms: u64, round_up: bool) -> String {
    let seconds = if round_up {
        ms.div_ceil(1000)
    } else {
        ms / 1000
    };
    let mmss = format!("{:02}:{:02}", (seconds / 60) % 60, seconds % 60);
    if seconds >= 3600 {
        format!("{}:{mmss}", seconds / 3600)
    } else {
        mmss
    }
}
impl Counter {
    pub fn timer(minutes: u16) -> Self {
        Self {
            length: u64::from(minutes.clamp(1, 180)) * 60_000,
            ..Self::default()
        }
    }
    pub fn running(&self) -> bool {
        self.started.is_some()
    }
    pub fn active(&self) -> bool {
        self.running() || self.saved != 0 || self.finished
    }
    fn elapsed(&self, now: u64) -> u64 {
        self.saved
            .saturating_add(self.started.map_or(0, |t| now.saturating_sub(t)))
    }
    pub fn read(&self, now: u64) -> u64 {
        if self.length == 0 {
            self.elapsed(now)
        } else {
            self.length.saturating_sub(self.elapsed(now))
        }
    }
    pub fn text(&self, now: u64) -> String {
        let ms = self.read(now);
        if self.length == 0 {
            format!("{}.{:02}", format(ms, false), ms / 10 % 100)
        } else {
            format(ms, true)
        }
    }
    pub fn progress(&self, now: u64) -> f32 {
        if self.length == 0 {
            0.
        } else {
            self.read(now) as f32 / self.length as f32
        }
    }
    pub fn reset(&mut self) {
        *self = Self {
            length: self.length,
            ..Default::default()
        };
    }
    pub fn adjust(&mut self, minutes: u16) {
        self.length = Self::timer(minutes).length;
        if self.finished || (!self.running() && self.saved >= self.length) {
            self.reset();
        }
    }
    pub fn tick(&mut self, now: u64) -> bool {
        if self.running() && self.length > 0 && self.elapsed(now) >= self.length {
            self.finished = true;
            self.started = None;
            self.saved = self.length;
            true
        } else {
            false
        }
    }
    pub fn toggle(&mut self, now: u64) {
        if self.running() {
            if !self.tick(now) {
                self.saved = self.elapsed(now);
                self.started = None;
            }
        } else {
            if self.finished {
                self.reset();
            }
            self.started = Some(now);
        }
    }
    pub fn lap(&mut self, now: u64) {
        if self.running() && self.length == 0 {
            self.laps += 1;
            let elapsed = self.elapsed(now);
            let d = elapsed.saturating_sub(self.last_lap);
            self.lap = format!(
                "Круг {}    {}.{:02}",
                self.laps,
                format(d, false),
                d / 10 % 100
            );
            self.last_lap = elapsed;
        }
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn no_drift_and_no_second_alarm() {
        let mut c = Counter::timer(1);
        c.toggle(500);
        c.toggle(910);
        assert_eq!(c.read(32000), 59590);
        c.toggle(40000);
        assert_eq!(c.text(99589), "00:01");
        assert!(c.tick(100000));
        assert!(!c.tick(100001));
        c.toggle(120000);
        assert!(c.running());
        assert_eq!(c.text(120000), "01:00");
        c.adjust(1000);
        assert_eq!(c.text(120000), "3:00:00");
    }
    #[test]
    fn laps_exclude_pauses() {
        let mut w = Counter::default();
        w.toggle(100);
        w.lap(1600);
        w.toggle(2600);
        w.toggle(10600);
        w.lap(11600);
        assert_eq!(w.lap, "Круг 2    00:02.00");
        w.reset();
        assert!(!w.active());
    }
}
