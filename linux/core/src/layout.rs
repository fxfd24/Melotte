//! The anchor is a fraction of the available *travel*, not of the entire desktop.
//! Converting between physical X11 pixels and WPF-equivalent units happens only here.
use serde::{Deserialize, Serialize};

pub const FORMATS: [(u16, u16); 3] = [(342, 476), (394, 604), (640, 792)];
pub const SCALES: [u16; 3] = [85, 100, 115];
#[derive(Clone, Copy, Debug, PartialEq, Serialize, Deserialize)]
#[serde(default)]
pub struct Layout {
    pub monitor: usize,
    pub floating: bool,
    pub x: f64,
    pub y: f64,
    pub width: u16,
    pub height: u16,
    pub zoom: u16,
    pub scale: u16,
}
impl Default for Layout {
    fn default() -> Self {
        Self {
            monitor: 0,
            floating: false,
            x: 0.5,
            y: 0.,
            width: 394,
            height: 604,
            zoom: 100,
            scale: 85,
        }
    }
}
impl Layout {
    pub fn validate(&mut self) {
        if !(0.0..=1.0).contains(&self.x) || !(0.0..=1.0).contains(&self.y) {
            self.dock(0.5, false);
        }
        if !(342..=980).contains(&self.width) {
            self.width = 394;
        }
        if !(450..=1280).contains(&self.height) {
            self.height = 604;
        }
        if !(80..=160).contains(&self.zoom) || !self.zoom.is_multiple_of(10) {
            self.zoom = 100;
        }
        if !SCALES.contains(&self.scale) {
            self.scale = 85;
        }
    }
    pub fn dock(&mut self, x: f64, bottom: bool) {
        self.floating = false;
        self.x = x.clamp(0., 1.);
        self.y = if bottom { 1. } else { 0. };
    }
    pub fn format(&mut self, i: usize) {
        if let Some(&v) = FORMATS.get(i) {
            (self.width, self.height) = v;
        }
    }
    pub fn zoom_by(&mut self, step: i16) {
        self.zoom = (self.zoom as i16 + step * 10).clamp(80, 160) as u16;
    }
}

#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
pub struct Area {
    pub left: i32,
    pub top: i32,
    pub width: i32,
    pub height: i32,
}
impl Area {
    pub fn contains(self, x: i32, y: i32) -> bool {
        x >= self.left && x < self.left + self.width && y >= self.top && y < self.top + self.height
    }
    pub fn intersect(self, b: Self) -> Option<Self> {
        let left = self.left.max(b.left);
        let top = self.top.max(b.top);
        let width = (self.left + self.width)
            .min(b.left.saturating_add(b.width))
            .saturating_sub(left);
        let height = (self.top + self.height)
            .min(b.top.saturating_add(b.height))
            .saturating_sub(top);
        (width > 0 && height > 0).then_some(Self {
            left,
            top,
            width,
            height,
        })
    }
}
#[derive(Clone, Copy, Debug, PartialEq)]
pub enum Surface {
    Chat,
    Widgets,
    Options,
    Compact(u16, u16),
    Review(u16),
    Center,
}
#[derive(Clone, Copy, Debug, PartialEq)]
pub struct Placement {
    pub outer: Area,
    pub scale: f32,
    pub radius: u16,
    pub logical: (u16, u16),
}

fn fraction(pos: i32, travel: i32, fallback: f64) -> f64 {
    if travel <= 0 {
        fallback
    } else {
        (pos as f64 / travel as f64).clamp(0., 1.)
    }
}

