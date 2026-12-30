//! These opt-in checks are run exclusively by tests/access-lab.sh.
use crate::{
    access::Access,
    capture,
    desktop::Desktop,
    ocr::Engine,
    target::{self, Guard},
    transfer::Cancel,
};
use atleyra_core::permit::{Bound, Op, PROTECTED, Permit};
use std::time::Duration;

#[test]
#[ignore = "new Xvfb, private D-Bus, Openbox and GTK fixture only"]
fn selected_gtk_window() {
    assert_eq!(std::env::var("ORBIT_TEST_X11").as_deref(), Ok("1"));
    let expected: u32 = std::env::var("ORBIT_FIXTURE_PID").unwrap().parse().unwrap();
    let xid: u32 = std::env::var("ORBIT_FIXTURE_ID").unwrap().parse().unwrap();
    let mode = std::env::var("ORBIT_FIXTURE_MODE").unwrap();
    let name = std::fs::read(format!("/proc/{expected}/cmdline")).unwrap();
    assert!(
        name.split(|b| *b == 0)
            .any(|s| s == b"tests/fixtures/window.py")
    );
    let d = Desktop::new().unwrap();
    let targets = target::list(&d, false, true).unwrap();
    let chosen = targets
        .iter()
        .find(|t| t.pid == expected && t.id == xid && t.title == "Роман @ Пример")
        .unwrap();
    let bound = Bound {
        window: xid,
        pid: expected,
        started: chosen.start,
        request: "Отправь в чат «Роман» сообщение «Встречаемся в пять?»".into(),
        brain: "lab".into(),
    };
    let cancel = Cancel::default();
    let mut guard = Guard::new(chosen).unwrap();
    guard.active(&[]).unwrap();
    if mode == "focus" {
        // Simulate the intermediate value Openbox can publish on our private
        // Xvfb server, without relying on winning a race between X requests.
        use x11rb::{
            protocol::xproto::{AtomEnum, ConnectionExt, PropMode},
            wrapper::ConnectionExt as _,
        };
        let property = d.atom("_NET_ACTIVE_WINDOW").unwrap();
        let set_focus = |id| {
            d.conn
                .change_property32(PropMode::REPLACE, d.root, property, AtomEnum::WINDOW, &[id])
                .unwrap()
                .check()
                .unwrap();
        };
        let mut strict = Guard::new(chosen).unwrap();
        set_focus(0);
        assert!(!guard.activation_ready(&[]).unwrap());
        assert_eq!(strict.active(&[]), Err(target::FOCUS));
        set_focus(xid);
        assert!(guard.activation_ready(&[]).unwrap());
        assert!(strict.active(&[]).is_err());
        let mut missing = Guard::new(chosen).unwrap();
        d.conn
            .delete_property(d.root, property)
            .unwrap()
            .check()
            .unwrap();
        assert_eq!(missing.activation_ready(&[]), Err(target::FOCUS));
        set_focus(d.root);
        assert_eq!(guard.activation_ready(&[]), Err(target::FOCUS));
        set_focus(xid);
        assert!(guard.active(&[]).is_err());
        return;
    }
    if mode == "title" {
        std::thread::sleep(Duration::from_secs(2));
        assert!(guard.validate().is_err());
        return;
    }
    let mut access = Access::connect(&mut guard, &cancel).unwrap();
    let mut grant = Permit::new(bound.clone()).unwrap();
    let view = access.snapshot(&mut guard, &bound, &cancel);
    if mode == "password" {
        assert_eq!(view.unwrap_err(), PROTECTED);
        return;
    }
    let scene = view.unwrap();
    let pending = grant.message_step(&scene);
    if mode == "duplicate" {
        assert!(pending.is_err());
        return;
    }
    if mode == "capture" {
        let mut engine = Engine::open(&std::env::var("ORBIT_OCR_FIXTURES").unwrap()).unwrap();
        let lines = capture::read_window(chosen, &mut engine, &cancel).unwrap();
        assert!(
            lines
                .iter()
                .any(|l| l.text.to_lowercase().contains("email"))
        );
        return;
    }
    assert_eq!(mode, "single");
    let draft = pending.unwrap();
    assert!(matches!(draft, Op::Type(..)));
    access.focus(draft.control().unwrap()).unwrap();
    std::thread::sleep(Duration::from_millis(40));
    let scene = access.snapshot(&mut guard, &bound, &cancel).unwrap();
    grant.consume(&draft, &scene, false).unwrap();
    access.perform(&draft, &mut guard, &cancel).unwrap();
    std::thread::sleep(Duration::from_millis(130));
    let next = access.snapshot(&mut guard, &bound, &cancel).unwrap();
    let confirm = grant.message_step(&next).unwrap();
    assert!(matches!(
        confirm,
        Op::Send {
            button: Some(_),
            ..
        }
    ));
    assert!(grant.consume(&confirm, &next, false).is_err());
    grant.consume(&confirm, &next, true).unwrap();
    access.perform(&confirm, &mut guard, &cancel).unwrap();
    assert!(grant.consume(&confirm, &next, true).is_err());
    std::thread::sleep(Duration::from_millis(200));
    let end = access.snapshot(&mut guard, &bound, &cancel).unwrap();
    assert!(end.unique(|x| x.composer()).unwrap().value.is_empty());
}
