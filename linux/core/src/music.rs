//! Track transitions and intent for QuickMusic. Times use a monotonic ms clock.
use crate::settings::{Look, Music};

#[derive(Default, Debug)]
pub struct Quick {
    pub open: bool,
    pub playing: bool,
    pub paused: bool,
    entered: (i32, i32),
    intentional: bool,
    dwell: Option<u64>,
    leave: Option<u64>,
    title_until: u64,
    track: String,
}

impl Quick {
    pub fn session(&self) -> bool {
        self.playing || self.paused
    }
    pub fn update(
        &mut self,
        ready: bool,
        playing: bool,
        title: &str,
        artist: &str,
        prefs: &Music,
        now: u64,
    ) {
        self.playing = ready && playing;
        self.paused = ready && !playing && !title.is_empty();
        if !self.playing {
            self.title_until = 0;
        }
        if !ready {
            self.track.clear();
            self.exit();
            return;
        }
        let signature = format!("{title}\n{artist}");
        if self.playing && !title.is_empty() && self.track != signature {
            if prefs.show_track && prefs.look != Look::Line {
                self.title_until = now + prefs.intro_ms();
            }
            self.track = signature;
            self.cancel_hold();
        }
    }
    pub fn show_title(&self, prefs: &Music, now: u64) -> bool {
        prefs.look == Look::Line || now < self.title_until || (self.open && prefs.hover_title)
    }
    pub fn show_disc(&self, prefs: &Music) -> bool {
        (self.playing || self.paused && prefs.keep_paused) && prefs.look != Look::Normal
    }
    pub fn enter(&mut self, prefs: &Music, point: (i32, i32)) {
        self.leave = None;
        if self.open || !prefs.quick || !self.session() {
            return;
        }
        self.entered = point;
        self.intentional = false;
        self.open = true;
    }
    pub fn moved(&mut self, point: (i32, i32)) {
        if !self.open {
            return;
        }
        self.leave = None;
        let dx = i64::from(point.0) - i64::from(self.entered.0);
        let dy = i64::from(point.1) - i64::from(self.entered.1);
        self.intentional |= dx.saturating_mul(dx).saturating_add(dy.saturating_mul(dy)) >= 9;
    }
    pub fn can_click(&self) -> bool {
        self.open && self.session() && self.intentional
    }
    pub fn leave(&mut self, now: u64) {
        self.cancel_hold();
        self.leave = Some(now + 160);
    }
    pub fn exit(&mut self) {
        self.leave = None;
        self.open = false;
        self.intentional = false;
        self.cancel_hold();
    }
    pub fn cancel_hold(&mut self) {
        self.dwell = None;
    }
    pub fn hover(&mut self, prefs: &Music, now: u64, over_cover: bool, pressed: bool) -> f32 {
        if self.leave.is_some_and(|t| t <= now) || !prefs.quick || !self.session() {
            self.exit();
        }
        let duration = prefs.hold_ms();
        if duration == 0 || !self.can_click() || !over_cover || pressed || self.leave.is_some() {
            self.cancel_hold();
            return 0.;
        }
        let start = *self.dwell.get_or_insert(now);
        let progress = now.saturating_sub(start) as f32 / duration as f32;
        if progress >= 1. {
            self.exit();
        }
        progress.min(1.)
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn music_hover() {
        let mut q = Quick::default();
        let p = Music::default();
        q.update(true, true, "Demo", "A", &p, 0);
        q.enter(&p, (100, 72));
        q.moved((101, 72));
        assert_eq!(q.hover(&p, 6000, true, false), 0.);
        assert!(!q.can_click());
        q.moved((101, 90));
        assert!(q.can_click());
        assert_eq!(q.hover(&p, 7000, true, false), 0.);
        assert!(q.hover(&p, 7400, true, false) > 0.);
        assert_eq!(q.hover(&p, 7800, false, false), 0.);
        assert_eq!(q.hover(&p, 8000, true, false), 0.);
        assert_eq!(q.hover(&p, 8950, true, false), 1.);
        assert!(!q.can_click());
        assert_eq!(q.hover(&p, 9950, true, false), 0.);
        q.enter(&p, (30, 60));
        q.leave(10000);
        q.hover(&p, 10200, true, false);
        assert!(!q.open);
    }
    #[test]
    fn title_does_not_repeat() {
        let p = Music::default();
        let mut q = Quick::default();
        q.update(true, true, "Demo", "A", &p, 0);
        assert!(q.show_title(&p, 1999));
        q.update(true, true, "Demo", "A", &p, 3999);
        assert!(!q.show_title(&p, 4010));
        q.update(true, true, "Demo 2", "A", &p, 5050);
        assert!(q.show_title(&p, 5999));
        q.update(true, false, "Demo 2", "A", &p, 6001);
        assert!(!q.show_title(&p, 6010));
        q.update(true, true, "Demo 2", "A", &p, 6401);
        assert!(!q.show_title(&p, 6500));
        q.update(false, false, "", "", &p, 6701);
        assert!(!q.session());
    }
}
