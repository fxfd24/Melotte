//! Window-only XComposite acquisition and protected preview. There is no
//! screen/root fallback. Only a Masked Frame crosses the worker/UI boundary.
use crate::{
    ocr,
    target::{Guard, Target},
    transfer::{Cancel, Result},
};
use atleyra_core::{
    layout::Area,
    shield::{self, Frame, LOST, Line, Masks, Session},
};
use std::sync::mpsc;
use x11rb::{
    connection::Connection,
    protocol::{
        composite::{ConnectionExt as _, Redirect},
        xproto::{ConnectionExt as _, ImageFormat, ImageOrder},
    },
};
const CAPTURE: &str = "Не удалось захватить выбранное окно через XComposite.";
const FONT: &str = "Для учебного примера нужен шрифт DejaVu Sans.";
const DEMO_SIZE: (i32, i32) = (960, 540);
#[derive(Clone, Debug)]
pub enum Source {
    Example,
    Window(Target),
}
impl Source {
    pub fn name(&self) -> String {
        match self {
            Self::Example => "Учебный пример".into(),
            Self::Window(t) => t.label(),
        }
    }
    pub fn size(&self) -> (i32, i32) {
        match self {
            Self::Example => DEMO_SIZE,
            Self::Window(t) => (t.bounds.width, t.bounds.height),
        }
    }
}
/// A test pattern with known text bounds. No captured content and no
/// inference substitute for any live window.
pub(crate) fn example() -> Result<(Vec<u8>, Vec<Line>)> {
    let bytes =
        std::fs::read("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf").map_err(|_| FONT)?;
    let font =
        fontdue::Font::from_bytes(bytes, fontdue::FontSettings::default()).map_err(|_| FONT)?;
    let mut image = image::RgbaImage::from_pixel(960, 540, image::Rgba([229, 236, 251, 255]));
    let dark = [25u8, 36, 64, 255];
    let white = [255u8; 4];
    for (x, y, p) in image.enumerate_pixels_mut() {
        if y < 90 {
            p.0 = dark;
        }
        if (50..910).contains(&x) && (197..488).contains(&y) {
            p.0 = white;
        }
        if (x as i32 - 754).pow(2) + (y as i32 - 334).pow(2) < 71 * 71 {
            p.0 = [153, 139, 250, 255];
        }
        if (x as i32 - 785).pow(2) + (y as i32 - 361).pow(2) < 58 * 58 {
            p.0 = [83, 218, 206, 255];
        }
    }
    let mut lines = vec![];
    for (label, x, y, size, ink) in [
        ("Atleyra Studio", 104, 29, 25, white),
        ("Account preview", 46, 113, 42, dark),
        ("Profile", 82, 215, 22, [86, 100, 130, 255]),
        ("Email     roman@example.com", 82, 265, 28, dark),
        ("Phone    +1 202 555 0146", 82, 326, 28, dark),
        ("Address    17 Example Street", 82, 388, 28, dark),
    ] {
        let mut pen = x;
        for c in label.chars() {
            let (m, pixels) = font.rasterize(c, size as f32);
            for row in 0..m.height {
                for col in 0..m.width {
                    let left = pen + m.xmin + col as i32;
                    let top = y + size - m.ymin - m.height as i32 + row as i32;
                    if let Some(px) = image.get_pixel_mut_checked(left as u32, top as u32) {
                        let a = u16::from(pixels[row * m.width + col]);
                        for (dst, src) in px.0.iter_mut().zip(ink) {
                            *dst = ((u16::from(*dst) * (255 - a) + u16::from(src) * a) / 255) as u8;
                        }
                    }
                }
            }
            pen += m.advance_width.round() as i32;
        }
        lines.push(Line {
            text: label.into(),
            bounds: Area {
                left: x,
                top: y,
                width: pen - x,
                height: size + 6,
            },
        });
    }
    Ok((image.into_raw(), lines))
}

