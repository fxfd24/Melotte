//! Profile data only. Drafts, observations, chat messages and permissions never enter this file.
use crate::layout::Layout;
use serde::{Deserialize, Serialize};

#[derive(Clone, Copy, Debug, Default, PartialEq, Eq, Serialize, Deserialize)]
pub enum View {
    #[default]
    Planet,
    Clock,
    Weather,
}

#[derive(Clone, Copy, Debug, Default, PartialEq, Eq, Serialize, Deserialize)]
pub enum Performance {
    #[default]
    Auto,
    Lite,
    Full,
}
impl Performance {
    pub fn lite(self, forced: bool, small: bool) -> bool {
        forced || self == Self::Lite || (self == Self::Auto && small)
    }
}

#[derive(Clone, Debug, PartialEq, Serialize, Deserialize)]
pub struct City {
    pub name: String,
    pub latitude: f64,
    pub longitude: f64,
}
impl City {
    pub fn new(name: &str, latitude: f64, longitude: f64) -> Option<Self> {
        if !(-90.0..=90.0).contains(&latitude)
            || !(-180.0..=180.0).contains(&longitude)
            || name.trim().is_empty()
            || name.chars().count() > 116
            || name.chars().any(char::is_control)
        {
            return None;
        }
        Some(Self {
            name: name.trim().into(),
            latitude: (latitude * 100.).round() / 100.,
            longitude: (longitude * 100.).round() / 100.,
        })
    }
    pub fn valid_query(query: &str) -> bool {
        let q = query.trim();
        (2..=62).contains(&q.chars().count())
            && q.chars().next().is_some_and(char::is_alphabetic)
            && q.chars()
                .all(|c| c.is_alphabetic() || matches!(c, ' ' | '-' | '\'' | '.' | '’'))
    }
}

#[derive(Clone, Copy, Debug, Default, PartialEq, Eq, Serialize, Deserialize)]
pub enum Look {
    #[default]
    Circle,
    Wave,
    Line,
    Normal,
}
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq, Serialize, Deserialize)]
pub enum Cover {
    #[default]
    Art,
    Vinyl,
    // Keep the shared profile readable if the user reopens the Orbit build.
    #[serde(rename = "Orbi", alias = "Aylbi")]
    Aylbi,
}

#[derive(Clone, Debug, PartialEq, Serialize, Deserialize)]
#[serde(default)]
pub struct Music {
    pub look: Look,
    pub cover: Cover,
    pub quick: bool,
    pub show_track: bool,
    pub hover_title: bool,
    pub keep_paused: bool,
    pub dwell: usize,
    pub intro: usize,
}
impl Default for Music {
    fn default() -> Self {
        Self {
            look: Look::Circle,
            cover: Cover::Art,
            quick: true,
            show_track: true,
            hover_title: false,
            keep_paused: false,
            dwell: 1,
            intro: 1,
        }
    }
}
impl Music {
    pub fn hold_ms(&self) -> u64 {
        [500, 900, 1500, 0][self.dwell.min(3)]
    }
    pub fn intro_ms(&self) -> u64 {
        [2000, 4000, 6000][self.intro.min(2)]
    }
}

#[derive(Clone, Debug, PartialEq, Serialize, Deserialize)]
#[serde(default)]
pub struct Settings {
    pub view: View,
    pub motion: bool,
    pub met_orbi: bool,
    pub face: bool,
    pub performance: Performance,
    pub layout: Layout,
    pub accent: usize,
    pub hover: bool,
    pub fullscreen: bool,
    pub show_volume: bool,
    pub music: Music,
    pub minutes: u16,
    pub city: Option<City>,
    pub private: bool,
    pub notices: bool,
    pub brain: String,
    pub learn_skills: bool,
    pub save_chats: bool,
    pub auto_updates: bool,
    pub skip_version: String,
}

