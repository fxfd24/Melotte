fn main() {
    // Slint 1.15 still gates StyledText. Keep this opt-in local to the client.
    println!("cargo:rustc-env=SLINT_ENABLE_EXPERIMENTAL_FEATURES=1");
    println!("cargo:rerun-if-changed=build.rs");
}
