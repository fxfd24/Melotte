//! The same 24-unit paths as UI.Paths in src/Widgets.cs.
use slint::{Image, Rgba8Pixel, SharedPixelBuffer};
use std::collections::HashMap;
#[derive(Default)]
pub struct Icons(HashMap<String, Image>);
impl Icons {
    pub fn glyph(&mut self, key: &str) -> Image {
        if let Some(icon) = self.0.get(key) {
            return icon.clone();
        }
        let path = match key {
            "grid" => {
                "M4,3 H9 V9 H3 V4 Q3,3 4,3 M15,3 H20 Q21,3 21,4 V9 H15 Z M3,15 H9 V21 H4 Q3,21 3,20 Z M15,15 H21 V20 Q21,21 20,21 H15 Z"
            }
            "send" => "M12 20 V4 M5 11 L12 4 19 11",
            "more" => "M4,12 h1 M11.5,12 h1 M19,12 h1",
            "history" => "M3 9 A9 9 0 1 1 3.8 16 M3 3 V9 H9 M12 7 V12 L15 14",
            "chat" => "M7 4 H17 Q21 4 21 8 V14 Q21 18 17 18 H11 L6 21 V18 Q3 18 3 14 V8 Q3 4 7 4 Z",
            "cube" => "M12 2 L21 7 21 17 12 22 3 17 3 7 Z M3 7 L12 12 21 7 M12 12 V22",
            "pc" => {
                "M5 4 H19 Q21 4 21 6 V15 Q21 17 19 17 H5 Q3 17 3 15 V6 Q3 4 5 4 M8 21 H16 M12 17 V21"
            }
            "info" => "M12 2 A10 10 0 1 1 11.99 2 Z M12 11 V17 M12 7 V7.5",
            "shield" => {
                "M12 2 Q17 5 21 5 V11 Q21 18 12 22 Q3 18 3 11 V5 Q7 5 12 2 Z M8 12 L11 15 16 9"
            }
            "arrow" => "M6 17 L17 6 M7 6 H17 V16",
            "pointer" => "M4 3 L21 12 14 14 11 21 Z",
            "copy" => "M9 8 H20 V21 H9 Z M5 16 H4 V3 H15 V4",
            "stop" => "M6 6 H18 V18 H6 Z",
            "search" => "M17 10 A7 7 0 1 1 3 10 A7 7 0 1 1 17 10 M15 15 L21 21",
            "cloud" => "M6 18 A4 4 0 0 1 6 10 A6 6 0 0 1 18 10 A4 4 0 0 1 18 18 Z",
            "spark" => {
                "M11,2 C12,9 13,10 20,11 C13,12 12,13 11,21 C10,13 9,12 2,11 C9,10 10,9 11,2Z M20,2 V7 M17.5,4.5 H22.5"
            }
            "play" => "M6,4 Q6,2 8,3 L21,11 Q22.5,12 21,13 L8,21 Q6,22 6,20Z",
            "pause" => {
                "M5,4 Q5,3 6,3 H9 Q10,3 10,4 V20 Q10,21 9,21 H6 Q5,21 5,20Z M14,4 Q14,3 15,3 H18 Q19,3 19,4 V20 Q19,21 18,21 H15 Q14,21 14,20Z"
            }
            "next" => {
                "M3,5 Q3,3.5 5,4.5 L16,11 Q17.5,12 16,13 L5,19.5 Q3,20.5 3,19Z M18,4 H21 V20 H18Z"
            }
            "prev" => {
                "M21,5 Q21,3.5 19,4.5 L8,11 Q6.5,12 8,13 L19,19.5 Q21,20.5 21,19Z M3,4 H6 V20 H3Z"
            }
            "pin" => "M9,3 H15 M9.5,3 L8.5,11 5,14 V16 H19 V14 L15.5,11 14.5,3 M12,16 V22",
            "up" => "M5,15 L12,8 19,15",
            "down" => "M5,9 L12,16 19,9",
            "gear" => {
                "M9.6,2.4 L14.4,2.4 15.1,5.1 16.9,6.1 19.7,5.5 22,9.5 20,11.3 20,13 22,15 19.7,19 16.9,18.3 15,19.4 14.4,22 9.6,22 9,19.4 7.1,18.3 4.3,19 2,15 4,13 4,11.3 2,9.5 4.3,5.5 7.1,6.1 8.9,5.1Z M15.4,12.2 A3.4,3.4 0 1 1 8.6,12.2 A3.4,3.4 0 1 1 15.4,12.2Z"
            }
            "music" => {
                "M9,17 V5 L20,3 V15 M9,9 L20,7 M9,17 A3.4,3.1 0 1 1 2.2,17 A3.4,3.1 0 1 1 9,17 M20,15 A3.4,3.1 0 1 1 13.2,15 A3.4,3.1 0 1 1 20,15"
            }
            "timer" => {
                "M20.5,13.3 A8.5,8.5 0 1 1 3.5,13.3 A8.5,8.5 0 1 1 20.5,13.3 M9,1.8 H15 M12,2 V4 M12,13.3 L15,9 M18,7 L20,5"
            }
            "folder" => {
                "M2,7 Q2,4 5,4 H9 L12,7 H19 Q22,7 22,10 V17 Q22,20 19,20 H5 Q2,20 2,17 Z M3,10 H21"
            }
            "volume" => "M3,9 H7 L12,5 V19 L7,15 H3Z M16,9 Q19,12 16,15 M19,5.8 Q25,12 19,18.2",
            "mute" => "M3,9 H7 L12,5 V19 L7,15 H3Z M16,10 L21,15 M16,15 L21,10",
            "reset" => "M4,10 A8.5,8.5 0 1 1 6,18 M4,4 V10 H10",
            "plus" => "M5,12 H19 M12,5 V19",
            "minus" => "M5,12 H19",
            "back" => "M11,5 L4,12 11,19 M4,12 H20",
            "check" => "M4,12 L10,18 20,6",
            "close" => "M6,6 L18,18 M6,18 L18,6",
            "file" => {
                "M13,2 H6 Q4,2 4,4 V20 Q4,22 6,22 H18 Q20,22 20,20 V9Z M13,2 V9 H20 M8,14 H16 M8,17 H14"
            }
            "bolt" => "M14,2 L4,13 H11 L10,22 20,10 H13Z",
            "phone" => {
                "M5,3 H9 L10,8 8,10 Q10,14 14,16 L16,14 21,15 V19 Q21,21 19,21 C11,21 3,13 3,5Z"
            }
            "mic" => {
                "M8,6 A4,4 0 1 1 16,6 V11 A4,4 0 1 1 8,11 Z M4,10 A8,8 0 0 0 20,10 M12,18 V22 M9,22 H15"
            }
            "bell" => "M12,3 Q5,3 5,11 L3,17 H21 L19,11 Q19,3 12,3 M10,20 Q12,23 14,20",
            "power" => "M12,2 V12 M6,5 A9,9 0 1 0 18,5",
            "drop" => "M12,2 V15 M7,10 L12,15 17,10 M3,14 V18 Q3,21 6,21 H18 Q21,21 21,18 V14",
            "pulse" => "M2,12 H6 L10,3 L14,21 L18,12 H22",
            _ => return Image::default(),
        };
        let solid = matches!(key, "play" | "pause" | "next" | "prev" | "bolt");
        let colour = if solid {
            r#"fill="white" stroke="none""#
        } else {
            r#"fill="none" stroke="white""#
        };
        let weight = if key == "more" { 3.4 } else { 1.85 };
        let svg = format!(
            r#"<svg xmlns="http://www.w3.org/2000/svg" width="72" height="72" viewBox="0 0 24 24"><path d="{path}" {colour} stroke-width="{weight}" stroke-linecap="round" stroke-linejoin="round"/></svg>"#
        );
        let Ok(tree) = resvg::usvg::Tree::from_str(&svg, &Default::default()) else {
            return Image::default();
        };
        let mut pixels = SharedPixelBuffer::<Rgba8Pixel>::new(72, 72);
        let Some(mut map) =
            resvg::tiny_skia::PixmapMut::from_bytes(pixels.make_mut_bytes(), 72, 72)
        else {
            return Image::default();
        };
        resvg::render(&tree, Default::default(), &mut map);
        let img = Image::from_rgba8_premultiplied(pixels);
        self.0.insert(key.to_string(), img.clone());
        img
    }
}
