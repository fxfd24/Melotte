#!/usr/bin/env bash
# XTest input and the clipboard only exist on a fresh X server.
set -euo pipefail
cd "$(dirname "$0")/.."
if [[ -z "${ORBIT_BIN:-}" ]]; then cargo build --locked; fi
tests/isolated.sh bash <<'LAB'
source tests/fixtures/lab.sh
start_client --tray
geometry 58x41
snapshot island
timeout 5 xdotool windowfocus --sync "$win"
xdotool mousemove --window "$win" 0 0
if xdotool getmouselocation --shell | grep -qx "WINDOW=$win"; then exit 1; fi
xdotool mousemove --window "$win" 28 20
xdotool getmouselocation --shell | grep -qx "WINDOW=$win"
xdotool click 1
geometry 335x513
sleep .35
snapshot tour
submit 'верни часы'
submit 'часы'
wait_for grep -q '"Clock"' "$profile"
xdotool key Escape
geometry 133x36
xdotool key Return
geometry 335x513
sleep .25
xdotool key Escape
geometry 133x36
# Focus must only collapse a chat after a real FocusIn. Use the root
# of this private X server as the second keyboard owner.
root=$(LC_ALL=C xwininfo -root -int | awk '/Window id:/ {print $4; exit}')
[[ $root =~ ^[0-9]+$ ]]
xdotool key Return
geometry 335x513
sleep .25
timeout 5 xdotool windowfocus --sync "$root"
geometry 133x36
echo 'Initial focus + focus loss OK'
stop_client
start_client --tray
geometry 133x36
timeout 5 xdotool windowfocus --sync "$win" key Return
geometry 335x513
sleep .35
submit 'Оставь только планету'
snapshot compact-planet
submit 'нет'
grep -q '"Clock"' "$profile"
submit 'Оставь только планету'
submit 'только айлби'
wait_for grep -q '"Planet"' "$profile"
# A changed RandR logical monitor must bring the entire window back in bounds.
xrandr --setmonitor PANEL 480/120x400/100+0+0 screen
geometry 245x376
centered() { xdotool getwindowgeometry "$win" | grep -q 'Position: 117,10'; }
wait_for centered
xrandr --delmonitor PANEL
geometry 335x513
submit 'анимации'
submit 'выключить'
wait_for grep -q '"motion": false' "$profile"
stop_client
start_client --tray
geometry 58x41
timeout 4 "$binary"
geometry 335x513
timeout 5 xdotool windowfocus --sync "$win"
xdotool mousemove 2 900
snapshot open-chat
phrase=$(printf 'Представь далёкую планету. %.0s' {1..100})
paste "$phrase"
# Keep serving the original selection until the client has pasted it.
# Appending one keystroke distinguishes a successful copy from the old clipboard.
xdotool key x Ctrl+a Ctrl+c
copied() { [[ $(get_clipboard) == "${phrase}x" ]]; }
wait_for copied
xdotool key BackSpace Escape
geometry 58x41
stop_client
echo 'open-chat + compact-planet + single instance + long text OK'
LAB
tests/isolated.sh bash <<'LAB'
source tests/fixtures/lab.sh
start_wm
echo '{"met_orbi":true,"motion":false}' >"$profile"
# Let winit read the X server's font DPI, without a toolkit override.
unset SLINT_SCALE_FACTOR WINIT_X11_SCALE_FACTOR GDK_SCALE GDK_DPI_SCALE QT_SCALE_FACTOR
for pair in '96 1 335x513 133x36' '120 1.25 419x642 166x45' '144 1.5 502x770 199x54'; do
    read -r dpi scale expected compact <<< "$pair"
    echo "Xft.dpi: $dpi" | xrdb -merge
    start_client
    geometry "$expected"
    wait_for active
    xdotool mousemove 3 900
    sleep .4
    snapshot "chat-$scale"
    if [[ $scale == 1 ]]; then
        xdotool key Escape
        geometry 58x41
        xdotool key Return
        geometry "$expected"
        sleep .3
    fi
    submit 'Верни часы'
    submit 'часы'
    xdotool key Escape
    geometry "$compact"
    stop_client
    echo "$dpi DPI · $expected and $compact OK"
done
LAB
tests/isolated.sh bash <<'LAB'
source tests/fixtures/lab.sh
xrandr --setmonitor LEFT 640/155x768/180+0+0 screen
xrandr --setmonitor RIGHT 640/155x768/180+640+0 none
xrandr --listactivemonitors | grep -qw RIGHT
echo '{"met_orbi":true,"motion":false}' >"$profile"
start_client --tray
geometry 58x41
at_position() { xdotool getwindowgeometry "$win" | grep -q "Position: $1 "; }
wait_for at_position 291,10
xdotool mousemove --window "$win" 30 19 mousedown 1 sleep .24 mousemove_relative -- 635 70 sleep .45 mouseup 1
wait_for grep -q '"monitor": 1' "$profile"
wait_for at_position 926,80
# The UI can be painting while the entire gesture arrives. Queue press,
# movement and release for our private client before it gets to handle any
# of them. A late pointer query used to turn this drag into an open-chat click.
quick_drag() {
    xdotool mousemove --window "$win" 30 19
    (
        trap 'kill -CONT "$pid" 2>/dev/null || true' EXIT
        kill -STOP "$pid"
        timeout 5 xdotool mousedown 1 mousemove_relative -- "$1" "$2" mouseup 1
    )
}
quick_drag -635 -70
wait_for at_position 291,10
wait_for grep -q '"monitor": 0' "$profile"
quick_drag 635 70
wait_for at_position 926,80
wait_for grep -q '"monitor": 1' "$profile"
geometry 58x41
stop_client
start_client --tray
wait_for at_position 926,80
xrandr --delmonitor RIGHT
wait_for at_position 286,80
wait_for grep -q '"monitor": 0' "$profile"
# Reopening the chat must keep it entirely on the remaining logical monitor.
tap 27 19
geometry 335x513
xdotool getwindowgeometry --shell "$win" | awk -F= '
    { v[$1] = $2 }
    END { exit !(v["WIDTH"] == 335 && v["HEIGHT"] == 513 &&
        v["X"] >= 0 && v["Y"] >= 0 && v["X"] + v["WIDTH"] <= 640 && v["Y"] + v["HEIGHT"] <= 768) }
'
echo 'Move across two RandR monitors + restart + unplug OK'
LAB