impl Layout {
    pub fn place(&self, area: Area, dpi: f32, mode: Surface) -> Placement {
        let center = mode == Surface::Center;
        let (base_w, base_h, base_scale) = if center {
            (890., 656., 1.)
        } else {
            (394., 604., self.scale as f32 / 100.)
        };
        let scale = (base_scale * dpi)
            .min((area.width - 12).max(1) as f32 / base_w)
            .min((area.height - 24).max(1) as f32 / base_h);
        let gap = if self.floating || center {
            0
        } else {
            (10. * dpi).min(area.height as f32 * 0.05).round() as i32
        };
        let max_w = (((area.width - 1) as f32 / scale) as u16).max(342);
        let max_h = (((area.height - gap * 2 - 1) as f32 / scale) as u16).max(450);
        let (w, h, r) = match mode {
            Surface::Chat => (self.width.min(max_w), self.height.min(max_h), 33),
            Surface::Widgets => (394, 334, 33),
            Surface::Options => (394, 490, 33),
            Surface::Compact(w, h) => (w, h, h / 2),
            Surface::Review(h) => (394, h.min(max_h), 33),
            Surface::Center => (890, 656, 23),
        };
        let px = |n: u16| (f32::from(n) * scale).round().max(1.) as i32;
        let width = px(w).min(area.width);
        let height = px(h).min(area.height);
        let (x, y) = if center { (0.5, 0.5) } else { (self.x, self.y) };
        let left = area.left + ((area.width - width) as f64 * x).floor() as i32;
        let top =
            area.top + gap + ((area.height - height - gap * 2).max(0) as f64 * y).floor() as i32;
        Placement {
            outer: Area {
                left,
                top,
                width,
                height,
            },
            scale,
            radius: px(r) as u16,
            logical: (w, h),
        }
    }
    pub fn move_to(&mut self, area: Area, placed: Placement, left: i32, top: i32) {
        self.floating = true;
        self.x = fraction(left - area.left, area.width - placed.outer.width, self.x);
        self.y = fraction(top - area.top, area.height - placed.outer.height, self.y);
    }
    pub fn resize(&mut self, placed: Placement, area: Area, dx: Option<i32>, dy: Option<i32>) {
        let size = |n: u16, d: i32, a: f64, min: f64, max: f64| {
            let f = if a > 0.5 { -a } else { 1. - a };
            (n as f64 + d as f64 / (f64::from(placed.scale) * f))
                .round()
                .clamp(min, max.max(min)) as u16
        };
        if let Some(dx) = dx {
            self.width = size(
                placed.logical.0,
                dx,
                self.x,
                342.,
                980f64.min((area.width - 1) as f64 / placed.scale as f64),
            );
        }
        if let Some(dy) = dy {
            self.height = size(
                placed.logical.1,
                dy,
                self.y,
                450.,
                1280f64.min((area.height - 1) as f64 / placed.scale as f64),
            );
        }
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn all_scales_and_broken_monitor() {
        for width in [480, 1024, 1920, 3840] {
            for height in [400, 720, 1080] {
                for dpi in [1., 1.25, 1.5, 2.] {
                    for scale in SCALES {
                        let area = Area {
                            left: -width,
                            top: 25,
                            width,
                            height,
                        };
                        let layout = Layout {
                            scale,
                            x: 1.,
                            y: 1.,
                            width: 980,
                            height: 1280,
                            ..Default::default()
                        };
                        for mode in [
                            Surface::Center,
                            Surface::Chat,
                            Surface::Widgets,
                            Surface::Compact(366, 60),
                        ] {
                            let p = layout.place(area, dpi, mode).outer;
                            assert!(area.contains(p.left, p.top));
                            assert!(area.contains(p.left + p.width - 1, p.top + p.height - 1));
                        }
                    }
                }
            }
        }
    }
    #[test]
    fn resize_follows_far_edge_and_does_not_move_compact() {
        let a = Area {
            left: 10,
            top: 30,
            width: 1200,
            height: 800,
        };
        let mut layout = Layout {
            scale: 100,
            ..Default::default()
        };
        let compact = Surface::Compact(68, 48);
        let before = layout.place(a, 1., compact);
        let chat = layout.place(a, 1., Surface::Chat);
        layout.resize(chat, a, Some(50), Some(-200));
        assert_eq!((layout.width, layout.height), (494, 450));
        assert_eq!(layout.place(a, 1., compact), before);
        layout.move_to(a, before, 5000, 3000);
        assert_eq!((layout.x, layout.y), (1., 1.));
        layout.resize(chat, a, Some(-100), None);
        assert_eq!(layout.width, 494);
    }
}
