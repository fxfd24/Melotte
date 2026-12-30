//! Tesseract 5 C API. The only input is the selected in-memory frame.
//! Missing dictionaries, unsupported ABI and partial results all fail closed.
use crate::transfer::{Cancel, Result};
use atleyra_core::{
    layout::Area,
    shield::{self, EMPTY, Line},
};
use libloading::Library;
use std::{
    ffi::{CStr, CString, c_char, c_int, c_void},
    path::Path,
    ptr,
    sync::OnceLock,
};

type Handle = *mut c_void;
pub const MISSING: &str = "Нужны libtesseract5, tesseract-ocr-rus и tesseract-ocr-eng.";
const BAD: &str = "Распознавание текста не удалось.";
const DATA: &str = "/usr/share/tesseract-ocr/5/tessdata";
fn data_directory() -> String {
    std::env::var("TESSDATA_PREFIX")
        .ok()
        .filter(|dir| Path::new(dir).is_absolute())
        .unwrap_or_else(|| DATA.into())
}
pub fn installed() -> bool {
    languages(Path::new(&data_directory()))
}
fn languages(p: &Path) -> bool {
    ["rus.traineddata", "eng.traineddata"]
        .iter()
        .all(|n| p.join(n).is_file())
}
// A single global threshold misses light text in a selected row on an
// otherwise white screen. Normalize only strips with a dominant dark fill.
// The temporary luminance plane stays at the exact source resolution.
fn text_plane(rgba: &[u8], width: usize) -> Vec<u8> {
    let mut gray = Vec::with_capacity(rgba.len() / 4);
    for row in rgba.chunks_exact(4 * width) {
        for strip in row.chunks(4 * 96) {
            let start = gray.len();
            let mut shades = [0u8; 32];
            for pixel in strip.chunks_exact(4) {
                let [r, g, b] = [pixel[0], pixel[1], pixel[2]].map(u16::from);
                let luminance = ((77 * r + 150 * g + 29 * b) >> 8) as u8;
                gray.push(luminance);
                shades[usize::from(luminance >> 3)] += 1;
            }
            let band = &mut gray[start..];
            if let Some((index, &count)) = shades.iter().enumerate().max_by_key(|(_, n)| *n)
                && index < 25
                && usize::from(count) * 5 >= band.len() * 2
            {
                let bg = (index as u8) * 8 + 4;
                for v in band {
                    *v = 255 - v.abs_diff(bg).saturating_sub(7).saturating_mul(2);
                }
            }
        }
    }
    gray
}
pub struct Engine {
    handle: Handle,
    library: &'static Library,
    delete: unsafe extern "C" fn(Handle),
    clear: unsafe extern "C" fn(Handle),
}
macro_rules! symbol {
    ($lib:expr,$name:literal,$ty:ty) => {
        *$lib.get::<$ty>($name).map_err(|_| MISSING)?
    };
}
impl Engine {
    pub fn new() -> Result<Self> {
        Self::open(&data_directory())
    }
    pub(crate) fn open(dir: &str) -> Result<Self> {
        if !languages(Path::new(dir)) {
            return Err(MISSING);
        }
        let dir = CString::new(dir).map_err(|_| MISSING)?;
        // SAFETY: all symbols use the signatures in tesseract/capi.h v5.
        // One API instance per engine. Keep the image loaded while native
        // OpenMP workers may still be running after TessBaseAPIDelete.
        static LIBRARY: OnceLock<Library> = OnceLock::new();
        unsafe {
            let library = if let Some(api) = LIBRARY.get() {
                api
            } else {
                let api = Library::new("libtesseract.so.5").map_err(|_| MISSING)?;
                LIBRARY.get_or_init(|| api)
            };
            let create = symbol!(
                library,
                b"TessBaseAPICreate",
                unsafe extern "C" fn() -> Handle
            );
            let delete = symbol!(library, b"TessBaseAPIDelete", unsafe extern "C" fn(Handle));
            let clear = symbol!(library, b"TessBaseAPIClear", unsafe extern "C" fn(Handle));
            let init = symbol!(
                library,
                b"TessBaseAPIInit3",
                unsafe extern "C" fn(Handle, *const c_char, *const c_char) -> c_int
            );
            let mode = symbol!(
                library,
                b"TessBaseAPISetPageSegMode",
                unsafe extern "C" fn(Handle, c_int)
            );
            let set = symbol!(
                library,
                b"TessBaseAPISetVariable",
                unsafe extern "C" fn(Handle, *const c_char, *const c_char) -> c_int
            );
            let handle = create();
            if handle.is_null() {
                return Err(MISSING);
            }
            let engine = Self {
                handle,
                library,
                clear,
                delete,
            };
            if init(handle, dir.as_ptr(), c"rus+eng".as_ptr()) != 0 {
                return Err(MISSING);
            }
            mode(handle, 11); // PSM_SPARSE_TEXT
            set(handle, c"debug_file".as_ptr(), c"/dev/null".as_ptr());
            set(handle, c"classify_enable_learning".as_ptr(), c"0".as_ptr());
            Ok(engine)
        }
    }
    pub fn lines(&mut self, rgba: &[u8], w: i32, h: i32, cancel: &Cancel) -> Result<Vec<Line>> {
        if !shield::dimensions(w, h, false) || rgba.len() != (w * h * 4) as usize {
            return Err(BAD);
        }
        cancel.check()?;
        // SAFETY: rgba is exactly w * h * 4. Tesseract copies the image and
        // all borrowed pointers are consumed before we advance the iterator.
        unsafe {
            let api = self.library;
            let image = symbol!(
                api,
                b"TessBaseAPISetImage",
                unsafe extern "C" fn(Handle, *const u8, c_int, c_int, c_int, c_int)
            );
            let resolution = symbol!(
                api,
                b"TessBaseAPISetSourceResolution",
                unsafe extern "C" fn(Handle, c_int)
            );
            let recognize = symbol!(
                api,
                b"TessBaseAPIRecognize",
                unsafe extern "C" fn(Handle, Handle) -> c_int
            );
            let iterator = symbol!(
                api,
                b"TessBaseAPIGetIterator",
                unsafe extern "C" fn(Handle) -> Handle
            );
            let free_iter = symbol!(
                api,
                b"TessResultIteratorDelete",
                unsafe extern "C" fn(Handle)
            );
            let page = symbol!(
                api,
                b"TessResultIteratorGetPageIteratorConst",
                unsafe extern "C" fn(Handle) -> Handle
            );
            let bounding = symbol!(
                api,
                b"TessPageIteratorBoundingBox",
                unsafe extern "C" fn(
                    Handle,
                    c_int,
                    *mut c_int,
                    *mut c_int,
                    *mut c_int,
                    *mut c_int,
                ) -> c_int
            );
            let next = symbol!(
                api,
                b"TessResultIteratorNext",
                unsafe extern "C" fn(Handle, c_int) -> c_int
            );
            let text = symbol!(
                api,
                b"TessResultIteratorGetUTF8Text",
                unsafe extern "C" fn(Handle, c_int) -> *mut c_char
            );
            let free_text = symbol!(api, b"TessDeleteText", unsafe extern "C" fn(*const c_char));
            let mut plane = text_plane(rgba, w as usize);
            cancel.check()?;
            image(self.handle, plane.as_ptr(), w, h, 1, w);
            plane.fill(0);
            resolution(self.handle, 144);
            if recognize(self.handle, ptr::null_mut()) != 0 {
                (self.clear)(self.handle);
                return Err(BAD);
            }
            let it = iterator(self.handle);
            if it.is_null() {
                (self.clear)(self.handle);
                return Err(EMPTY);
            }
            let result = (|| -> Result<Vec<Line>> {
                let mut lines = vec![];
                const LEVEL: c_int = 2; // RIL_TEXTLINE
                loop {
                    cancel.check()?;
                    let pg = page(it);
                    if pg.is_null() {
                        return Err(BAD);
                    }
                    let (mut x, mut y, mut right, mut bottom) = (0, 0, 0, 0);
                    if bounding(pg, LEVEL, &mut x, &mut y, &mut right, &mut bottom) == 0 {
                        return Err(EMPTY);
                    }
                    if x < 0 || y < 0 || right <= x || bottom <= y || right > w || bottom > h {
                        return Err(BAD);
                    }
                    let ptr = text(it, LEVEL);
                    if ptr.is_null() {
                        return Err(EMPTY);
                    }
                    let value = CStr::from_ptr(ptr).to_str().map(|s| s.trim().to_owned());
                    free_text(ptr);
                    let value = value.map_err(|_| BAD)?;
                    if value.is_empty() || value.len() > 16384 || lines.len() >= 1024 {
                        return Err(BAD);
                    }
                    lines.push(Line {
                        text: value,
                        bounds: Area {
                            left: x,
                            top: y,
                            width: right - x,
                            height: bottom - y,
                        },
                    });
                    if next(it, LEVEL) == 0 {
                        break;
                    }
                }
                Ok(lines)
            })();
            free_iter(it);
            (self.clear)(self.handle);
            result
        }
    }
}
impl Drop for Engine {
    fn drop(&mut self) {
        // SAFETY: we own exactly one non-null instance and the library is live.
        unsafe {
            (self.delete)(self.handle);
        }
    }
}
#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn highlighted_text_keeps_its_coordinates() {
        let mut pixels = [255; 4 * 150 * 2];
        for p in pixels[600..].chunks_exact_mut(4) {
            p.copy_from_slice(&[233, 84, 32, 255]);
        }
        pixels[4 * 77..4 * 78].copy_from_slice(&[20, 20, 20, 255]);
        pixels[4 * 227..4 * 228].fill(255);
        let plane = text_plane(&pixels, 150);
        assert_eq!(plane.len(), 300);
        assert_eq!(&plane[76..79], &[255, 20, 255]);
        assert_eq!(&plane[226..229], &[255, 7, 255]);
    }
    #[test]
    fn no_fallback() {
        assert!(Engine::open("/missing-test-data").is_err());
    }
    #[test]
    #[ignore = "requires Russian and English Tesseract dictionaries in ORBIT_OCR_FIXTURES"]
    fn synthetic_text() {
        let mut e = Engine::open(&std::env::var("ORBIT_OCR_FIXTURES").unwrap()).unwrap();
        let data = crate::capture::example().unwrap().0;
        let lines = e.lines(&data, 960, 540, &Cancel::default()).unwrap();
        assert!(
            lines
                .iter()
                .any(|l| l.text.to_lowercase().contains("email"))
        );
        let frame = shield::Masks::default()
            .render(data, &lines, 960, 540)
            .unwrap();
        assert!(!frame.pixels().is_empty());
        assert!(
            e.lines(&vec![255; 960 * 540 * 4], 960, 540, &Cancel::default())
                .is_err()
        );
    }
}
