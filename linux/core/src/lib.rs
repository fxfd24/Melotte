//! Portable state for open-chat and compact-planet. No files or window handles.
pub mod commands;
pub mod dialogue;
pub mod layout;
pub mod markup;
pub mod mini;
pub mod music;
pub mod settings;
pub mod skills;
pub mod stream;
pub mod time;
pub use settings::{Settings, View};

pub mod coach;
pub use coach::{Chat, Menu};

#[cfg(test)]
mod tests {
    use super::*;
    impl Chat {
        fn submit(&mut self, input: &str) {
            self.answer(input, coach::Environment::default());
        }
    }
    #[test]
    fn names_are_aliases_only_in_the_command_copy() {
        for name in ["Айлби", "Aylbi", "Орби", "Orbi"] {
            let input = format!("{name}, оставь только планету");
            let mut chat = Chat::default();
            chat.submit(&input);
            assert_eq!(chat.menu, Menu::Design);
            chat.submit(&format!("Только {name}"));
            assert_eq!(chat.settings.view, View::Planet);
        }
        assert_eq!(mini::clean("Aylbi"), "aylbi");
        assert_eq!(mini::command("Об Atleyra"), "об orbit");
    }
    #[test]
    fn compact_planet() {
        let mut chat = Chat::default();
        for (request, choice, view) in [
            ("Верни часы", "Часы и плеер", View::Clock),
            ("Оставь только планету", "Только Айлби", View::Planet),
            ("Внешний вид", "верни часы", View::Clock),
        ] {
            let before = chat.settings.clone();
            chat.submit(request);
            assert_eq!(chat.menu, Menu::Design);
            assert_eq!(chat.settings, before);
            chat.submit(choice);
            assert_eq!(Settings::decode(&chat.settings.encode()).view, view);
        }
    }
    #[test]
    fn no_stale_consent() {
        for refusal in [
            "нет",
            "не надо",
            "да",
            "часы или планета",
            "нет, верни часы",
            "давай потом",
        ] {
            let mut chat = Chat::default();
            chat.submit("Покажи часы");
            chat.submit(refusal);
            chat.submit("Часы и плеер");
            assert_eq!(chat.settings.view, View::Planet);
        }
    }
    #[test]
    fn invalid_number_does_not_select_an_option() {
        let mut c = Chat::default();
        for answer in ["-3", "−3", "3,5", "3 или 1"] {
            c.submit("Оставь только планету");
            c.submit(answer);
            assert_eq!(c.settings.view, View::Planet);
        }
    }

    #[test]
    fn open_chat() {
        let mut c = Chat::default();
        c.open(true);
        assert_eq!(c.tour, Some(0));
        c.interrupt();
        c.open(true);
        assert_eq!(c.tour, None);
        c.submit("Анимации");
        c.submit("Выключить");
        assert!(!c.settings.motion);
        c.submit("Покажи возможности");
        for i in 0..6 {
            assert_eq!(c.tour, Some(i));
            c.next_step();
        }
        assert_eq!(c.tour, None);
    }
    #[test]
    fn corrupt_settings() {
        for bytes in [b"".as_slice(), b"{", b"{\"view\":0}", b"\xff"] {
            assert_eq!(Settings::decode(bytes), Settings::default());
        }
    }
    #[test]
    fn mini_phrases() {
        for (text, label) in [
            ("оставь только планетку", "design"),
            ("измени вид", "design"),
            ("который час", "time"),
            ("не включай звук", "other"),
            ("таймер -10", "other"),
            ("громкость 3,5", "other"),
            ("пауза или таймер", "other"),
        ] {
            assert_eq!(mini::predict(text), label, "{text}");
        }
        let mut c = Chat::default();
        c.submit("измени вид");
        assert_eq!(c.menu, Menu::Design);
        for text in [
            "напиши про планету",
            "Оставь только планету и верни часы",
            "планета -5",
            "планета".repeat(100).as_str(),
        ] {
            c.submit(text);
            assert_eq!(c.menu, Menu::None);
        }
    }
}
pub mod permit;
pub mod planner;
pub mod shield;
pub mod task;
