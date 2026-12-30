#!/usr/bin/env bash
# Run from a checkout. All UI input goes to private X servers via isolated.sh.
set -euo pipefail
cd "$(dirname "$0")/.."
case "${1:-}" in
    ""|--gui) ;;
    *) echo "Usage: tests/check.sh [--gui]" >&2; exit 2;;
esac
for cmd in cargo xvfb-run Xvfb xauth xdotool setxkbmap xrandr xrdb xprop xwininfo xclip openbox xcompmgr \
    import convert dbus-run-session gdbus gsettings gjs gnome-keyring-daemon pulseaudio pactl \
    parec desktop-file-validate ip unshare openssl; do
    command -v "$cmd" >/dev/null || { echo "Missing $cmd. See README.md" >&2; exit 2; }
done
export ORBIT_OCR_FIXTURES=${ORBIT_OCR_FIXTURES:-${TESSDATA_PREFIX:-/usr/share/tesseract-ocr/5/tessdata}}
export OMP_THREAD_LIMIT=2
if [[ -z "${1:-}" ]]; then
    (cd .. && python3 -X utf8 tools/guides.py && python3 -X utf8 tools/verify_catalog.py)
    cargo fmt --all --check
    rust_suite() {
        cargo clippy --locked --workspace --all-targets "$@" -- -D warnings
        cargo test --locked --workspace "$@"
        cargo test --locked --lib -p atleyra-linux "$@" update::tests::signed_manifest_roundtrip -- --ignored --exact
    }
    rust_suite
    rust_suite --features lite
    if [[ -s "$ORBIT_OCR_FIXTURES/rus.traineddata" && -s "$ORBIT_OCR_FIXTURES/eng.traineddata" ]]; then
        cargo test --locked --lib -p atleyra-linux synthetic_text -- --ignored
    else
        echo 'Skipping Tesseract tests. Set ORBIT_OCR_FIXTURES to the directory of rus+eng data.'
    fi
    if [[ -n "${ORBIT_ENGINE_FIXTURES:-}" ]]; then
        tests/engines.sh
    else
        echo 'Skipping engine tests. See ORBIT_ENGINE_FIXTURES in README.md.'
    fi
    bash tests/package.sh
    if [[ -f ../tools/verify_linux.py ]]; then
        python3 ../tools/verify_linux.py target/packages "$(cat ../VERSION)"
    fi
fi
export ORBIT_BIN=$PWD/target/test/Atleyra
[[ -x "$ORBIT_BIN" && -x "$ORBIT_BIN-Lite" ]] || { echo 'Run tests/build-pair.sh first' >&2; exit 2; }
for name in install-roundtrip x11-smoke window-lab accessibility reading desktop widgets file-shelf \
    music-hover voice private-skills profile-compat catalog weather local-conversation handoff shortcuts planner task-review \
    access-lab stream-mask lite; do
    echo "== $name =="
    "tests/$name.sh"
done
if command -v labwc >/dev/null && command -v Xwayland >/dev/null; then
    echo '== XWayland =='
    tests/xwayland.sh
else
    echo 'Skipping XWayland. Install labwc and xwayland to enable the headless Wayland test.'
fi
echo '== standalone Lite =='
ORBIT_BIN="$ORBIT_BIN-Lite" tests/lite.sh
python3 tests/idle.py "$ORBIT_BIN"
python3 tests/idle.py "$ORBIT_BIN-Lite"
echo 'Atleyra Linux checks completed.'
