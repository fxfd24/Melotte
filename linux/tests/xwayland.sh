#!/usr/bin/env bash
# XWayland on a headless Wayland compositor with a private X socket directory.
set -euo pipefail
cd "$(dirname "$0")/.."
if [[ $# -eq 0 ]]; then
    if [[ -z "${ORBIT_BIN:-}" ]]; then cargo build --locked; fi
    exec tests/isolated.sh --loopback unshare --mount --propagation private bash <<'LAB'
set -euo pipefail
[[ $(readlink /proc/self/ns/net) != "$ORBIT_PARENT_NET" && "$HOME" == "$ORBIT_TEST_HOME" ]]
# wlroots requires /tmp/.X11-unix to be owned by root in its user namespace.
mount -t tmpfs -o mode=1777 tmpfs /tmp/.X11-unix
export WLR_BACKENDS=headless WLR_RENDERER=pixman WLR_LIBINPUT_NO_DEVICES=1 XDG_SESSION_TYPE=wayland
unset DISPLAY
mkdir -p "$HOME/config/labwc"
timeout 35s labwc -C "$HOME/config/labwc" -s "bash tests/xwayland.sh client"
test -e "$HOME/passed"
LAB
fi
[[ "$1" == client && $(readlink /proc/self/ns/net) != "$ORBIT_PARENT_NET" ]]
[[ "$WLR_BACKENDS" == headless && -S "$XDG_RUNTIME_DIR/$WAYLAND_DISPLAY" ]]
source tests/fixtures/lab.sh
finish() {
    cleanup_lab
    labwc --exit
}
trap finish EXIT
xdpyinfo | grep -w XWAYLAND
echo '{"met_orbi":true,"motion":false}' >"$profile"
compact() {
    local dim width height
    dim=$(size)
    width=${dim%x*}
    height=${dim#*x}
    (( width >= "$1" && width <= 150 && height >= "$2" && height <= 80 ))
}
start_client --tray
wait_for compact 58 41
snapshot xway-tray
tap 29 20
geometry 335x513
wait_for active
snapshot xway-chat
submit 'Оставь только планету'
submit 'Часы и плеер'
wait_for grep -q '"Clock"' "$profile"
xdotool key Escape
wait_for compact 133 36
sleep .35
snapshot xway-clock
tap 109 18
geometry 335x513
tap 173 471
submit 'Введи текст «Обычный черновик»'
geometry 335x513
sleep .35
snapshot xway-decline
xdotool key Ctrl+a Ctrl+c
sleep .2
[[ $(xclip -selection clipboard -o) == 'Введи текст «Обычный черновик»' ]]
xdotool key Ctrl+comma
sleep .35
tap 156 139
center=$(timeout 8 xdotool search --all --onlyvisible --sync --pid "$pid" --name '^Atleyra .' | head -1)
sleep .45
snapshot xway-stream "$center"
tap 350 287 "$center"
[[ $(xdotool getactivewindow) == "$center" ]]
stop_client
# XWayland still has to be identified without the session variables.
GTK_MODULES=atk-bridge /usr/bin/python3 tests/fixtures/window.py single >"$HOME/app.log" 2>&1 &
demo=$!
timeout 8 xdotool search --all --onlyvisible --sync --pid "$demo" --name 'Роман'
XDG_SESSION_TYPE=x11 WAYLAND_DISPLAY="" start_client
wait_for active
tap 173 471
submit 'Разверни окно'
sleep .25
geometry 335x513
snapshot xway-without-env
[[ $(xdotool getactivewindow) == "$win" ]]
touch "$HOME/passed"
echo 'Headless Wayland + XWayland, chat, local commands and restricted access OK'
