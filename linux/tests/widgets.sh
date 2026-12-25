#!/usr/bin/env bash
# No sound device or real media source is needed for these clock checks.
set -euo pipefail
cd "$(dirname "$0")/.."
if [[ -z "${ORBIT_BIN:-}" ]]; then cargo build --locked; fi
tests/isolated.sh bash <<'LAB'
source tests/fixtures/lab.sh
start_wm
gdbus call --session --dest org.a11y.Bus --object-path /org/a11y/bus --method org.freedesktop.DBus.Properties.Set org.a11y.Status ScreenReaderEnabled '<true>'
controls() { /usr/bin/python3 tests/fixtures/accessibility.py "$pid" "$1"; }
echo '{"met_orbi":true,"motion":false,"minutes":180}' >"$profile"
start_client
wait_for active
xdotool key Ctrl+comma
sleep .35
tap 119 74
geometry 335x284
# The X11 size can change before the new panel accepts input.
controls widgets
tap 124 252
controls timer
capture_digits() {
    import -window "$win" "$HOME/frame.png"
    convert "$HOME/frame.png" -crop 205x58+28+81 +repage "rgb:$HOME/$1"
}
tap 271 179
grep -q '"minutes": *180' "$profile"
tap 24 179
wait_for grep -q '"minutes": 179' "$profile"
tap 69 179
wait_for grep -q '"minutes": 5' "$profile"
capture_digits initial
tap 279 110
sleep 1.45
tap 279 110
capture_digits paused
if cmp --silent "$HOME/initial" "$HOME/paused"; then exit 1; fi
sleep 1.2
capture_digits still
cmp "$HOME/paused" "$HOME/still"
snapshot paused-timer
tap 308 179
capture_digits reset
cmp "$HOME/initial" "$HOME/reset"
tap 138 69
controls stopwatch
tap 279 110
sleep .6
tap 227 180
sleep .4
snapshot first-lap
tap 279 110
capture_digits paused-watch
sleep .38
capture_digits paused-check
cmp "$HOME/paused-watch" "$HOME/paused-check"
tap 308 179
capture_digits reset-watch
if cmp --silent "$HOME/paused-watch" "$HOME/reset-watch"; then exit 1; fi
tap 289 253
sleep 1.35
snapshot system
xdotool key Escape
geometry 58x41
echo 'Timer limits, preset, start/pause/reset, lap and system page passed'
LAB
