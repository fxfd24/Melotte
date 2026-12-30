#!/usr/bin/env bash
# The fake model emits command-like text. Only the user's question may be
# copied to the Actions draft, and no application is allowed to receive it.
set -euo pipefail
cd "$(dirname "$0")/.."
if [[ -z "${ORBIT_BIN:-}" ]]; then cargo build --locked; fi
for mode in original decline answer; do
    tests/isolated.sh --loopback tests/fixtures/gtk.sh single bash -s "$mode" <<'LAB'
source tests/fixtures/lab.sh
/usr/bin/python3 tests/fixtures/ollama.py &
wait_for test -f "$HOME/listening"
gdbus call --session --dest org.a11y.Bus --object-path /org/a11y/bus \
    --method org.freedesktop.DBus.Properties.Set org.a11y.Status ScreenReaderEnabled '<true>'
echo '{"brain":"ollama:qwen3.5:4b","met_orbi":true,"motion":false,"performance":"Full"}' >"$profile"
start_client
wait_for active
question='Можешь открыть окно в программе?'
if [[ "$1" == decline ]]; then question="Только расскажи, $question"; fi
submit "$question"
wait_for test -s "$HOME/request-1.json"
sleep 1.7
snapshot "handoff-$1"
inspect() { /usr/bin/python3 tests/fixtures/accessibility.py "$pid" "$1"; }
if [[ "$1" == decline ]]; then
    inspect no-offer
else
    inspect offer
fi
clipboard_is() {
    printf 'empty' | xclip -selection clipboard
    tap 143 430
    xdotool key Ctrl+a Ctrl+c
    sleep .25
    [[ $(xclip -selection clipboard -o) == "$1" ]]
}
case "$1" in
    original)
        draft='Мой текст'
        paste "$draft"
        tap 148 267
        snapshot guarded-draft
        clipboard_is "$draft"
        xdotool key BackSpace
        tap 148 267
        snapshot moved-draft
        clipboard_is "$question"
        inspect no-offer
        [[ ! -e "$HOME/request-2.json" ]];;
    answer)
        submit 'да'
        wait_for test -s "$HOME/request-2.json"
        /usr/bin/python3 - "$HOME/request-2.json" <<'PY'
import json
import sys
with open(sys.argv[1]) as f:
    assert json.load(f)["messages"][-1] == {"role": "user", "content": "да"}
PY
        inspect no-offer
        tap 291 471
        wait_for test -e "$HOME/cancel-2";;
    decline)
        [[ ! -e "$HOME/request-2.json" ]];;
esac
geometry 335x513
if grep -Eq '^(local attempt|draft)' "$HOME/app.log"; then exit 1; fi
echo "Question handoff · $1 OK"
LAB
done
