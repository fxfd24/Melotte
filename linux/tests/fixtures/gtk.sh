#!/bin/bash
set -eu
[[ "$ORBIT_TEST_X11" == 1 && -n "$ORBIT_TEST_HOME" && "$HOME" == "$ORBIT_TEST_HOME" ]]
[[ -n "$DISPLAY" && -n "$DBUS_SESSION_BUS_ADDRESS" ]]
openbox >"$HOME/wm.log" 2>&1 &
wm=$!
export GTK_MODULES=atk-bridge
if [[ "$1" == qt ]]; then
    QT_QPA_PLATFORM=xcb QT_LINUX_ACCESSIBILITY_ALWAYS_ON=1 \
        /usr/bin/python3 tests/fixtures/qt.py >"$HOME/app.log" 2>&1 &
else
    /usr/bin/python3 tests/fixtures/window.py "$1" >"$HOME/app.log" 2>&1 &
fi
app=$!
export ORBIT_FIXTURE_PID=$app
trap 'cat "$HOME"/{app,wm}.log; kill "$app" "$wm" 2>/dev/null || true' EXIT
win=$(timeout 8 xdotool search --all --sync --onlyvisible --pid "$app" --name 'Роман'|head -1)
if [[ -z "$win" ]]; then exit 2; fi
sleep 0.3
export ORBIT_FIXTURE_ID=$win
shift
"$@"
