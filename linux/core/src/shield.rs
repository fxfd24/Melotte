//! Only masked bytes can leave the renderer. A frame belongs to the exact
//! source and mask revision that was checked, for at most two seconds.
use crate::layout::Area;
use regex::Regex;
use std::sync::LazyLock;
pub const LOST: &str = "Источник изменился. Выбери окно заново.";
pub const EMPTY: &str = "Текст не обнаружен. Кадр скрыт. Проверь источник и языки OCR.";
pub const SLOW: &str = "Кадр устарел. Изображение скрыто.";
static SENSITIVE: LazyLock<Regex> = LazyLock::new(|| {
    Regex::new(concat!(
    r"(?i)@|＠|https?[:/]|www\.|[\w.-]+\s*\.\s*(com|org|io|ru|net|edu)\b|(?:[0-9][ \-.,():/]*){4,}|[A-Za-z0-9+/=_-]{17,}|[*●•]{3,}|[A-Z]:[\\/]|",
    r"\b(pass(word|phrase)?|pin|otp|api[ _-]?key|token|key|secret|auth|bearer|login|user(name)?|e.?mail|phone|mobile|address|street|zip|postcode|court|lane|road|avenue|home|account|card|iban|balance|expiry|cvv|cvc|billing|private|security|recovery|code|seed)\b|",
    r"парол|пин.?код|данные карт|кошел[её]к|телефон|мобил|почт|код|номер|логин|токен|фамил|отчеств|паспорт|снилс|инн\b|дата рожд|ключ|секрет|банк|сч[её]т|баланс|адрес|улиц|проспект|город|квартир|\b(ул|кв|дом|д|фио|моб|тел|пр.?т)\."
)).unwrap()
});
pub fn sensitive(s: &str) -> bool {
    SENSITIVE.is_match(s)
}
#[derive(Clone, Debug)]
pub struct Line {
    pub text: String,
    pub bounds: Area,
}
#[derive(Clone, Debug)]
pub struct Masks {
    pub all: bool,
    pub manual: Vec<Area>,
}
impl Default for Masks {
    fn default() -> Self {
        Self {
            all: true,
            manual: vec![],
        }
    }
}
#[derive(Clone, Debug)]
pub struct Frame {
    pub width: u32,
    pub height: u32,
    pub count: usize,
    rgba: Vec<u8>,
}
impl Frame {
    pub fn pixels(&self) -> &[u8] {
        &self.rgba
    }
}
type Result<T> = std::result::Result<T, &'static str>;
pub fn dimensions(w: i32, h: i32, lite: bool) -> bool {
    (150..=4096).contains(&w)
        && (96..=4096).contains(&h)
        && w * h <= if lite { 2_400_000 } else { 9_000_000 }
}
pub fn rectangle(start: (f32, f32), end: (f32, f32), w: i32, h: i32) -> Option<Area> {
    if !dimensions(w, h, false)
        || [start.0, start.1, end.0, end.1]
            .iter()
            .any(|f| !(0.0..=1.0).contains(f))
    {
        return None;
    }
    let left = (start.0.min(end.0) * w as f32).floor() as i32;
    let top = (start.1.min(end.1) * h as f32).floor() as i32;
    let width = (start.0.max(end.0) * w as f32).ceil() as i32 - left;
    let height = (start.1.max(end.1) * h as f32).ceil() as i32 - top;
    (width >= 2 && height >= 2).then_some(Area {
        left,
        top,
        width,
        height,
    })
}
fn inside(b: Area, w: i32, h: i32) -> bool {
    b.left >= 0
        && b.top >= 0
        && b.width > 0
        && b.height > 0
        && b.left <= w - b.width
        && b.top <= h - b.height
}
impl Masks {
    fn regions(&self, lines: &[Line], w: i32, h: i32) -> Result<Vec<Area>> {
        if !dimensions(w, h, false) || self.manual.iter().any(|b| !inside(*b, w, h)) {
            return Err(LOST);
        }
        let full = Area {
            left: 0,
            top: 0,
            width: w,
            height: h,
        };
        let mut recognized = false;
        let mut regions = vec![];
        for line in lines {
            if line.text.trim().is_empty() {
                continue;
            }
            let r = line.bounds;
            if !inside(r, w, h) {
                return Err(LOST);
            }
            recognized = true;
            if !self.all && !sensitive(&line.text) {
                continue;
            }
            let gap = 6.max(r.height / 3);
            let area = Area {
                left: if self.all { r.left - gap - 2 } else { 0 },
                top: r.top - gap,
                width: if self.all { r.width + 2 * (gap + 2) } else { w },
                height: r.height * if self.all { 1 } else { 3 } + gap * 2,
            };
            regions.push(full.intersect(area).ok_or(LOST)?);
        }
        if !recognized || self.all && regions.is_empty() {
            return Err(EMPTY);
        }
        regions.extend(self.manual.iter().copied());
        Ok(regions)
    }
    pub fn render(&self, mut rgba: Vec<u8>, lines: &[Line], w: i32, h: i32) -> Result<Frame> {
        let regions = self.regions(lines, w, h)?;
        if rgba.len() != (w * h * 4) as usize {
            return Err(LOST);
        }
        for b in &regions {
            for y in b.top..b.top + b.height {
                let p = ((y * w + b.left) * 4) as usize;
                for pixel in rgba[p..p + b.width as usize * 4].chunks_exact_mut(4) {
                    pixel.copy_from_slice(&[12, 17, 26, 255]);
                }
            }
        }
        Ok(Frame {
            width: w as u32,
            height: h as u32,
            rgba,
            count: regions.len(),
        })
    }
}
#[derive(Default)]
pub struct Session {
    pub paused: bool,
    pub lost: bool,
    pub output: bool,
    pub masks: Masks,
    pub status: String,
    generation: u64,
    frame: Option<(u64, Frame)>,
}
impl Session {
    pub fn token(&self) -> u64 {
        self.generation
    }
    pub fn invalidate(&mut self) {
        self.generation += 1;
        self.frame = None;
        self.status = "Проверяю кадр…".into();
    }
    pub fn pause(&mut self, lost: bool) {
        self.invalidate();
        self.lost |= lost;
        self.paused = true;
        self.status = if self.lost {
            LOST
        } else {
            "Картинка закрыта."
        }
        .into();
    }
    pub fn resume(&mut self) {
        if !self.lost {
            self.invalidate();
            self.paused = false;
        }
    }
    pub fn receive(&mut self, g: u64, started: u64, now: u64, image: Result<Frame>) -> bool {
        if g != self.generation || self.paused || self.lost {
            return false;
        }
        self.frame = None;
        let elapsed = now.saturating_sub(started);
        match image {
            Err(LOST) => self.pause(true),
            Err(error) => self.status = format!("{error} Кадр скрыт."),
            Ok(_) if elapsed >= 1950 => self.status = SLOW.into(),
            Ok(frame) => {
                self.status = format!("Масок {}   ·   обработка {elapsed} мс", frame.count);
                self.frame = Some((started, frame));
            }
        }
        true
    }
    pub fn current(&self, now: u64) -> Option<&Frame> {
        self.frame
            .as_ref()
            .filter(|(at, _)| !self.paused && !self.lost && now.saturating_sub(*at) < 2000)
            .map(|(_, f)| f)
    }
    pub fn expire(&mut self, now: u64) -> bool {
        if self.frame.is_some() && self.current(now).is_none() {
            self.frame = None;
            self.status = SLOW.into();
            true
        } else {
            false
        }
    }
}
#[cfg(test)]
mod tests {
    use super::*;
    fn lines() -> [Line; 2] {
        [
            Line {
                text: "demo@example.test".into(),
                bounds: Area {
                    left: 10,
                    top: 15,
                    width: 103,
                    height: 16,
                },
            },
            Line {
                text: "hello".into(),
                bounds: Area {
                    left: 8,
                    top: 80,
                    width: 40,
                    height: 12,
                },
            },
        ]
    }
    fn checked(m: &Masks) -> Result<Frame> {
        m.render(vec![250; 160 * 120 * 4], &lines(), 160, 120)
    }
    #[test]
    fn mask_exact_source() {
        let mut masks = Masks::default();
        let image = checked(&masks).unwrap();
        assert_eq!(image.count, 2);
        let sample = |image: &Frame, x: usize, y: usize| {
            let i = (160 * y + x) * 4;
            image.pixels()[i..i + 4].to_vec()
        };
        assert_eq!(sample(&image, 12, 16), [12, 17, 26, 255]);
        assert_eq!(sample(&image, 30, 80), [12, 17, 26, 255]);
        masks.all = false;
        masks
            .manual
            .push(rectangle((0.99, 0.99), (0.80, 0.85), 160, 120).unwrap());
        let image = checked(&masks).unwrap();
        assert_eq!(image.count, 2);
        assert_eq!(sample(&image, 140, 109), [12, 17, 26, 255]);
        assert_eq!(sample(&image, 40, 81), [250; 4]);
        masks.manual[0].left = 160;
        assert!(checked(&masks).is_err());
    }
    #[test]
    fn stream_mask() {
        let mut s = Session::default();
        let g = s.token();
        assert!(s.receive(g, 0, 50, checked(&s.masks)));
        assert!(s.current(1999).is_some());
        assert!(s.expire(2000));
        assert!(s.current(2001).is_none());
        s.receive(g, 2050, 2100, checked(&s.masks));
        s.receive(g, 2100, 2200, Err(EMPTY));
        assert!(s.current(2200).is_none());
        s.invalidate();
        assert!(!s.receive(g, 2210, 2230, checked(&s.masks)));
        s.pause(false);
        s.resume();
        let next = s.token();
        s.receive(next, 2300, 4320, checked(&s.masks));
        assert!(s.current(4320).is_none());
        s.receive(next, 4350, 4380, Err(LOST));
        s.resume();
        assert!(s.paused && s.lost);
        assert!(!s.receive(next, 4500, 4520, checked(&s.masks)));
    }
}
