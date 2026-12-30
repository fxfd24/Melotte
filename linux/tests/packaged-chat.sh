#!/usr/bin/env bash
# Run the actual ELF destined for the release, never the installed desktop.
set -euo pipefail
source tests/fixtures/lab.sh
[[ -n "$ORBIT_BIN" && -x "$binary" ]]
"$binary" --version
echo '{"met_orbi":true,"motion":false,"auto_updates":false}' >"$profile"
start_client --tray
geometry 58x41
timeout 5 xdotool windowfocus --sync "$win"
tap 28 20
geometry 335x513
submit 'верни часы'
submit 'часы'
wait_for grep -q '"Clock"' "$profile"
submit 'Оставь только планету'
submit 'нет'
xdotool key Escape
geometry 133x36
grep -q '"Clock"' "$profile"
stop_client

# The previous refusal must survive restart. Use real Russian XKB key events.
setxkbmap -layout ru
start_client --tray
geometry 133x36
timeout 5 xdotool windowfocus --sync "$win" key Return
geometry 335x513
xdotool key --delay 75 Cyrillic_ka Cyrillic_o Cyrillic_te
xdotool key --delay 85 Ctrl+Cyrillic_ef Ctrl+Cyrillic_es
copied() { [[ $(get_clipboard) == 'кот' ]]; }
wait_for copied
echo 'Packaged island opened, refusal persisted and Ctrl+A/C worked on a Russian keyboard'
