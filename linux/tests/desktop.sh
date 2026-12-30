#!/usr/bin/env bash
# A private watcher and fake GNOME message source. No installed Shell is contacted.
set -euo pipefail
cd "$(dirname "$0")/.."
if [[ -z "${ORBIT_BIN:-}" ]]; then cargo build --locked; fi
tests/isolated.sh bash <<'LAB'
source tests/fixtures/lab.sh
start_wm
tray() { /usr/bin/python3 tests/fixtures/session.py "$1"; }
tray serve &
wait_for test -f "$HOME/host"
echo '{"met_orbi":true,"motion":false}' >"$profile"
start_client --tray
wait_for test -s "$HOME/indicator"
geometry 58x41
tray activate
geometry 335x513
wait_for active
tray 'Скрыть островок'
wait_for is_hidden
tray 'Показать островок'
wait_for is_visible
xdotool key Ctrl+Alt+o
geometry 335x513
wait_for active
xdotool mousemove --window "$win" 60 22 mousedown 1 sleep .17 mousemove_relative -- 210 99 sleep .35
xdotool getwindowgeometry "$win" | grep -q 'Position: 682,109'
xdotool key Escape sleep .18 mouseup 1 sleep .22
xdotool getwindowgeometry "$win" | grep -q 'Position: 472,10'
xdotool mousemove --window "$win" 60 22 mousedown 1 sleep .14 mousemove_relative -- 160 99 sleep .32 mouseup 1
wait_for grep -q '"floating": true' "$profile"
tray 'Вернуть в центр'
wait_for grep -q '"floating": false' "$profile"
xdotool mousemove --window "$win" 120 184 keydown Ctrl click --repeat 8 --delay 100 4 keyup Ctrl
wait_for grep -q '"zoom": 160' "$profile"
xdotool key Ctrl+0
wait_for grep -q '"zoom": 100' "$profile"
tray 'Настройки'
geometry 335x417
sleep .4
snapshot prefs
tap 119 247
file=$XDG_CONFIG_HOME/autostart/orbit.desktop
wait_for test -f "$file"
grep -q -- '--tray' "$file"
tap 119 247
[[ ! -e "$file" ]]
tap 249 292
xdotool key Escape
bridge=$XDG_DATA_HOME/gnome-shell/extensions/atleyra-notices@fxfd24.github.io/extension.js
[[ ! -e "$bridge" ]]
tap 249 292
xdotool key Return
wait_for test -e "$bridge"
xdotool key Escape
tap 249 292
xdotool key Return
wait_for test -S "$XDG_RUNTIME_DIR/atleyra/private.sock"
xdotool key Escape
geometry 58x41
# Use the actual GJS datagram sender with synthetic objects. In private mode
# accessing either title or body fails the test immediately.
sed -e 's/^import {Extension} .*/class Extension {}/' \
    -e 's/^import \* as Main .*/const Main = {sessionMode: {isLocked: true}};/' \
    "$bridge" >"$HOME/test.js"
cat >>"$HOME/test.js" <<'GJS'
const extension = new AtleyraNotices();
const app = {title: 'Пример', policy: {showBanners: true}};
let accessed = false;
const notification = { get title() { accessed = true; return 'Тест'; },
                       get body() { accessed = true; return 'Отправь сообщение'; } };
extension._send(app, notification);
Main.sessionMode.isLocked = false;
extension._send(app, notification);
if (accessed) throw Error('read a private preview');
GJS
gjs -m "$HOME/test.js"
geometry 260x56
snapshot notification
tray 'Настройки'
geometry 335x417
tap 249 292
wait_for grep -q '"notices": false' "$profile"
[[ ! -S "$XDG_RUNTIME_DIR/atleyra/private.sock" ]]
tray 'Выйти'
wait "$pid"
unset pid
echo 'tray + hotkeys + move + zoom + autostart + notification bridge OK'

# A second profile must leave the shortcuts with their current owner.
start_client --tray
owner=$win
owner_pid=$pid
geometry 58x41
mkdir -p "$HOME/extra/orbit"
cp "$profile" "$HOME/extra/orbit/"
XDG_CONFIG_HOME=$HOME/extra start_client
geometry 335x513
wait_for active
snapshot occupied-hotkeys
xdotool key Escape
geometry 58x41
xdotool key Ctrl+Alt+o
raised() { [[ $(xdotool getactivewindow) == "$owner" ]]; }
wait_for raised
geometry 58x41
stop_client
kill "$owner_pid"
wait "$owner_pid" || true
start_client --tray
geometry 58x41
xdotool key Ctrl+Alt+o
geometry 335x513
echo 'X11 hotkey conflict + release OK'
LAB
