//! Bounded parser for llama.cpp SSE and Ollama NDJSON. Split UTF-8 bytes,
//! control events and any model-supplied tool_calls never enter command parsing.
use serde_json::Value;

#[derive(Default)]
pub struct Stream {
    pub text: String,
    pub done: bool,
    pending: Vec<u8>,
    total: usize,
    chars: usize,
    truncated: bool,
}
const BROKEN: &str = "Модель прервала ответ. Попробуй короткий запрос.";
type Result<T> = std::result::Result<T, &'static str>;
impl Stream {
    pub fn chunk(&mut self, bytes: &[u8], ollama: bool) -> Result<()> {
        if self.done {
            return Ok(());
        }
        self.total = self.total.checked_add(bytes.len()).ok_or(BROKEN)?;
        if self.total > 4_194_304 {
            return Err(BROKEN);
        }
        for part in bytes.split_inclusive(|c| *c == b'\n') {
            if self.pending.len() + part.len() > 65536 {
                return Err(BROKEN);
            }
            self.pending.extend_from_slice(part);
            if part.ends_with(b"\n") {
                self.line(ollama)?;
                if self.done {
                    break;
                }
            }
        }
        Ok(())
    }
    fn line(&mut self, ollama: bool) -> Result<()> {
        let bytes = std::mem::take(&mut self.pending);
        let mut line = std::str::from_utf8(&bytes).map_err(|_| BROKEN)?.trim();
        if self.done || line.is_empty() {
            return Ok(());
        }
        if !ollama {
            let Some(data) = line.strip_prefix("data:") else {
                return Ok(());
            };
            line = data.trim();
            if line == "[DONE]" {
                self.done = true;
                return Ok(());
            }
        }
        let v: Value = serde_json::from_str(line).map_err(|_| BROKEN)?;
        if !v["error"].is_null() {
            return Err(BROKEN);
        }
        let (part, finish) = if ollama {
            self.done = v["done"] == true;
            (&v["message"], &v["done_reason"])
        } else {
            let c = &v["choices"][0];
            self.done = c["finish_reason"].as_str().is_some_and(|s| !s.is_empty());
            (&c["delta"], &c["finish_reason"])
        };
        self.truncated = finish == "length";
        if let Some(s) = part["content"].as_str() {
            self.chars += s.chars().count();
            if self.chars > 16_000 {
                return Err("Слишком длинный ответ. Уточни вопрос.");
            }
            self.text.extend(s.chars().filter(|c| *c != '\0'));
        }
        Ok(())
    }
    pub fn finish(mut self, ollama: bool) -> Result<String> {
        self.line(ollama)?;
        if !self.done {
            return Err("Оборван поток модели.");
        }
        if self.text.trim().is_empty() {
            return Err("Модель вернула пустой ответ.");
        }
        let mut text = self.text.trim().to_owned();
        if self.truncated {
            text.push_str("\n\nДостигнут предел ответа. Напиши «Продолжи».");
        }
        Ok(text)
    }
}
#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn sse_and_ndjson() {
        let sample = "event: ping\r\ndata: {\"choices\":[{\"delta\":{\"content\":\"Привет\"}}]}\n\ndata: [DONE]\n\n";
        let mut s = Stream::default();
        for part in sample.as_bytes().chunks(1) {
            s.chunk(part, false).unwrap();
        }
        assert_eq!(s.finish(false).unwrap(), "Привет");
        let mut s = Stream::default();
        s.chunk(
            br#"{"message":{"content":"hi"},"done":true,"done_reason":"length"}"#,
            true,
        )
        .unwrap();
        assert!(s.finish(true).unwrap().starts_with("hi\n\n"));
    }
    #[test]
    fn rejects_incomplete_and_tools() {
        let mut s = Stream::default();
        s.chunk(br#"{"message":{"content":"no"}}"#, true).unwrap();
        assert!(s.finish(true).is_err());
        let mut s = Stream::default();
        s.chunk(br#"{"message":{"tool_calls":[{}]},"done":true}"#, true)
            .unwrap();
        assert!(s.finish(true).is_err());
        assert!(Stream::default().chunk(&vec![1; 65537], false).is_err());
    }
}
