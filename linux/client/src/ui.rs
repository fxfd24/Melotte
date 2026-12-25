slint::slint! {export {Atleyra, Output, Glass, Center, Desk, ShieldView, Story, ModelRow, Dash, Talk, MessageView, Paragraph, Host, Preferences, TrackView, TimerView, RowInfo, Dialog} from "atleyra.slint";}

#[cfg(test)]
mod tests {
    use resvg::{tiny_skia, usvg};

    #[test]
    fn pointer_has_a_white_tip_dark_core_and_open_tail() {
        let data = include_bytes!("ui/aylbi-pointer.svg");
        let tree = usvg::Tree::from_data(data, &usvg::Options::default()).unwrap();
        assert_eq!(tree.size().width(), 48.);
        assert_eq!(tree.size().height(), 48.);
        let mut bitmap = tiny_skia::Pixmap::new(96, 96).unwrap();
        let scale = tiny_skia::Transform::from_scale(2., 2.);
        resvg::render(&tree, scale, &mut bitmap.as_mut());
        let sample = |x: u32, y: u32| bitmap.pixel(x * 2, y * 2).unwrap();
        let tip = sample(10, 10);
        let core = sample(19, 19);
        let glow = sample(7, 8);
        assert!(tip.red() > 220 && tip.alpha() > 240);
        assert!(core.alpha() > 240 && core.red() < 45 && core.blue() > core.red());
        assert!(glow.alpha() > 8 && glow.blue() > glow.red());
        assert!(sample(34, 34).alpha() < 10);
    }
}
