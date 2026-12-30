#!/usr/bin/env bash
# GNOME 46 as a nested Wayland compositor. Pointer events must go to the
# compositor on the outer Xvfb display, not directly to the XWayland client.
set -euo pipefail
cd "$(dirname "$0")/.."
if [[ -z "${ORBIT_BIN:-}" ]]; then cargo build --locked; fi
tests/isolated.sh --loopback unshare --mount --pid --fork --mount-proc bash <<'LAB'
source tests/fixtures/lab.sh
[[ $$ == 1 && $(readlink /proc/self/ns/net) != "$ORBIT_PARENT_NET" ]]
ulimit -c 0
# Keep the isolated Xvfb's abstract socket and give Mutter a private directory.
mount -t tmpfs -o mode=1777 tmpfs /tmp/.X11-unix
host_display=$DISPLAY
host_auth=$XAUTHORITY
host_input() { DISPLAY="$host_display" XAUTHORITY="$host_auth" xdotool "$@"; }
export DBUS_SYSTEM_BUS_ADDRESS="$DBUS_SESSION_BUS_ADDRESS" GSETTINGS_BACKEND=keyfile
export XDG_CURRENT_DESKTOP=GNOME DESKTOP_SESSION=gnome XDG_SESSION_TYPE=wayland
export LIBGL_ALWAYS_SOFTWARE=1 GNOME_SHELL_SESSION_MODE=user LC_ALL=C.UTF-8
export WAYLAND_DISPLAY=wayland-atleyra
unset GDK_BACKEND
gsettings set org.gnome.shell welcome-dialog-last-shown-version '46.0'
gsettings set org.gnome.desktop.interface enable-animations false
gnome-shell --version | grep -F 'GNOME Shell 46.'
gnome-shell --sm-disable --wayland --nested --wayland-display "$WAYLAND_DISPLAY" \
    --mode=user >"$HOME/wm.log" 2>&1 &
gdbus wait --session -t 12 org.gnome.Shell
wait_for grep -q 'GNOME Shell started' "$HOME/wm.log"
[[ -S "$XDG_RUNTIME_DIR/$WAYLAND_DISPLAY" ]]
shellwin=$(xwininfo -root -tree | awk '/"gnome-shell"/ {print $1}')
[[ "$shellwin" =~ ^0x[0-9a-fA-F]+$ ]]
host_input windowfocus --sync "$shellwin" mousemove --window "$shellwin" 621 474
host_input key Escape
# Use only the public X server of this new compositor.
DISPLAY=$(sed -nE 's/^.*Using public X11 display (:[0-9]+),.*$/\1/p' "$HOME/wm.log")
[[ "$DISPLAY" =~ ^:[0-9]+$ && -S "/tmp/.X11-unix/X${DISPLAY#:}" ]]
XAUTHORITY=$(find "$XDG_RUNTIME_DIR" -maxdepth 1 -name '.mutter-Xwaylandauth.*' -print -quit)
[[ -f "$XAUTHORITY" ]]
export DISPLAY XAUTHORITY GDK_BACKEND=x11
xdpyinfo | grep -w XWAYLAND
position() {
    xdotool getwindowgeometry --shell "$win" | awk -F= '/^X=/ {x=$2} /^Y=/ {print x, $2}'
}
point() {
    local x y
    read -r x y < <(position)
    [[ "$x" =~ ^[0-9]+$ && "$y" =~ ^[0-9]+$ ]]
    host_input mousemove --window "$shellwin" "$((x+$1))" "$((y+$2))" sleep .15
}
echo '{"met_orbi":true,"motion":false,"auto_updates":false}' >"$profile"
start_client --tray
geometry 58x41
# Without GDM a startup notification can cover the planet.
host_input key Super_L+n Escape
sleep .8
point 29 20
host_input click 1
geometry 335x513
wait_for active
snapshot nested-chat
submit 'Верни часы'
submit 'Часы и плеер'
wait_for grep -q '"Clock"' "$profile"
host_input key Escape
geometry 133x36
point 109 18
host_input click 1
geometry 335x513
wait_for active
submit 'Оставь только планету'
submit 'Нет'
grep -q '"Clock"' "$profile"
submit 'Оставь только планету'
submit 'Только Айлби'
wait_for grep -q '"Planet"' "$profile"
host_input key Escape
geometry 58x41
before=$(position)
point 29 20
host_input mousedown 1 sleep .2 mousemove_relative -- 108 98 sleep .35 mouseup 1
sleep .5
geometry 58x41
[[ $(position) != "$before" ]]
point 29 20
host_input click 1
geometry 335x513
wait_for active
host_input key Escape
geometry 58x41
echo 'GNOME Wayland, chat, compact styles, refusal, drag and reopen OK'
LAB
