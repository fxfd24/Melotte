#!/usr/bin/env bash
# Fullscreen and focus transitions are produced by an isolated GTK window.
set -euo pipefail
cd "$(dirname "$0")/.."
if [[ -z "${ORBIT_BIN:-}" ]]; then cargo build --locked; fi
tests/isolated.sh tests/fixtures/gtk.sh focus bash <<'LAB'
source tests/fixtures/lab.sh
echo '{"met_orbi":true,"hover":true,"face":false}' >"$profile"
start_client --tray
geometry 58x41
other() { xdotool windowactivate --sync "$ORBIT_FIXTURE_ID"; }
other
kill -USR2 "$ORBIT_FIXTURE_PID"
wait_for is_hidden
kill -USR2 "$ORBIT_FIXTURE_PID"
wait_for is_visible
echo 'Fullscreen OK'
xdotool mousemove --window "$win" 28 20
geometry 335x513
wait_for active
tap 237 25
other
sleep .7
geometry 335x513
xdotool windowactivate --sync "$win"
tap 237 25
xdotool mousemove 5 5
other
geometry 58x41
echo 'Hover + pin + losing focus OK'
xdotool key Ctrl+Alt+o
geometry 335x513
wait_for active
xdotool mousemove --window "$win" 322 502 mousedown 1 sleep .14 mousemove_relative -- -125 -175 sleep .34 mouseup 1
geometry 291x383
wait_for grep -q '"height": 450' "$profile"
xdotool mousemove --window "$win" 75 174 keydown Ctrl click --repeat 6 --delay 100 4 keyup Ctrl
wait_for grep -q '"zoom": 160' "$profile"
submit 'Оставь только планету'
snapshot narrow-160
submit нет
xdotool mousemove --window "$win" 278 371 click --repeat 2 --delay 100 1
geometry 335x513
xdotool key Ctrl+0
wait_for grep -q '"zoom": 100' "$profile"
echo 'Resize + zoom + reset OK'
xdotool key Ctrl+comma
sleep .3
tap 154 173
sleep .45
snapshot manual-tour
import -window "$win" "$HOME/frame.png"
sleep 4.7
import -window "$win" "$HOME/after.png"
# The text caret may blink; the six manual pages must not advance.
for shot in frame after; do
    convert "$HOME/$shot.png" -crop 298x140+18+242 +repage "rgb:$HOME/$shot.rgb"
done
cmp "$HOME/frame.rgb" "$HOME/after.rgb"
for _ in {1..6}; do tap 248 361; done
snapshot after-tour
echo 'Manual tour without motion OK'
LAB
