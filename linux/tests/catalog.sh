#!/usr/bin/env bash
# No external network or real user profile even if a test clicks a wrong button.
set -euo pipefail
cd "$(dirname "$0")/.."
if [[ -z "${ORBIT_BIN:-}" ]]; then cargo build --locked; fi
tests/isolated.sh --loopback bash <<'LAB'
source tests/fixtures/lab.sh
start_wm
echo '{"met_orbi":true,"motion":false,"performance":"Full"}' >"$profile"
start_client
wait_for active
paste 'Мой черновик'
tap 119 246
snapshot tune
xdotool key Ctrl+a Ctrl+c
sleep .25
[[ $(xclip -selection clipboard -o) == 'Мой черновик' ]]
xdotool key BackSpace
submit нет
snapshot tune-declined
xdotool key Ctrl+comma
sleep .4
tap 119 203
geometry 335x417
tap 247 59
wait_for grep -q '"accent": 1' "$profile"
tap 215 101
geometry 394x490
wait_for grep -q '"scale": 100' "$profile"
tap 327 118
geometry 453x564
wait_for grep -q '"scale": 115' "$profile"
tap 207 135
geometry 335x417
wait_for grep -q '"scale": 85' "$profile"
tap 148 364
center=$(timeout 8 xdotool search --all --onlyvisible --sync --pid "$pid" --name '^Atleyra .' | head -1)
/usr/bin/python3 tests/fixtures/first_frame.py "$center"
sleep .5
ctap() { tap "$1" "$2" "$center"; }
shot() { snapshot "$1" "$center"; }
shot catalog
ctap 781 300
shot download-decline
xdotool key Escape
sleep .4
ctap 298 244
paste 'smollm'
shot model-search
ctap 699 244
shot model-disk
ctap 489 244
xdotool key Escape
sleep .4
[[ -z $(find "$XDG_DATA_HOME" -type f -path '*/orbit/profiles/*/models/*' -print -quit) ]]
grep -q '"brain": "mini"' "$profile"
echo 'Draft + refusal + scale + color + model list + no downloads OK'
xdotool key Ctrl+Alt+o
geometry 335x513
xdotool key Ctrl+comma
sleep .25
tap 143 139
center=$(timeout 8 xdotool search --all --onlyvisible --sync --pid "$pid" --name '^Atleyra .' | head -1)
/usr/bin/python3 tests/fixtures/first_frame.py "$center"
sleep .5
ctap 90 325
ctap 765 266
wait_for grep -q '"face": false' "$profile"
ctap 340 384
paste 'Примероград'
ctap 767 380
sleep 1.2
shot offline-city
grep -q '"city": null' "$profile"
ctap 70 462
shot whats-new
ctap 734 138
sleep 1.2
shot unavailable
grep -q '"auto_updates": false' "$profile"
kill -0 "$pid"
echo 'Offline city search and unavailable update leave settings unchanged'
LAB
