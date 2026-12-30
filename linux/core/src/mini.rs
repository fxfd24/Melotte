//! OM01, as embedded by src/Mini.cs. Predictions may suggest a menu, never consent.
use regex::Regex;
use std::{collections::BTreeMap, sync::LazyLock};

struct Mini {
    words: BTreeMap<&'static str, usize>,
    labels: Vec<&'static str>,
    input: Vec<f32>,
    bias: Vec<f32>,
    output: Vec<f32>,
    logits: Vec<f32>,
}

static MINI: LazyLock<Mini> = LazyLock::new(|| {
    // The checked-in model is compiled in. It has no user-controlled path.
    let mut bytes = &include_bytes!("../../../models/orbit-mini.bin")[..];
    assert_eq!(bytes.split_off(..4).unwrap(), b"OM01");
    let mut number =
        || u16::from_le_bytes(bytes.split_off(..2).unwrap().try_into().unwrap()) as usize;
    let (count, hidden, classes) = (number(), number(), number());
    let mut string = || {
        let mut len = 0;
        for shift in (0..35).step_by(7) {
            let b = *bytes.split_off_first().unwrap();
            len |= usize::from(b & 127) << shift;
            if b < 128 {
                break;
            }
        }
        std::str::from_utf8(bytes.split_off(..len).unwrap()).unwrap()
    };
    let words = (0..count).map(|i| (string(), i)).collect();
    let labels = (0..classes).map(|_| string()).collect();
    let mut weights = |n: usize| {
        let scale = f32::from_le_bytes(bytes.split_off(..4).unwrap().try_into().unwrap());
        bytes
            .split_off(..n)
            .unwrap()
            .iter()
            .map(|&v| (v as i8) as f32 * scale)
            .collect()
    };
    let model = Mini {
        words,
        labels,
        input: weights(count * hidden),
        bias: weights(hidden),
        output: weights(hidden * classes),
        logits: weights(classes),
    };
    assert!(bytes.is_empty());
    model
});

pub fn clean(text: &str) -> String {
    static SEP: LazyLock<Regex> = LazyLock::new(|| Regex::new("[^а-яa-z0-9]+").unwrap());
    SEP.replace_all(&text.to_lowercase().replace('ё', "е"), " ")
        .trim()
        .to_owned()
}

// Normalize the command copy for the shared, pre-trained OM01 vocabulary.
// Never feed this back into messages, recipients, skill names or the UI.
pub fn command(text: &str) -> String {
    clean(text)
        .split_whitespace()
        .map(|w| match w {
            "айлби" | "aylbi" | "orbi" => "орби",
            "atleyra" | "атлейра" | "melotte" | "мелотт" => "orbit",
            other => other,
        })
        .collect::<Vec<_>>()
        .join(" ")
}

pub fn ambiguous(text: &str) -> bool {
    static STOP: LazyLock<Regex> = LazyLock::new(|| {
        Regex::new(r"\b(не|нет|никогда|запрещаю|нельзя|кроме|потом|или|а затем|и)\b").unwrap()
    });
    static NUMBER: LazyLock<Regex> = LazyLock::new(|| Regex::new(r"[-−]\s*\d|\d[.,:]\d").unwrap());
    text.encode_utf16().count() > 160 || STOP.is_match(&clean(text)) || NUMBER.is_match(text)
}

pub fn predict(text: &str) -> &'static str {
    if ambiguous(text) {
        return "other";
    }
    static DIGITS: LazyLock<Regex> = LazyLock::new(|| Regex::new("[0-9]+").unwrap());
    let mut features = BTreeMap::new();
    let (mut all, mut known) = (0, 0);
    for token in DIGITS.replace_all(&command(text), "0").split_whitespace() {
        if let Some(&i) = MINI.words.get(token) {
            features.insert(i, 2);
        }
        let chars: Vec<_> = format!("^{token}$").chars().collect();
        for n in [3, 4] {
            for gram in chars.windows(n) {
                all += 1;
                let key = format!(".{}", gram.iter().collect::<String>());
                if let Some(&i) = MINI.words.get(key.as_str()) {
                    features.insert(i, 1);
                    known += 1;
                }
            }
        }
    }
    if features.is_empty() || known * 100 < all * 45 {
        return "other";
    }
    let norm = (features.values().map(|v| v * v).sum::<i32>() as f64).sqrt();
    let mut h = MINI.bias.clone();
    let mut y = MINI.logits.clone();
    let hidden = h.len();
    let classes = y.len();
    for (i, value) in features {
        for (j, a) in h.iter_mut().enumerate() {
            *a += MINI.input[i * hidden + j] * (value as f64 / norm) as f32;
        }
    }
    for (j, a) in h.into_iter().enumerate().filter(|(_, a)| *a > 0.) {
        for (k, b) in y.iter_mut().enumerate() {
            *b += a * MINI.output[j * classes + k];
        }
    }
    let peak = y.iter().copied().fold(f32::NEG_INFINITY, f32::max);
    let confidence = 1. / y.iter().map(|v| f64::from(v - peak).exp()).sum::<f64>();
    if confidence >= 0.7 {
        MINI.labels[y.iter().position(|v| *v == peak).unwrap()]
    } else {
        "other"
    }
}
