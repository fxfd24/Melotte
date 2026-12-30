//! StatusNotifierItem. The tray never owns the application's event loop.
use ksni::blocking::TrayMethods;
use std::sync::mpsc::{self, Receiver, Sender};

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum Event {
    Chat,
    Widgets,
    Section(i32),
    Options,
    Dock,
    Hide,
    Quit,
    Online(bool),
}

pub struct Tray {
    send: Sender<Event>,
    hidden: bool,
    icons: Vec<ksni::Icon>,
}
pub struct Indicator {
    pub recv: Receiver<Event>,
    handle: Option<ksni::blocking::Handle<Tray>>,
}
impl Indicator {
    pub fn start() -> Self {
        let (send, recv) = mpsc::channel();
        let tray = Tray {
            send,
            hidden: false,
            icons: [22, 32, 64].into_iter().filter_map(icon).collect(),
        };
        let handle = tray.assume_sni_available(true).spawn().ok();
        Self { recv, handle }
    }
    pub fn hidden(&self, hidden: bool) {
        if let Some(h) = &self.handle {
            h.update(|tray| tray.hidden = hidden);
        }
    }
}
impl Drop for Indicator {
    fn drop(&mut self) {
        if let Some(h) = self.handle.take() {
            let _ = h.shutdown();
        }
    }
}

pub fn rgba(size: u32) -> Option<Vec<u8>> {
    use resvg::{tiny_skia, usvg};
    let svg = usvg::Tree::from_data(include_bytes!("aylbi.svg"), &usvg::Options::default()).ok()?;
    let mut surface = tiny_skia::Pixmap::new(size, size)?;
    let scale = size as f32 / svg.size().width();
    let transform = tiny_skia::Transform::from_scale(scale, scale)
        .post_translate(0., (size as f32 - svg.size().height() * scale) / 2.);
    resvg::render(&svg, transform, &mut surface.as_mut());
    Some(
        surface
            .pixels()
            .iter()
            .flat_map(|p| {
                let c = p.demultiply();
                [c.red(), c.green(), c.blue(), c.alpha()]
            })
            .collect(),
    )
}
fn icon(size: u32) -> Option<ksni::Icon> {
    let mut data = rgba(size)?;
    for pixel in data.chunks_exact_mut(4) {
        pixel.rotate_right(1);
    }
    Some(ksni::Icon {
        width: size as i32,
        height: size as i32,
        data,
    })
}
impl Tray {
    fn emit(&self, event: Event) {
        let _ = self.send.send(event);
    }
    fn item(&self, label: &str, event: Event) -> ksni::MenuItem<Self> {
        ksni::menu::StandardItem {
            label: label.into(),
            activate: Box::new(move |t: &mut Tray| t.emit(event)),
            ..Default::default()
        }
        .into()
    }
}
impl ksni::Tray for Tray {
    fn id(&self) -> String {
        "atleyra".into()
    }
    fn title(&self) -> String {
        "Atleyra".into()
    }
    fn icon_pixmap(&self) -> Vec<ksni::Icon> {
        self.icons.clone()
    }
    fn activate(&mut self, _x: i32, _y: i32) {
        self.emit(Event::Chat);
    }
    fn watcher_online(&self) {
        self.emit(Event::Online(true));
    }
    fn watcher_offline(&self, _reason: ksni::OfflineReason) -> bool {
        self.emit(Event::Online(false));
        true
    }
    fn menu(&self) -> Vec<ksni::MenuItem<Self>> {
        use Event::*;
        vec![
            self.item("Чат с Айлби", Chat),
            self.item("Виджеты", Widgets),
            self.item("Защита эфира", Section(2)),
            self.item("Внешний вид", Section(3)),
            self.item("Модели и навыки", Section(0)),
            self.item("Режим работы", Section(5)),
            self.item(
                concat!("Обновления  ·  ", env!("CARGO_PKG_VERSION")),
                Section(6),
            ),
            self.item("Настройки", Options),
            self.item("Вернуть в центр", Dock),
            self.item(
                if self.hidden {
                    "Показать островок"
                } else {
                    "Скрыть островок"
                },
                Hide,
            ),
            ksni::MenuItem::Separator,
            self.item("Выйти", Quit),
        ]
    }
}
#[test]
fn transparent_argb() {
    let i = icon(32).unwrap();
    assert_eq!(i.data.len(), 32 * 32 * 4);
    assert_eq!(i.data[0], 0);
    assert!(i.data[16 * 33 * 4] > 200);
}
