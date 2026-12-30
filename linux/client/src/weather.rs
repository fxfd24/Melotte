//! Only the entered city goes to geocoding. The weather request contains city
//! coordinates rounded to two decimals. A lookup can overlap a periodic update.
use atleyra_core::{Settings, View, settings::City};
use serde::Deserialize;
use std::time::Duration;

#[derive(Clone, Debug, PartialEq, Eq)]
pub struct Forecast {
    pub degrees: String,
    pub sky: &'static str,
}

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Search {
    Chat,
    Settings,
}

#[derive(Default)]
pub struct Weather {
    pub choices: Vec<City>,
    pub current: Option<Forecast>,
    pub status: String,
    last: Option<(City, u64)>,
    generation: u64,
    lookup: Option<(u64, Search)>,
    forecast: Option<u64>,
}
impl Weather {
    pub fn searching(&self, source: Search) -> bool {
        self.lookup.is_some_and(|(_, origin)| origin == source)
    }
    pub fn updating(&self) -> bool {
        self.forecast.is_some()
    }
    pub fn hint(&self) -> String {
        if !self.status.is_empty() {
            self.status.clone()
        } else if self.updating() {
            "Обновляю погоду…".into()
        } else if let Some(f) = &self.current {
            if f.sky.is_empty() {
                f.degrees.clone()
            } else {
                format!("{}  ·  {}", f.degrees, f.sky)
            }
        } else if self.last.is_some() {
            "Нет данных о погоде. Повторю через полчаса.".into()
        } else {
            String::new()
        }
    }
    pub fn reset(&mut self) {
        *self = Self {
            generation: self.generation,
            ..Self::default()
        };
    }
    pub fn clear_search(&mut self) {
        self.lookup = None;
        self.choices.clear();
        self.status.clear();
    }
    pub fn search(&mut self, query: &str, source: Search) -> Option<(u64, String)> {
        self.clear_search();
        let q = query.trim();
        if !City::valid_query(q) {
            self.status = "Введи название города от 2 до 62 букв.".into();
            return None;
        }
        self.generation += 1;
        self.lookup = Some((self.generation, source));
        self.status = "Ищу город в Open-Meteo…".into();
        Some((self.generation, q.into()))
    }
    pub fn found(&mut self, g: u64, result: Option<Vec<City>>) -> Option<Search> {
        let (_, source) = self.lookup.filter(|(id, _)| *id == g)?;
        self.lookup = None;
        self.status = match result {
            Some(list) if list.is_empty() => "Город не найден. Уточни название.",
            Some(list) => {
                self.choices = list;
                "Выбери город."
            }
            None => "Нет связи с Open-Meteo. Остальные функции работают.",
        }
        .into();
        Some(source)
    }
    // Both the chat and the settings window only save the selection.
    // The settings observer and the periodic timer share one request gate.
    pub fn select(&mut self, settings: &mut Settings, city: City) {
        self.clear_search();
        settings.city = Some(city);
        settings.view = View::Weather;
    }
    pub fn due(&mut self, s: &Settings, now: u64) -> Option<(u64, City)> {
        if s.view != View::Weather || s.city.is_none() {
            self.last = None;
            self.current = None;
            self.forecast = None;
            return None;
        }
        let c = s.city.as_ref()?;
        if self.last.as_ref().is_some_and(|(prev, t)| {
            c == prev && (self.updating() || now.saturating_sub(*t) < 1_800_000)
        }) {
            return None;
        }
        self.generation += 1;
        self.forecast = Some(self.generation);
        self.last = Some((c.clone(), now));
        self.current = None;
        Some((self.generation, c.clone()))
    }
    pub fn finish(&mut self, g: u64, result: Option<Forecast>) {
        if self.forecast == Some(g) {
            self.forecast = None;
            self.current = result;
        }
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
    fn selecting_a_city_starts_only_one_forecast() {
        let city = City::new("Город", 44.12, 35.12).unwrap();
        for source in [Search::Chat, Search::Settings] {
            let mut w = Weather::default();
            let mut settings = Settings::default();
            let (id, _) = w.search(&city.name, source).unwrap();
            assert_eq!(w.found(id, Some(vec![city.clone()])), Some(source));
            assert!(w.due(&settings, 0).is_none());
            w.select(&mut settings, w.choices[0].clone());
            assert!(w.choices.is_empty());
            assert!(!w.updating());
            let (request, selected) = w.due(&settings, 1).unwrap();
            assert_eq!(selected, city);
            assert!(w.due(&settings, 1).is_none());
            w.finish(request, None);
            w.select(&mut settings, city.clone());
            assert!(w.due(&settings, 2).is_none());
            assert!(w.due(&settings, 1_800_001).is_some());
        }
    }

    #[test]
    fn cancelled_lookup_cannot_replace_the_next_search_or_forecast() {
        let city = City::new("Город", 44.12, 35.12).unwrap();
        let mut w = Weather::default();
        let mut settings = Settings::default();
        w.select(&mut settings, city.clone());
        let (update, _) = w.due(&settings, 0).unwrap();
        let (cancelled, _) = w.search("Казань", Search::Chat).unwrap();
        assert!(w.searching(Search::Chat));
        w.clear_search();
        assert!(!w.searching(Search::Chat));
        let (next, _) = w.search("Город", Search::Settings).unwrap();
        assert_eq!(w.found(cancelled, Some(vec![city.clone()])), None);
        assert!(w.choices.is_empty() && w.searching(Search::Settings));
        let forecast = Forecast {
            degrees: "4°".into(),
            sky: "Ясно",
        };
        w.finish(update, Some(forecast.clone()));
        assert_eq!(w.current, Some(forecast));
        assert!(w.hint().starts_with("Ищу город"));
        assert_eq!(w.found(next, Some(vec![city])), Some(Search::Settings));
        assert_eq!(w.found(next, None), None);
        assert_eq!(w.choices.len(), 1);
        w.clear_search();
        assert_eq!(w.hint(), "4°  ·  Ясно");
        assert!(w.due(&settings, 10).is_none());
    }

    #[test]
    fn opt_in_and_forget() {
        let mut w = Weather::default();
        let mut s = Settings::default();
        assert!(w.due(&s, 0).is_none());
        assert!(
            w.search("https://example.test/", Search::Settings)
                .is_none()
        );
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
