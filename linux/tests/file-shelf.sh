#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
if [[ -z "${ORBIT_BIN:-}" ]]; then cargo build --locked; fi
tests/isolated.sh --loopback bash <<'LAB'
source tests/fixtures/lab.sh
start_wm
export GTK_USE_PORTAL=0 GSK_RENDERER=cairo
log=$HOME/files.log
/usr/bin/python3 tests/fixtures/files.py >"$log" &
fixture=$!
dest=$(timeout 8 xdotool search --all --onlyvisible --sync --pid "$fixture" --name '^Shelf Fixture$' | head -1)
xdotool windowmove "$dest" 20 365
start_client --tray
geometry 58x41
offer_file() {
    xdotool mousemove --window "$dest" 121 51 mousedown 1 sleep .15 \
        mousemove_relative -- 31 16 sleep .15 mousemove --window "$win" 16 15 sleep .25 \
        mousemove --window "$win" 32 19 sleep .25 mouseup 1
}
drag_out() {
    xdotool mousemove --window "$win" 115 99 mousedown 1 sleep .15 \
        mousemove_relative -- 30 16 sleep .2 mousemove --window "$dest" 110 230 sleep .18 \
        mousemove --window "$dest" 151 244 sleep .2
    if [[ "$1" == cancel ]]; then xdotool key Escape; sleep .2; fi
    xdotool mouseup 1
    sleep .32
}
offer_file
geometry 335x284
sleep .7
snapshot shelf
drag_out cancel
if grep -q '^received' "$log"; then exit 1; fi
drag_out drop
wait_for grep -qx received "$log"
tap 302 101
test "$(cat "$HOME/Заметка #3.txt")" == demo
expected=1
if [[ -x /usr/bin/zenity ]]; then
    open_picker() {
        tap 164 161
        dialog=$(timeout 10 xdotool search --onlyvisible --sync --class 'zenity' | head -1)
        xdotool windowactivate --sync "$dialog"
        sleep .35
    }
    closed() { ! xdotool getwindowgeometry "$dialog" >/dev/null 2>&1; }
    open_picker
    xdotool key Escape
    wait_for closed
    sleep .45
    geometry 335x284
    # This button is only available when the shelf is still empty.
    open_picker
    xdotool key Ctrl+l
    sleep .25
    paste "$HOME/Заметка #3.txt"
    sleep .35
    xdotool key Return
    wait_for closed
    sleep .7
    snapshot selected-shelf
    drag_out drop
    expected=2
    twice() { [[ $(grep -c ^received "$log") == 2 ]]; }
    wait_for twice
    tap 223 62
    test "$(cat "$HOME/Заметка #3.txt")" == demo
    echo 'file chooser + cancel + clear OK'
else
    echo 'Skipping file chooser. Install zenity to check the native file dialog.'
fi
offer_file
sleep .7
rm -- "$HOME/Заметка #3.txt"
drag_out drop
[[ $(grep -c ^received "$log") == "$expected" ]]
if grep -q '^unexpected' "$log"; then exit 1; fi
echo 'file shelf OK'
LAB
