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
win=$(timeout 8 xdotool search --all --sync --pid "$app" --name 'Роман'|head -1)
# GTK can leave the new window unmapped during Openbox startup. Only
# map the fixture we spawned, before any focus or input checks begin.
[[ "$win" =~ ^[1-9][0-9]*$ ]] || exit 2
[[ $(xdotool getwindowpid "$win") == "$app" ]] || exit 2
sleep .15
if ! LC_ALL=C xwininfo -id "$win" | grep -q 'Map State: IsViewable'; then
    timeout 5 xdotool windowmap --sync "$win"
fi
sleep 0.3
export ORBIT_FIXTURE_ID=$win
shift
"$@"
