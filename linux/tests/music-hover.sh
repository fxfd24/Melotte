#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
if [[ -z "${ORBIT_BIN:-}" ]]; then cargo build --locked; fi
tests/isolated.sh bash <<'LAB'
source tests/fixtures/lab.sh
start_wm
log=$HOME/player.log
/usr/bin/python3 tests/fixtures/player.py >"$log" &
player=$!
wait_for grep -qx ready "$log"
echo '{"met_orbi":true,"motion":false,"music":{"show_track":false,"dwell":1}}' >"$profile"
start_client --tray
geometry 44x44
snapshot disc
xdotool mousemove --window "$win" 22 22
geometry 311x51
sleep 1.2
geometry_is 311x51
[[ $(wc -l <"$log") == 1 ]]
snapshot quick
# Start dwelling, then leave the cover. The skip button must stay put.
xdotool mousemove --window "$win" 196 23 sleep .36 mousemove --window "$win" 106 26 sleep .25 click 1
wait_for grep -qx 'Next 2' "$log"
sleep 1.1
geometry_is 311x51
[[ $(grep -c ^Next "$log") == 1 ]]
tap 65 26
wait_for grep -qx 'PlayPause False' "$log"
xdotool mousemove 3 600
geometry 58x41
xdotool mousemove --window "$win" 22 20
geometry 311x51
sleep .2
xdotool mousemove --window "$win" 66 25 sleep .2 click 1
wait_for grep -qx 'PlayPause True' "$log"
xdotool mousemove --window "$win" 196 26
geometry 335x284
sleep .45
snapshot player
tap 160 116
wait_for grep -q '^Seek ' "$log"
tap 104 161
wait_for grep -qx 'Previous 1' "$log"
xdotool mousemove 3 600 key Escape
geometry 44x44
kill "$player"
geometry 58x41
cat "$log"
echo 'music-hover OK'
LAB
