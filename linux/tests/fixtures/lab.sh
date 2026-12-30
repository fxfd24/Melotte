# shellcheck shell=bash
# Source only from tests/isolated.sh, inside its private X server and D-Bus.
set -euo pipefail
[[ -n "$ORBIT_TEST_HOME" && "$HOME" == "$ORBIT_TEST_HOME" && "$ORBIT_TEST_X11" == 1 ]]
[[ -d "$HOME/runtime" && -n "$DISPLAY" && -n "$DBUS_SESSION_BUS_ADDRESS" ]]
export SLINT_SCALE_FACTOR=1
profile=$XDG_CONFIG_HOME/orbit/settings.json
mkdir -p "$(dirname "$profile")"
binary=$(realpath -m "${ORBIT_BIN:-target/debug/atleyra-linux}")
stop_client() {
    if [[ -n "${pid:-}" ]]; then
        kill "$pid" 2>/dev/null || true
        wait "$pid" 2>/dev/null || true
        unset pid
    fi
}
cleanup_lab() {
    local status=$?
    stop_client
    if [[ $status != 0 ]]; then
        echo "Test failed in $0" >&2
        if [[ -f "$HOME/client.log" ]]; then tail -40 "$HOME/client.log" >&2; fi
        if [[ -f "$HOME/wm.log" ]]; then tail -10 "$HOME/wm.log" >&2; fi
    fi
    for child in $(jobs -pr); do kill "$child" 2>/dev/null || true; done
}
trap cleanup_lab EXIT
wm_ready() {
    xprop -root _NET_SUPPORTING_WM_CHECK | grep -q 'window id # 0x'
}
start_wm() {
    openbox >"$HOME/wm.log" 2>&1 &
    wait_for wm_ready
    sleep .25
}
wait_for() {
    local _attempt
    for _attempt in {1..100}; do
        if "$@"; then return 0; fi
        if [[ -n "${pid:-}" ]]; then kill -0 "$pid" || return 1; fi
        sleep .08
    done
    echo "Timeout waiting for $*" >&2
    if [[ -n "${win:-}" ]]; then xdotool getwindowgeometry "$win" >&2 || true; fi
    return 1
}
start_client() {
    [[ -x "$binary" ]] || { echo "Missing desktop executable $binary" >&2; return 1; }
    "$binary" "$@" >>"$HOME/client.log" 2>&1 &
    pid=$!
    win=$(timeout 15 xdotool search --all --sync --onlyvisible --pid "$pid" --name "^${client_title:-Atleyra}$" | head -1)
    [[ -n "$win" ]]
    # The window manager can map an empty XID before Slint has laid out the UI.
    /usr/bin/python3 tests/fixtures/first_frame.py "$win"
    sleep .3
}
size() {
    xdotool getwindowgeometry "$win" | awk '/Geometry:/ {print $2}'
}
geometry_is() { [[ $(size) == "$1" ]]; }
geometry() { wait_for geometry_is "$1"; }
active() { [[ $(xdotool getactivewindow) == "$win" ]]; }
# Read the known client window directly. An xdotool tree search can fail on
# a disappearing WM decoration, which is not evidence that Atleyra was hidden.
is_visible() { LC_ALL=C xwininfo -id "$win" | grep -q 'Map State: IsViewable'; }
is_hidden() { LC_ALL=C xwininfo -id "$win" | grep -Eiq 'Map State: IsUn(mapped|viewable)'; }
tap() {
    xdotool mousemove --window "${3:-$win}" "$1" "$2" click 1
    sleep .2
}
get_clipboard() {
    if command -v xclip >/dev/null; then
        xclip -selection clipboard -o
    else
        /usr/bin/python3 tests/fixtures/clipboard.py
    fi
}
paste() {
    # X11 pastes are asynchronous. Replacing the clipboard on a timer
    # can make a busy client paste the next answer twice.
    local dir
    dir=$(mktemp -d "$HOME/clipboard.XXXXXXXX")
    /usr/bin/python3 tests/fixtures/clipboard.py "$dir" "$1" &
    wait_for test -f "$dir/ready"
    xdotool key Ctrl+v
    wait_for test -f "$dir/served"
}
submit() {
    paste "$1"
    xdotool key Return
    sleep .3
}
snapshot() {
    if [[ -n "${ORBIT_SCREENSHOTS:-}" ]]; then
        mkdir -p "$ORBIT_SCREENSHOTS"
        sleep .2
        import -window "${2:-$win}" "$ORBIT_SCREENSHOTS/$1.png"
    fi
}
