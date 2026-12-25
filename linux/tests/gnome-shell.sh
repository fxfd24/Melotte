#!/usr/bin/env bash
# Optional Ubuntu 24.04 integration test. Start a second GNOME Shell only
# on the lab's own Xvfb, with a private bus, keyfile settings and no network.
set -euo pipefail
cd "$(dirname "$0")/.."
if [[ -z "${ORBIT_BIN:-}" ]]; then cargo build --locked; fi
tests/isolated.sh --loopback bash <<'LAB'
source tests/fixtures/lab.sh
[[ $(readlink /proc/self/ns/net) != "$ORBIT_PARENT_NET" ]]
export DBUS_SYSTEM_BUS_ADDRESS="$DBUS_SESSION_BUS_ADDRESS"
export GSETTINGS_BACKEND=keyfile XDG_CURRENT_DESKTOP=GNOME DESKTOP_SESSION=gnome
export LIBGL_ALWAYS_SOFTWARE=1 GNOME_SHELL_SESSION_MODE=user LC_ALL=C.UTF-8
ulimit -c 0
gnome-shell --version | grep -F 'GNOME Shell 46.'
uuid=atleyra-notices@fxfd24.github.io
indicator=ubuntu-appindicators@ubuntu.com
ext="$XDG_DATA_HOME/gnome-shell/extensions/$uuid"
mkdir -p "$ext"
cp notifications/{metadata.json,extension.js} "$ext"
gsettings set org.gnome.shell welcome-dialog-last-shown-version '46.0'
gsettings set org.gnome.shell enabled-extensions "['$uuid', '$indicator']"
gsettings set org.gnome.shell disable-user-extensions false
gsettings set org.gnome.desktop.interface enable-animations false
gsettings set org.gnome.desktop.notifications show-banners true
# No --replace. A window manager already running on the display must be left alone.
gnome-shell --sm-disable --x11 --mode=user >"$HOME/wm.log" 2>&1 &
gdbus wait --session -t 12 org.gnome.Shell
wait_for grep -q 'GNOME Shell started' "$HOME/wm.log"
cp /usr/share/dbus-1/services/org.gnome.Shell.{Extensions,Notifications}.service "$HOME/services/"
gdbus call --session --dest org.freedesktop.DBus --object-path /org/freedesktop/DBus \
    --method org.freedesktop.DBus.ReloadConfig
gdbus wait --session -a org.gnome.Shell.Extensions -t 10 org.gnome.Shell.Extensions
gdbus wait --session -t 10 org.kde.StatusNotifierWatcher
for addon in "$uuid" "$indicator"; do
    gnome-extensions info "$addon" | grep -F 'State: ACTIVE'
done
xdotool key Escape
sleep .75
echo '{"met_orbi":true,"motion":false}' >"$profile"
start_client --tray
geometry 58x41
has_indicator() {
    gdbus call --session --dest org.kde.StatusNotifierWatcher --object-path /StatusNotifierWatcher \
        --method org.freedesktop.DBus.Properties.Get org.kde.StatusNotifierWatcher RegisteredStatusNotifierItems \
        | grep -Eq "(/StatusNotifierItem|org\.kde\.StatusNotifierItem-$pid-)"
}
wait_for has_indicator
# Dismiss the startup banner that GNOME displays in the root-mapped
# namespace. Verify that the island, not the shell, receives the click.
xdotool key Super_L+n Escape
island_uncovered() {
    xdotool mousemove --window "$win" 29 20 getmouselocation --shell \
        | grep -Fx "WINDOW=$win" > /dev/null
}
wait_for island_uncovered
tap 29 20
geometry 335x513
wait_for active
sleep .55
snapshot gnome-chat
settings() {
    xdotool key Ctrl+comma
    sleep .5
    tap 119 203
    geometry 335x417
    sleep .4
}
settings
socket=$XDG_RUNTIME_DIR/atleyra/private.sock
tap 249 292
xdotool key Escape
sleep .4
[[ ! -S "$socket" ]]
tap 249 292
sleep .4
snapshot gnome-notice-permission
tap 213 268
wait_for test -S "$socket"
wait_for grep -q '"private": true' "$profile"
wait_for grep -q '"notices": true' "$profile"
xdotool key Escape
geometry 58x41
gdbus wait --session -a org.gnome.Shell.Notifications -t 10 org.freedesktop.Notifications
gdbus call --session --dest org.freedesktop.Notifications --object-path /org/freedesktop/Notifications \
    --method org.freedesktop.Notifications.Notify 'Пример' 0 '' 'Новый тест' 'Строка для проверки' '[]' '{}' 1500
geometry 260x56
snapshot gnome-notice
xdotool key Ctrl+Alt+o
geometry 335x513
wait_for active
settings
tap 249 292
wait_for grep -q '"notices": false' "$profile"
[[ ! -S "$socket" ]]
echo 'GNOME 46, AppIndicator, notification refusal, private banner and revocation OK'
LAB
