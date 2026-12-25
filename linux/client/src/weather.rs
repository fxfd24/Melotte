//! Only the entered city goes to geocoding. The weather request contains city
//! coordinates rounded to two decimals. The caller cancels stale generations.
use atleyra_core::{Settings, View, settings::City};
use serde::Deserialize;
use std::time::Duration;

#[derive(Clone, Debug, PartialEq, Eq)]
pub struct Forecast {
    pub degrees: String,
    pub sky: &'static str,
}
#[derive(Default)]
pub struct Weather {
    pub choices: Vec<City>,
    pub current: Option<Forecast>,
    pub status: String,
    last: Option<(City, u64)>,
    generation: u64,
    pending: bool,
}
impl Weather {
    pub fn pending(&self) -> bool {
        self.pending
    }
    pub fn reset(&mut self) {
        *self = Self {
            generation: self.generation + 1,
            ..Self::default()
        };
    }
    pub fn search(&mut self, query: &str) -> Option<(u64, String)> {
        self.generation += 1;
        self.choices.clear();
        let q = query.trim();
        if !City::valid_query(q) {
            self.pending = false;
            self.status = "Введи название города от 2 до 62 букв.".into();
            return None;
        }
        self.pending = true;
        self.status = "Ищу город в Open-Meteo…".into();
        Some((self.generation, q.into()))
    }
    pub fn found(&mut self, g: u64, result: Option<Vec<City>>) {
        if g != self.generation {
            return;
        }
        self.pending = false;
        self.status = match result {
            Some(list) if list.is_empty() => "Город не найден. Уточни название.",
            Some(list) => {
                self.choices = list;
                "Выбери город."
            }
            None => "Нет связи с Open-Meteo. Остальные функции работают.",
        }
        .into();
    }
    pub fn due(&mut self, s: &Settings, now: u64) -> Option<(u64, City)> {
        if s.view != View::Weather {
            if self.last.take().is_some() {
                self.current = None;
                self.generation += 1;
                self.pending = false;
            }
            return None;
        }
        let c = s.city.as_ref()?;
        if self.pending
            || self
                .last
                .as_ref()
                .is_some_and(|(prev, t)| c == prev && now.saturating_sub(*t) < 1_800_000)
        {
            return None;
        }
        self.generation += 1;
        self.pending = true;
        self.last = Some((c.clone(), now));
        self.current = None;
        self.status = "Обновляю погоду…".into();
        Some((self.generation, c.clone()))
    }
    pub fn finish(&mut self, g: u64, result: Option<Forecast>) {
        if g != self.generation {
            return;
        }
        self.pending = false;
        self.status = result
            .as_ref()
            .map(|r| format!("{}  ·  {}", r.degrees, r.sky))
            .unwrap_or_else(|| "Нет данных о погоде. Повторю через полчаса.".into());
        self.current = result;
    }
}
fn read(url: &str) -> Option<Vec<u8>> {
    let config = ureq::Agent::config_builder()
        .max_redirects(0)
        .timeout_global(Some(Duration::from_secs(15)))
        .https_only(true)
        .user_agent(concat!("Atleyra/", env!("CARGO_PKG_VERSION")))
        .build();
    let mut res = ureq::Agent::new_with_config(config).get(url).call().ok()?;
    if !res.status().is_success() {
        return None;
    }
    res.body_mut().with_config().limit(65536).read_to_vec().ok()
}
pub fn find(q: &str) -> Option<Vec<City>> {
    if !City::valid_query(q) {
        return None;
    }
    let mut url = url::Url::parse("https://geocoding-api.open-meteo.com/v1/search").ok()?;
    url.query_pairs_mut().extend_pairs([
        ("name", q),
        ("count", "5"),
        ("language", "ru"),
        ("format", "json"),
    ]);
    cities(&read(url.as_str())?)
}
fn cities(bytes: &[u8]) -> Option<Vec<City>> {
    let data: serde_json::Value = serde_json::from_slice(bytes).ok()?;
    Some(
        data.get("results")
            .and_then(|v| v.as_array())
            .into_iter()
            .flatten()
            .filter_map(|v| {
                let name = v["name"].as_str()?.trim();
                if name.is_empty() {
                    return None;
                }
                let mut label = vec![name];
                for field in ["admin1", "country"] {
                    if let Some(text) = v[field].as_str().map(str::trim)
                        && !text.is_empty()
                        && !label.contains(&text)
                    {
                        label.push(text);
                    }
                }
                City::new(
                    &label.join(", "),
                    v["latitude"].as_f64()?,
                    v["longitude"].as_f64()?,
                )
            })
            .take(5)
            .collect(),
    )
}
pub fn forecast(city: &City) -> Option<Forecast> {
    let c = City::new(&city.name, city.latitude, city.longitude)?;
    let url = format!(
        "https://api.open-meteo.com/v1/forecast?latitude={:.2}&longitude={:.2}&current=temperature_2m,weather_code",
        c.latitude, c.longitude
    );
    reading(&read(&url)?)
}
fn reading(bytes: &[u8]) -> Option<Forecast> {
    #[derive(Deserialize)]
    struct Current {
        temperature_2m: f64,
        weather_code: Option<u16>,
    }
    #[derive(Deserialize)]
    struct Reply {
        current: Current,
    }
    let current = serde_json::from_slice::<Reply>(bytes).ok()?.current;
    if !(-100.0..=75.).contains(&current.temperature_2m) {
        return None;
    }
    let sky = match current.weather_code.unwrap_or(999) {
        0 => "Ясно",
        1..=3 => "Облачно",
        45 | 48 => "Туман",
        51..=67 | 80..=82 => "Дождь",
        71..=77 | 85 | 86 => "Снег",
        95..=99 => "Гроза",
        _ => "",
    };
    Some(Forecast {
        degrees: format!("{}°", current.temperature_2m.round() as i32),
        sky,
    })
}
#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn opt_in_and_forget() {
        let mut w = Weather::default();
        let mut s = Settings::default();
        assert!(w.due(&s, 0).is_none());
        assert!(w.search("https://example.test/").is_none());
        let list=cities(br#"{"results":[{"name":"Lab","latitude":180,"longitude":40},{"name":"City","admin1":"City","country":"Test","latitude":30.236,"longitude":10}]}"#).unwrap();
        assert_eq!(list.len(), 1);
        assert_eq!(list[0].latitude, 30.24);
        s.city = list.into_iter().next();
        s.view = View::Weather;
        let (g, _) = w.due(&s, 0).unwrap();
        w.finish(g, None);
        assert!(w.due(&s, 1_799_999).is_none());
        let (g, _) = w.due(&s, 1_800_000).unwrap();
        w.reset();
        let sample = reading(br#"{"current":{"temperature_2m":-4.5,"weather_code":71}}"#).unwrap();
        assert_eq!(sample.degrees, "-5°");
        w.finish(g, Some(sample));
        assert!(w.current.is_none());
        assert!(reading(br#"{"current":{"temperature_2m":101}}"#).is_none());
    }
}
