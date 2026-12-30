#!/usr/bin/env bash
# The scroll-to-latest button should remain available while reading old
# messages, even after the text wraps differently or the window moves.
set -euo pipefail
cd "$(dirname "$0")/.."
if [[ -z "${ORBIT_BIN:-}" ]]; then cargo build --locked; fi
tests/isolated.sh bash <<'LAB'
source tests/fixtures/lab.sh
start_wm
gdbus call --session --dest org.a11y.Bus --object-path /org/a11y/bus \
    --method org.freedesktop.DBus.Properties.Set org.a11y.Status ScreenReaderEnabled '<true>'
echo '{"met_orbi":true,"motion":false}' >"$profile"
start_client
wait_for active
inspect() { /usr/bin/python3 tests/fixtures/accessibility.py "$pid" "$1"; }
for _ in 1 2 3; do
    submit 'Оставь только планету'
    submit 'нет'
done
inspect bottom
xdotool key Page_Up Page_Up
sleep .35
inspect reading
snapshot reading
draft='Сохрани этот фрагмент текста'
paste "$draft"
xdotool key Ctrl+a
xdotool mousemove --window "$win" 60 22 mousedown 1 sleep .17 \
    mousemove_relative -- 108 80 sleep .25 mouseup 1
wait_for grep -q '"floating": true' "$profile"
inspect reading
xdotool mousemove --window "$win" 122 210 keydown Ctrl click --repeat 6 --delay 100 4 keyup Ctrl
wait_for grep -q '"zoom": 160' "$profile"
inspect reading
snapshot reading-zoom
# Moving right moved the resize handle to the bottom left.
xdotool mousemove --window "$win" 12 502 mousedown 1 sleep .15 \
    mousemove_relative -- 65 -144 sleep .3 mouseup 1
geometry 291x383
inspect reading
snapshot reading-small
printf 'empty' | xclip -selection clipboard
xdotool key Ctrl+c
sleep .24
[[ $(xclip -selection clipboard -o) == "$draft" ]]
xdotool key --repeat 36 --delay 12 Page_Down
inspect bottom
echo 'Reading position, selected draft and return to the bottom OK'
LAB

# Match the editing shortcuts by their physical keys with an actual XKB layout.
# Do not synthesize Cyrillic by pasting text from the clipboard.
tests/isolated.sh --loopback bash <<'LAB'
source tests/fixtures/lab.sh
start_wm
setxkbmap -layout ru
echo '{"met_orbi":true,"motion":false,"auto_updates":false}' >"$profile"
start_client
wait_for active
draft='который час'
copied() { [[ $(get_clipboard) == "$draft" ]]; }
select_copy() {
    xdotool key --delay 70 Ctrl+Cyrillic_ef Ctrl+Cyrillic_es
    sleep .25
}
printf reset | xclip -selection clipboard
xdotool key --delay 70 Cyrillic_ka Cyrillic_o Cyrillic_te Cyrillic_o Cyrillic_er Cyrillic_yeru \
    Cyrillic_shorti space Cyrillic_che Cyrillic_a Cyrillic_es
select_copy
wait_for copied
printf reset | xclip -selection clipboard
xdotool key Ctrl+Cyrillic_che
wait_for copied
xdotool key --delay 90 Ctrl+Cyrillic_em Ctrl+Cyrillic_ya
sleep .35
printf reset | xclip -selection clipboard
select_copy
[[ $(get_clipboard) == reset ]]
xdotool key Ctrl+Shift+Cyrillic_ya
select_copy
wait_for copied
snapshot russian-draft
xdotool key Return
sleep .5
snapshot russian-answer
echo 'Russian input, select, copy, cut, paste, undo and redo OK'
LAB
