#!/usr/bin/env bash
# Inspect roles, names and focus without starting a screen reader or playing sound.
set -euo pipefail
cd "$(dirname "$0")/.."
if [[ -z "${ORBIT_BIN:-}" ]]; then cargo build --locked; fi
tests/isolated.sh bash <<'LAB'
source tests/fixtures/lab.sh
start_wm
gdbus call --session --dest org.a11y.Bus --object-path /org/a11y/bus \
    --method org.freedesktop.DBus.Properties.Set org.a11y.Status ScreenReaderEnabled '<true>'
echo '{"met_orbi":true,"motion":false}' >"$profile"
start_client --tray
inspect() { /usr/bin/python3 tests/fixtures/accessibility.py "$pid" "$1"; }
xdotool windowactivate --sync "$win"
inspect compact
tap 29 20
geometry 335x513
inspect editor
xdotool key Tab
sleep .2
inspect tab
xdotool key Shift+Tab
sleep .2
inspect editor
xdotool key Escape
geometry 58x41
inspect compact
LAB
