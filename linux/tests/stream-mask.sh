#!/usr/bin/env bash
# Never uses the person's X display, OBS or real data.
set -euo pipefail
cd "$(dirname "$0")/.."
if [[ -z "${ORBIT_BIN:-}" ]]; then cargo build --locked; fi
tests/isolated.sh tests/fixtures/gtk.sh shield bash <<'LAB'
source tests/fixtures/lab.sh
if [[ -n "${ORBIT_OCR_FIXTURES:-}" ]]; then export TESSDATA_PREFIX=$ORBIT_OCR_FIXTURES; fi
echo '{"met_orbi":true,"motion":false}' >"$profile"
start_client
wait_for active
xdotool key Ctrl+comma
sleep .33
tap 156 139
center=$(timeout 8 xdotool search --all --onlyvisible --sync --pid "$pid" --name '^Atleyra .' | head -1)
sleep .45
shot() { snapshot "$1" "$center"; }
in_output() {
    output=$(xdotool getactivewindow)
    [[ $(xdotool getwindowname "$output") == 'Orbit — Эфир' ]]
}
open_output() {
    tap 355 570 "$center"
    sleep .15
    xdotool key Return
    wait_for in_output
    sleep .5
}
frame() { import -window "$output" "$HOME/frame.png"; }
pixel() { convert "$HOME/frame.png" -format "%[hex:p{$1,$2}]" info:; }
hidden() {
    frame
    [[ $(convert "$HOME/frame.png" -crop 800x170+0+0 -format %k info:) == 1 ]] &&
        [[ $(pixel 120 80) == 060A11 ]]
}
tap 595 287 "$center"
sleep 1
shot example
xdotool mousemove --window "$center" 630 224 mousedown 1 mousemove --window "$center" 741 323 sleep .18 mouseup 1
sleep .65
shot example-extra
open_output
frame
snapshot on-air "$output"
# Dark cover over both the email in the example and the extra hand-drawn box.
[[ $(pixel 140 238) == 0C111A && $(pixel 622 280) == 0C111A ]]
xdotool key Ctrl+Alt+h
wait_for hidden
snapshot air-paused "$output"
xdotool key Escape
sleep .4
shot after-air
echo 'Example + automatic/manual masks + separate output + emergency hide passed'
data=/usr/share/tesseract-ocr/5/tessdata
if [[ -n "${TESSDATA_PREFIX:-}" ]]; then data=$TESSDATA_PREFIX; fi
if [[ ! -s "$data/eng.traineddata" || ! -s "$data/rus.traineddata" ]]; then
    echo 'Skipped live GTK fixture. Tesseract 5 rus+eng required.'
    exit 0
fi
tap 350 287 "$center"
shot choose-window
tap 430 334 "$center"
shot approve-capture
xdotool key Return
sleep 2
shot real-preview
open_output
masked_gtk() {
    frame
    [[ $(pixel 400 88) == 0C111A && $(pixel 400 179) == 0C111A ]]
}
wait_for masked_gtk
snapshot gtk-air "$output"
# With no text left, the last good frame must disappear. A fresh, checked
# frame may return only while the same source is still authorized.
kill -USR1 "$ORBIT_FIXTURE_PID"
wait_for hidden
kill -USR1 "$ORBIT_FIXTURE_PID"
wait_for masked_gtk
xdotool set_window --name 'Other' "$ORBIT_FIXTURE_ID"
wait_for hidden
xdotool set_window --name 'Роман @ Пример' "$ORBIT_FIXTURE_ID"
sleep .7
hidden
xdotool key Escape
echo 'XComposite + Tesseract + highlighted text + empty frame + lost source passed'
LAB
