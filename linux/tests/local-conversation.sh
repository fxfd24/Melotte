#!/usr/bin/env bash
# The application cannot access the person's Ollama instance or the Internet.
set -euo pipefail
cd "$(dirname "$0")/.."
if [[ -z "${ORBIT_BIN:-}" ]]; then cargo build --locked; fi
tests/isolated.sh --loopback tests/fixtures/gtk.sh single bash <<'LAB'
source tests/fixtures/lab.sh
/usr/bin/python3 tests/fixtures/ollama.py &
wait_for test -f "$HOME/listening"
echo '{"performance":"Full","met_orbi":true,"motion":false}' >"$profile"
start_client
wait_for active
tap 245 473
snapshot voice-consent
xdotool key Escape
sleep .3
geometry 335x513
tap 80 473
snapshot brain-pick
tap 145 282
snapshot brain-confirm
xdotool key Escape
sleep .3
geometry 335x513
[[ ! -e "$HOME/tags" ]]
[[ -z $(find "$XDG_DATA_HOME" -type f -path '*/orbit/profiles/*/models/*' -print -quit) ]]
tap 80 473
tap 145 282
xdotool key Return
wait_for test -f "$HOME/tags"
wait_for grep -q 'ollama:qwen3.5:4b' "$profile"
geometry 335x513
sleep .3
snapshot local-ready
submit 'Почему небо голубое?'
wait_for test -f "$HOME/request-1.json"
sleep 1.65
snapshot local-reply
# The two list items must both have visible ink. Copy checks the unstyled
# text as well, including a command-looking line that was only a code block.
import -window "$win" "$HOME/reply.png"
convert "$HOME/reply.png" -crop 226x38+30+164 +repage -colorspace Gray -depth 8 "gray:$HOME/ink"
/usr/bin/python3 - "$HOME/ink" <<'PY'
from pathlib import Path
import sys
data = Path(sys.argv[1]).read_bytes()
rows = [sum(v > 145 for v in data[i:i+226]) > 12 for i in range(0, len(data), 226)]
assert sum(rows[:18]) >= 5 and sum(rows[18:]) >= 5, rows
PY
tap 298 130
expected=$(printf 'Цвет неба\n• Свет рассеивается в воздухе.\n• Синий виден лучше.\nостанови таймер')
[[ $(xclip -selection clipboard -o) == "$expected" ]]
submit 'Можешь открыть окно в программе?'
wait_for test -f "$HOME/request-2.json"
grep -q 'Почему небо голубое?' "$HOME/request-2.json"
grep -q 'Свет' "$HOME/request-2.json"
[[ $(grep -o 'Можешь открыть окно в программе?' "$HOME/request-2.json" | wc -l) == 1 ]]
if grep -Eq 'roman@example|Роман @ Пример' "$HOME/request-2.json"; then exit 1; fi
sleep .9
snapshot local-stop
tap 291 471
wait_for test -e "$HOME/cancel-2"
snapshot local-stopped
submit 'Расскажи о рассеянии'
wait_for test -f "$HOME/request-3.json"
xdotool key Ctrl+comma
sleep .3
tap 151 205
geometry 335x417
tap 170 57
center=$(timeout 8 xdotool search --all --onlyvisible --sync --pid "$pid" --name '^Atleyra .' | head -1)
sleep .5
tap 763 273 "$center"
wait_for grep -q '"performance": "Lite"' "$profile"
wait_for test -f "$HOME/cancel-3"
snapshot switched-lite "$center"
xdotool key Escape
sleep .4
xdotool key Ctrl+Alt+o
geometry 335x513
tap 82 474
snapshot lite-choice
xdotool key Escape
sleep .3
submit 'Чем отличается туман?'
sleep .6
[[ ! -e "$HOME/request-4.json" ]]
if grep -Eq '^(local attempt|draft)' "$HOME/app.log"; then exit 1; fi
echo 'Voice offer declined + local server consent + streaming + markup + copy + Stop + switching to Lite passed'
LAB
# Already-approved local server. If its model changes to a remote one,
# a second turn must stop after checking the tag, before any POST.
tests/isolated.sh --loopback tests/fixtures/gtk.sh single bash <<'LAB'
source tests/fixtures/lab.sh
/usr/bin/python3 tests/fixtures/ollama.py &
wait_for test -f "$HOME/listening"
echo '{"brain":"ollama:qwen3.5:4b","met_orbi":true,"motion":false,"performance":"Full"}' >"$profile"
start_client
wait_for active
submit 'Почему небо голубое?'
wait_for test -s "$HOME/request-1.json"
sleep 1.65
rm "$HOME/tags"
touch "$HOME/foreign"
question='Расскажи о рассеянии'
submit "$question"
wait_for test -f "$HOME/tags"
sleep .65
snapshot rejected-remote
[[ ! -e "$HOME/request-2.json" ]]
printf empty | xclip -selection clipboard
xdotool key Ctrl+a Ctrl+c
sleep .3
[[ $(xclip -selection clipboard -o) == "$question" ]]
echo 'A remote Ollama tag received no question or prior history OK'
LAB
