#!/usr/bin/env bash
# Commands are scoped to a disposable .desktop file and a private GTK window.
set -euo pipefail
cd "$(dirname "$0")/.."
if [[ -z "${ORBIT_BIN:-}" ]]; then cargo build --locked; fi
tests/isolated.sh tests/fixtures/gtk.sh single bash <<'LAB'
source tests/fixtures/lab.sh
echo '{"met_orbi":true,"motion":false,"brain":"rules"}' >"$profile"
mkdir -p "$XDG_DATA_HOME/applications"
app="$XDG_DATA_HOME/applications/org.example.AtleyraFixture.desktop"
cat > "$app" <<EOF
[Desktop Entry]
Name=Примерник
Type=Application
Exec=/usr/bin/touch $HOME/reached
Terminal=false
EOF
start_client
wait_for active
tap 173 471
on_card() { local dim; dim=$(size); [[ $dim == 335x* && $dim != 335x513 && $dim != 335x116 ]] && active; }
review() {
    xdotool windowactivate --sync "$win"
    xdotool key Ctrl+a BackSpace
    submit "$1"
    wait_for on_card
}
confirm() {
    xdotool key Return
    geometry 335x513
    sleep .33
}
review 'Открой приложение Примерник'
snapshot launch-review
[[ ! -e "$HOME/reached" ]]
xdotool key Escape
geometry 335x513
[[ ! -e "$HOME/reached" ]]
review 'Открой приложение Примерник'
echo '# изменено' >> "$app"
confirm
[[ ! -e "$HOME/reached" ]]
review 'Открой приложение Примерник'
confirm
wait_for test -f "$HOME/reached"
echo 'Application + decline + changed launcher OK'
review 'Введи текст «Обычный черновик»'
snapshot type-review
confirm
wait_for grep -qx 'draft Обычный черновик' "$HOME/app.log"
if grep -q '^local attempt' "$HOME/app.log"; then exit 1; fi
review 'Разверни окно'
confirm
maximized() { xprop -id "$ORBIT_FIXTURE_ID" _NET_WM_STATE | grep -q '_NET_WM_STATE_MAXIMIZED_VERT'; }
wait_for maximized
review 'Восстанови окно'
confirm
restored() { ! maximized; }
wait_for restored
review 'Сверни окно'
confirm
minimized() { xprop -id "$ORBIT_FIXTURE_ID" _NET_WM_STATE | grep -q '_NET_WM_STATE_HIDDEN'; }
wait_for minimized
echo 'Type without sending + maximize + restore + minimize OK'
LAB
# A private GTK top-level with browser window class. It records only the
# synthetic shortcuts addressed to its own window, without following a URL.
tests/isolated.sh tests/fixtures/gtk.sh browser bash <<'LAB'
source tests/fixtures/lab.sh
echo '{"met_orbi":true,"motion":false,"brain":"rules"}' >"$profile"
start_client
wait_for active
tap 173 471
on_card() { local dim; dim=$(size); [[ $dim == 335x* && $dim != 335x513 && $dim != 335x116 ]] && active; }
navigate() {
    xdotool windowactivate --sync "$win"
    xdotool key Ctrl+a BackSpace
    submit "$1"
    wait_for on_card
    xdotool key "$2"
    geometry 335x513
    sleep .4
}
navigate 'Новая вкладка' Escape
if grep -q '^navigation' "$HOME/app.log"; then exit 1; fi
for request in 'Новая вкладка' 'Следующая вкладка' 'Предыдущая вкладка' 'Назад' 'Вперед'; do
    navigate "$request" Return
done
if grep -Eq '^(local attempt|draft)' "$HOME/app.log"; then exit 1; fi
grep '^navigation' "$HOME/app.log" >"$HOME/actual"
diff -u - "$HOME/actual" <<'EXPECTED'
navigation t 4
navigation Page_Down 4
navigation Page_Up 4
navigation Left 8
navigation Right 8
EXPECTED
echo 'Directed browser keys + decline OK'
LAB