fn pixels(target: &Target, cancel: &Cancel) -> Result<Vec<u8>> {
    let b = target.bounds;
    if !shield::dimensions(b.width, b.height, false) {
        return Err(LOST);
    }
    let mut guard = Guard::new(target)?;
    let conn = &guard.desktop.conn;
    let attr = conn
        .get_window_attributes(target.id)
        .map_err(|_| CAPTURE)?
        .reply()
        .map_err(|_| CAPTURE)?;
    let setup = conn.setup();
    let visual = setup
        .roots
        .iter()
        .flat_map(|s| &s.allowed_depths)
        .flat_map(|d| &d.visuals)
        .find(|v| v.visual_id == attr.visual)
        .ok_or(CAPTURE)?;
    if setup.image_byte_order != ImageOrder::LSB_FIRST
        || (visual.red_mask, visual.green_mask, visual.blue_mask) != (0xff0000, 0xff00, 0xff)
    {
        return Err(CAPTURE);
    }
    conn.composite_query_version(0, 4)
        .map_err(|_| CAPTURE)?
        .reply()
        .map_err(|_| CAPTURE)?;
    // The automatic redirect lasts only for this connection. The entire
    // request fails if the selected client cannot provide its own pixmap.
    conn.composite_redirect_window(target.id, Redirect::AUTOMATIC)
        .map_err(|_| CAPTURE)?
        .check()
        .map_err(|_| CAPTURE)?;
    let pixmap = conn.generate_id().map_err(|_| CAPTURE)?;
    conn.composite_name_window_pixmap(target.id, pixmap)
        .map_err(|_| CAPTURE)?
        .check()
        .map_err(|_| CAPTURE)?;
    let geom = conn
        .get_geometry(pixmap)
        .map_err(|_| CAPTURE)?
        .reply()
        .map_err(|_| CAPTURE)?;
    if geom.width as i32 != b.width
        || geom.height as i32 != b.height
        || !matches!(geom.depth, 24 | 32)
    {
        return Err(LOST);
    }
    guard.validate()?;
    cancel.check()?;
    let conn = &guard.desktop.conn;
    let mut data = conn
        .get_image(
            ImageFormat::Z_PIXMAP,
            pixmap,
            0,
            0,
            geom.width,
            geom.height,
            u32::MAX,
        )
        .map_err(|_| CAPTURE)?
        .reply()
        .map_err(|_| CAPTURE)?
        .data;
    conn.free_pixmap(pixmap)
        .map_err(|_| CAPTURE)?
        .check()
        .map_err(|_| CAPTURE)?;
    guard.validate()?;
    cancel.check()?;
    if data.len() != (b.width * b.height * 4) as usize {
        return Err(CAPTURE);
    }
    for px in data.chunks_exact_mut(4) {
        if geom.depth == 32 && px[3] == 0 {
            px.fill(0);
        }
        px.swap(0, 2);
        px[3] = 255;
    }
    Ok(data)
}
pub(crate) fn read_window(
    target: &Target,
    engine: &mut ocr::Engine,
    cancel: &Cancel,
) -> Result<Vec<Line>> {
    let mut guard = Guard::new(target)?;
    let mut data = pixels(target, cancel)?;
    let result = engine.lines(&data, target.bounds.width, target.bounds.height, cancel);
    data.fill(0);
    guard.validate()?;
    result
}
fn process(
    source: &Source,
    masks: &Masks,
    engine: &mut Option<ocr::Engine>,
    cancel: &Cancel,
) -> Result<Frame> {
    let (w, h) = source.size();
    let (data, lines) = match source {
        Source::Example => example()?,
        Source::Window(target) => {
            if engine.is_none() {
                *engine = Some(ocr::Engine::new()?);
            }
            cancel.check()?;
            let data = pixels(target, cancel)?;
            let lines = engine
                .as_mut()
                .ok_or(ocr::MISSING)?
                .lines(&data, w, h, cancel)?;
            (data, lines)
        }
    };
    cancel.check()?;
    let frame = masks.render(data, &lines, w, h)?;
    cancel.check()?;
    Ok(frame)
}
struct Work {
    token: u64,
    start: u64,
    masks: Masks,
    cancel: Cancel,
}
type Reply = (u64, u64, Result<Frame>);
pub struct Preview {
    pub source: Source,
    pub state: Session,
    guard: Option<Guard>,
    send: mpsc::Sender<Work>,
    recv: mpsc::Receiver<Reply>,
    cancel: Option<Cancel>,
    next: u64,
    last_check: u64,
}
impl Preview {
    pub fn begin(source: Source, lite: bool) -> Result<Self> {
        let (w, h) = source.size();
        if !shield::dimensions(w, h, lite) {
            return Err("Размер окна не подходит для текущего режима.");
        }
        let guard = match &source {
            Source::Example => None,
            Source::Window(target) => {
                if !ocr::installed() {
                    return Err(ocr::MISSING);
                }
                Some(Guard::new(target)?)
            }
        };
        let (send, requests) = mpsc::channel::<Work>();
        let (result, recv) = mpsc::channel::<Reply>();
        let selected = source.clone();
        std::thread::spawn(move || {
            let mut engine = None;
            let mut demo = None;
            while let Ok(job) = requests.recv() {
                let image = match &selected {
                    Source::Example => {
                        if demo.is_none() {
                            demo = example().ok();
                        }
                        demo.as_ref().ok_or(FONT).and_then(|(data, lines)| {
                            job.masks.render(data.clone(), lines, 960, 540)
                        })
                    }
                    Source::Window(_) => process(&selected, &job.masks, &mut engine, &job.cancel),
                };
                if result.send((job.token, job.start, image)).is_err() {
                    break;
                }
            }
        });
        let mut state = Session::default();
        state.invalidate();
        Ok(Self {
            source,
            state,
            guard,
            send,
            recv,
            cancel: None,
            next: 0,
            last_check: 0,
        })
    }
    pub fn invalidate(&mut self) {
        if let Some(c) = &self.cancel {
            c.stop();
        }
        self.state.invalidate();
        self.next = 0;
    }
    pub fn pause(&mut self, lost: bool) {
        self.invalidate();
        self.state.pause(lost);
    }
    pub fn current(&self, now: u64) -> Option<&Frame> {
        self.state.current(now)
    }
    pub fn tick(&mut self, now: u64, lite: bool) -> bool {
        if self.state.lost {
            return false;
        }
        if let Some(guard) = &mut self.guard {
            let valid = if now.saturating_sub(self.last_check) >= 250 {
                self.last_check = now;
                guard.validate()
            } else {
                guard.events()
            };
            if valid.is_err()
                || !shield::dimensions(guard.target.bounds.width, guard.target.bounds.height, lite)
            {
                self.pause(true);
                return true;
            }
        }
        let mut changed = self.state.expire(now);
        match self.recv.try_recv() {
            Ok((g, start, result)) => {
                self.cancel = None;
                if self
                    .guard
                    .as_mut()
                    .is_some_and(|guard| guard.validate().is_err())
                {
                    self.pause(true);
                    return true;
                }
                if self.state.receive(g, start, now, result) {
                    changed = true;
                    self.next = now
                        + if self.current(now).is_none() {
                            800
                        } else if lite {
                            580
                        } else if self.guard.is_none() {
                            550
                        } else {
                            35
                        };
                }
            }
            Err(mpsc::TryRecvError::Disconnected) => {
                self.pause(true);
                return true;
            }
            _ => {}
        }
        if !self.state.paused && self.cancel.is_none() && now >= self.next {
            let cancel = Cancel::default();
            let work = Work {
                token: self.state.token(),
                start: now,
                masks: self.state.masks.clone(),
                cancel: cancel.clone(),
            };
            if self.send.send(work).is_err() {
                self.pause(true);
                return true;
            }
            self.cancel = Some(cancel);
        }
        changed
    }
}
impl Drop for Preview {
    fn drop(&mut self) {
        if let Some(token) = self.cancel.take() {
            token.stop();
        }
    }
}
#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn example_is_masked_before_preview() {
        let frame = process(
            &Source::Example,
            &Masks::default(),
            &mut None,
            &Cancel::default(),
        )
        .unwrap();
        assert_eq!(frame.count, 6);
        let p = (960 * 281 + 300) * 4;
        assert_eq!(&frame.pixels()[p..p + 4], &[12, 17, 26, 255]);
        let mut s = Preview::begin(Source::Example, false).unwrap();
        s.tick(0, false);
        s.pause(false);
        s.tick(500, false);
        assert!(s.current(500).is_none());
    }
}
