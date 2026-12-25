#!/usr/bin/env bash
# XTest events must stay inside a fresh, isolated Xvfb server.
set -euo pipefail
cd "$(dirname "$0")/.."
cargo build --locked
unset WAYLAND_DISPLAY
export LP_NUM_THREADS=2
exec xvfb-run -a -s '-screen 0 1280x1024x24 -nolisten tcp -noreset' bash -eu <<'LAB'
work=$(mktemp -d)
export XDG_CONFIG_HOME=$work/config XDG_CACHE_HOME=$work/cache
export DBUS_SESSION_BUS_ADDRESS=unix:path=$work/absent
stop() {
    if [[ -n ${pid:-} ]]; then
        kill "$pid" 2>/dev/null || true
        wait "$pid" 2>/dev/null || true
        unset pid
    fi
}
trap 'stop; rm -rf "$work"' EXIT
setxkbmap ru
start() {
    target/debug/orbit-linux "$@" &
    pid=$!
    win=$(timeout 15 xdotool search --all --sync --onlyvisible --pid "$pid" --name '^Orbit$' | head -1)
    [[ -n "$win" ]]
    xdotool windowfocus "$win"
}
geometry() {
    for attempt in {1..60}; do
        if xdotool getwindowgeometry "$win" | grep -q "Geometry: $1$"; then return; fi
        sleep 0.1
    done
    echo "Expected $1 after line ${BASH_LINENO[0]}" >&2
    xdotool getwindowgeometry "$win"
    exit 1
}
send() {
    xdotool type --delay 25 "$1"
    xdotool key Return
    sleep 0.25
}
profile=$XDG_CONFIG_HOME/orbit/settings.json
export SLINT_SCALE_FACTOR=1
start --tray
geometry 58x41
# A corner must pass through to the root, while the centre belongs to Orbit.
xdotool mousemove --window "$win" 0 0
if xdotool getmouselocation --shell | grep -qx "WINDOW=$win"; then exit 1; fi
xdotool mousemove --window "$win" 28 20 click 1
geometry 335x513
sleep 0.7
send 'верни часы'
send 'часы'
grep -q '"Clock"' "$profile"
xdotool key Escape
geometry 133x36
xdotool key Return
geometry 335x513
xdotool key Escape
geometry 133x36
stop
start --tray
geometry 133x36
xdotool key Return
geometry 335x513
send 'оставь только планету'
send 'нет'
grep -q '"Clock"' "$profile"
send 'оставь только планету'
xdotool mousemove --window "$win" 130 232 click 1
sleep 0.3
grep -q '"Planet"' "$profile"
# A changed RandR logical monitor must bring the entire window back in bounds.
xrandr --setmonitor PANEL 480/120x400/100+0+0 screen
geometry 245x376
xdotool getwindowgeometry "$win" | grep -q 'Position: 117,10'
xrandr --delmonitor PANEL
geometry 335x513
send 'анимации'
send 'выключить'
grep -q '"motion": false' "$profile"
stop
start --tray
geometry 58x41
stop
echo 'open-chat + compact-planet OK'
for pair in '1 335x513' '1.25 419x642' '1.5 502x770'; do
    read -r SLINT_SCALE_FACTOR size <<< "$pair"
    start
    geometry "$size"
    xdotool key Escape
    stop
    echo "$SLINT_SCALE_FACTOR OK"
done
LAB
