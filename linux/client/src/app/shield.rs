use super::*;
use atleyra_core::shield;

impl App {
    pub(super) fn shield_command(&mut self, cmd: &str) {
        if self.center.is_none() || self.section != Section::Shield {
            return;
        }
        match cmd {
            "shield-choose" if self.preview.is_none() => {
                if !ocr::installed() {
                    self.toast(ocr::MISSING);
                    return;
                }
                match target::list(&self.desktop, self.lite(), true) {
                    Err(e) => self.toast(e),
                    Ok(windows) => {
                        let names = windows
                            .iter()
                            .map(|t| {
                                format!("{} · {} × {}", t.label(), t.bounds.width, t.bounds.height)
                            })
                            .collect();
                        self.choose(Pending::Sources(windows),"Выбери одно окно","В списке только видимые окна. Предпросмотр начнётся после подтверждения.",names);
                    }
                }
            }
            "shield-example" if self.preview.is_none() => {
                self.start_preview(capture::Source::Example)
            }
            "mask-undo" => {
                if self.output.is_some() {
                    self.ask(
                        Pending::UndoMask,
                        "Снять маску?",
                        "Область под последней ручной маской может стать видна зрителям.",
                        "Снять",
                    );
                } else {
                    self.undo_mask();
                }
            }
            "mask-all" if self.output.is_none() => {
                if let Some(p) = &self.preview
                    && !p.state.paused
                {
                    if p.state.masks.all {
                        self.ask(Pending::RelaxMasks,"Скрывать только возможные секреты?",
                            "Остальной текст станет виден. Распознавание может пропустить адрес, номер или код. Обведи всё важное вручную и проверь кадр перед эфиром.","Изменить");
                    } else {
                        self.set_cover_all(true);
                    }
                }
            }
            "shield-pause" => {
                if let Some(p) = &mut self.preview {
                    if p.state.lost {
                        self.stop_preview();
                        self.shield_command("shield-choose");
                    } else if p.state.paused {
                        p.state.resume();
                        self.update_preview();
                    } else {
                        self.hide_frame();
                    }
                }
            }
            "shield-stop" => self.stop_preview(),
            "shield-output" => {
                if let Some(view) = &self.output {
                    view.window()
                        .with_winit_window(|native| native.set_minimized(false));
                    self.desktop.focus(view.window());
                } else if self
                    .preview
                    .as_ref()
                    .is_some_and(|p| p.current(self.now).is_some())
                {
                    self.ask(Pending::OpenOutput,"Подготовить источник?",
                        "В OBS выбери «Захват окна» и точное совпадение заголовка «Aylbit — Эфир». Отключи захват монитора и исходного окна. Маски могут пропустить текст, QR-коды и изображения. Проверь каждую область.","Открыть");
                }
            }
            _ => {}
        }
    }
    pub(super) fn request_capture(&mut self, source: target::Target) {
        let text = format!(
            "{}\n\nЯ буду получать изображение только этого окна через XComposite, распознавать текст на этом ПК и показывать копию с масками. Доступ завершится при остановке. Изображения и текст не сохраняются.",
            source.label()
        );
        self.ask(
            Pending::Capture(source),
            "Разрешить предпросмотр?",
            &text,
            "Начать",
        );
    }
    pub(super) fn start_preview(&mut self, source: capture::Source) {
        if self.preview.is_some() || self.center.is_none() || self.section != Section::Shield {
            return;
        }
        match capture::Preview::begin(source, self.lite()) {
            Err(e) => self.toast(e),
            Ok(preview) => {
                self.preview = Some(preview);
                self.update_preview();
                self.poll_preview();
            }
        }
    }
    pub(super) fn update_preview(&self) {
        let mut v = ShieldView {
            available: !self.desktop.xwayland && ocr::installed(),
            message: ocr::MISSING.into(),
            ratio: 16. / 9.,
            ..Default::default()
        };
        if let Some(p) = &self.preview {
            v.name = p.source.name().into();
            v.active = true;
            v.lost = p.state.lost;
            v.paused = p.state.paused;
            v.output = self.output.is_some();
            v.manual = p.state.masks.manual.len() as i32;
            v.all = p.state.masks.all;
            v.message = p.state.status.as_str().into();
            if let Some(frame) = p.current(self.now) {
                v.valid = true;
                v.ratio = frame.width as f32 / frame.height as f32;
                v.masked = bitmap(frame.pixels(), frame.width, frame.height);
            }
        }
        if let Some(out) = &self.output {
            if !v.valid {
                out.set_verified(false);
            }
            out.set_frame(v.masked.clone());
            if v.valid {
                out.set_verified(true);
            }
        }
        if let Some(d) = self.desk() {
            d.set_shield(v);
        }
    }
    pub(super) fn poll_preview(&mut self) {
        let lite = self.lite();
        if self
            .preview
            .as_mut()
            .is_some_and(|p| p.tick(self.now, lite))
        {
            self.update_preview();
        }
    }
    pub(super) fn mask(&mut self, start: (f32, f32), end: (f32, f32)) {
        if self.section != Section::Shield || self.center.is_none() {
            return;
        }
        let Some(p) = &mut self.preview else {
            return;
        };
        let (w, h) = p.source.size();
        if p.current(self.now).is_some()
            && p.state.masks.manual.len() < 24
            && let Some(rect) = shield::rectangle(start, end, w, h)
        {
            p.state.masks.manual.push(rect);
            p.invalidate();
            self.update_preview();
        }
    }
    pub(super) fn undo_mask(&mut self) {
        if let Some(p) = &mut self.preview
            && !p.state.paused
            && p.state.masks.manual.pop().is_some()
        {
            p.invalidate();
            self.update_preview();
        }
    }
    pub(super) fn set_cover_all(&mut self, on: bool) {
        if self.output.is_none()
            && let Some(p) = &mut self.preview
            && !p.state.paused
        {
            p.state.masks.all = on;
            p.invalidate();
            self.update_preview();
        }
    }
    pub(super) fn open_output(&mut self) {
        self.clock();
        self.poll_preview();
        if self.output.is_some()
            || self
                .preview
                .as_ref()
                .is_none_or(|p| p.current(self.now).is_none())
        {
            self.toast("Сначала проверь новый кадр.");
            return;
        }
        let Ok(view) = crate::create_window(crate::NativeKind::Output, Output::new) else {
            self.toast("Не удалось создать окно для OBS.");
            return;
        };
        view.set_verified(false);
        let dispatch = self.dispatch.clone();
        view.on_hidden(move || dispatch.queue(Signal::Close(Place::Output)));
        self.dispatch.native(view.window(), Place::Output);
        if view.show().is_err() {
            self.toast("Не удалось открыть окно для OBS.");
            return;
        }
        self.dispatch.mapped(&view, Place::Output);
        self.output = Some(view);
        if let Some(p) = &mut self.preview {
            p.state.output = true;
        }
        self.update_preview();
    }
    pub(super) fn hide_frame(&mut self) {
        if let Some(p) = &mut self.preview
            && !p.state.paused
        {
            p.pause(false);
            self.update_preview();
        }
    }
    pub(super) fn end_preview(&mut self) {
        if self.output.is_none() && self.preview.is_some() {
            self.stop_preview();
        }
    }
    pub(super) fn stop_preview(&mut self) {
        if let Some(out) = self.output.take() {
            out.set_verified(false);
            out.set_frame(Image::default());
            let _ = out.hide();
        }
        self.preview = None;
        self.update_preview();
    }
}