impl Default for Settings {
    fn default() -> Self {
        Self {
            view: View::Planet,
            motion: true,
            met_orbi: false,
            face: true,
            performance: Performance::Auto,
            layout: Layout::default(),
            accent: 0,
            hover: false,
            fullscreen: true,
            show_volume: true,
            music: Music::default(),
            minutes: 25,
            city: None,
            private: true,
            notices: false,
            brain: "mini".into(),
            learn_skills: true,
            save_chats: false,
            // No published Linux channel yet. Checking GitHub is opt-in in test packages.
            auto_updates: false,
            skip_version: String::new(),
        }
    }
}

impl Settings {
    pub fn decode(data: &[u8]) -> Self {
        if data.len() > 65536 {
            return Self::default();
        }
        let mut s: Self = serde_json::from_slice(data).unwrap_or_default();
        s.layout.validate();
        if s.accent > 3 {
            s.accent = 0;
        }
        if s.music.dwell > 3 {
            s.music.dwell = 1;
        }
        if s.music.intro > 2 {
            s.music.intro = 1;
        }
        s.minutes = s.minutes.clamp(1, 180);
        s.city = s
            .city
            .and_then(|c| City::new(&c.name, c.latitude, c.longitude));
        if s.view == View::Weather && s.city.is_none() {
            s.view = View::Planet;
        }
        if s.brain.is_empty() || s.brain.len() > 160 || s.brain.chars().any(char::is_control) {
            s.brain = "mini".into();
        }
        if s.skip_version.len() > 24 {
            s.skip_version.clear();
        }
        s
    }
    pub fn encode(&self) -> Vec<u8> {
        serde_json::to_vec_pretty(self).expect("profile has only JSON primitives")
    }
    pub fn preset(&mut self, work: bool) {
        self.layout.scale = 85;
        self.layout.dock(1., true);
        self.view = View::Planet;
        self.hover = work;
        self.private = true;
        if !work {
            self.show_volume = false;
            self.music.show_track = false;
            self.music.hover_title = false;
            self.music.keep_paused = false;
            self.music.look = Look::Normal;
        }
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn both_planet_names_roundtrip_without_discarding_older_settings() {
        for name in ["Orbi", "Aylbi"] {
            let json = format!(
                r#"{{"music":{{"cover":"{name}"}},"met_orbi":true,"view":"Clock","learn_skills":false}}"#
            );
            let prefs = Settings::decode(json.as_bytes());
            assert_eq!(prefs.music.cover, Cover::Aylbi);
            assert!(prefs.met_orbi && !prefs.learn_skills);
            assert_eq!(prefs.view, View::Clock);
            assert_eq!(Settings::decode(&prefs.encode()), prefs);
            let value: serde_json::Value = serde_json::from_slice(&prefs.encode()).unwrap();
            assert_eq!(value["music"]["cover"], "Orbi");
        }
    }
    #[test]
    fn upgrades_preserve_refusals() {
        let prefs=Settings::decode(br#"{"view":"Clock","met_orbi":true,"motion":false,"learn_skills":false,"scale":700,"minutes":0}"#);
        assert!(prefs.met_orbi && !prefs.motion && !prefs.learn_skills);
        assert_eq!(prefs.minutes, 1);
        assert_eq!(prefs.layout.scale, 85);
        assert_eq!(Settings::decode(&prefs.encode()), prefs);
    }
    #[test]
    fn weather_needs_a_city() {
        assert!(City::valid_query("Санкт-Петербург"));
        assert!(!City::valid_query("https://test"));
        assert!(City::new("Город", 92., 100.).is_none());
        assert_eq!(City::new("Город", 1.244, 2.).unwrap().latitude, 1.24);
        assert_eq!(
            Settings::decode(br#"{"view":"Weather"}"#).view,
            View::Planet
        );
    }
    #[test]
    fn forced_lite_never_loads_big_models() {
        assert!(Performance::Full.lite(true, false));
        assert!(Performance::Auto.lite(false, true));
        assert!(!Performance::Full.lite(false, true));
    }
}
