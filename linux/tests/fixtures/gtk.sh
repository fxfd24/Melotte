#!/bin/bash
set -eu
openbox >"$HOME/wm.log" 2>&1 &
wm=$!
export GTK_MODULES=atk-bridge
/usr/bin/python3 tests/fixtures/window.py "$1" >"$HOME/app.log" 2>&1 &
app=$!
export ORBIT_FIXTURE_PID=$app
trap 'cat "$HOME"/{app,wm}.log; kill "$app" "$wm" 2>/dev/null || true' EXIT
win=$(timeout 8 xdotool search --all --sync --onlyvisible --pid "$app" --name 'Роман'|head -1)
if [[ -z "$win" ]]; then exit 2; fi
sleep 0.3
export ORBIT_FIXTURE_ID=$win
shift
"$@"
