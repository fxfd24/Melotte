#!/usr/bin/env bash
# A late lookup must not interrupt another request or change the saved city.
set -euo pipefail
cd "$(dirname "$0")/.."
if [[ -z "${ORBIT_BIN:-}" ]]; then cargo build --locked; fi
tests/isolated.sh --loopback bash <<'LAB'
source tests/fixtures/lab.sh
start_wm
/usr/bin/python3 tests/fixtures/weather.py &
wait_for test -s "$HOME/weather-port"
export ALL_PROXY="http://127.0.0.1:$(cat "$HOME/weather-port")" NO_PROXY=127.0.0.1
gdbus call --session --dest org.a11y.Bus --object-path /org/a11y/bus --method org.freedesktop.DBus.Properties.Set org.a11y.Status ScreenReaderEnabled '<true>'
echo '{"met_orbi":true,"motion":false,"auto_updates":false,"city": null}' >"$profile"
start_client
wait_for active
lookup() {
    submit Погода
    submit 'Выбрать город'
    paste Примероград
    [[ ! -e "$HOME/request-$1" ]]
    xdotool key Return
    wait_for test -f "$HOME/request-$1"
    /usr/bin/python3 tests/fixtures/accessibility.py "$pid" city-pending
}
lookup 1
snapshot city-pending
xdotool key Escape
geometry 335x513
/usr/bin/python3 tests/fixtures/accessibility.py "$pid" city-idle
lookup 2
touch "$HOME/release-1"
wait_for test -f "$HOME/done-1"
/usr/bin/python3 tests/fixtures/accessibility.py "$pid" city-pending
tap 291 471
/usr/bin/python3 tests/fixtures/accessibility.py "$pid" city-idle
paste 'Мой черновик'
touch "$HOME/release-2"
wait_for test -f "$HOME/done-2"
/usr/bin/python3 tests/fixtures/accessibility.py "$pid" city-idle
xdotool key Ctrl+a Ctrl+c
sleep .2
[[ $(get_clipboard) == 'Мой черновик' ]]
[[ ! -e "$HOME/unexpected-request" && ! -e "$HOME/request-3" ]]
grep -Eq '"city": *null' "$profile"
snapshot city-stopped
echo 'Delayed city search + Esc + Stop + intact draft OK'
LAB
