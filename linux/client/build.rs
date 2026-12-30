use std::{env, fs, path::PathBuf};

fn main() {
    // Slint 1.15 still gates StyledText. Keep this opt-in local to the client.
    println!("cargo:rustc-env=SLINT_ENABLE_EXPERIMENTAL_FEATURES=1");
    println!("cargo:rerun-if-changed=build.rs");
    println!("cargo:rerun-if-changed=../../VERSION");
    let version = env!("CARGO_PKG_VERSION");
    let expected = fs::read_to_string("../../VERSION").expect("root VERSION");
    // linux/first-window still ships Windows 2.2.1. Use the unmodified
    // Atleyra resources only for this known pair, never for a future mismatch.
    let root = match (expected.trim(), version) {
        (current, package) if current == package => "../..",
        ("2.2.1", "2.3.0") => "../compat/2.3.0",
        _ => panic!("update linux/client/Cargo.toml"),
    };
    let input = format!("{root}/releases/{version}.json");
    println!("cargo:rustc-env=ATLEYRA_NOTES={input}");
    println!("cargo:rerun-if-changed={input}");
    let notes: serde_json::Value =
        serde_json::from_slice(&fs::read(input).expect("release notes")).expect("release JSON");
    assert_eq!(notes["version"], version);
    let mut art = String::from("&[\n");
    let cards = notes["highlights"].as_array().expect("release cards");
    assert!((1..=10).contains(&cards.len()));
    for card in cards {
        let media = card["media"].as_str().expect("media");
        assert!(
            media
                .bytes()
                .all(|c| c.is_ascii_alphanumeric() || b"._-".contains(&c))
                && (media.ends_with(".gif") || media.ends_with(".png")),
            "invalid release artwork filename"
        );
        let suffix = if media.ends_with(".gif") { ".png" } else { "" };
        let file = format!("{media}{suffix}");
        let path = PathBuf::from(root).join("docs").join(&file);
        println!("cargo:rerun-if-changed={}", path.display());
        let meta = fs::symlink_metadata(&path).expect("missing PNG for release card");
        assert!(meta.is_file() && meta.len() > 0);
        art.push_str(&format!(
            "include_bytes!(concat!(env!(\"CARGO_MANIFEST_DIR\"), \"/{root}/docs/{file}\")) as &[u8],\n"
        ));
    }
    art.push(']');
    let out = PathBuf::from(env::var_os("OUT_DIR").unwrap());
    fs::write(out.join("release_art.rs"), art).expect("release artwork index");
}
