#!/usr/bin/env bash
# Only a temporary XDG profile is modified. Supply a directory containing both builds.
set -euo pipefail
cd "$(dirname "$0")/.."
builds=$(realpath "${1:-target/test}")
if ! [[ -x "$builds/Orbit" && -x "$builds/Orbit-Lite" ]]; then
    echo 'Build both variants with tests/build-pair.sh first' >&2
    exit 2
fi
tests/isolated.sh bash -s "$builds" <<'LAB'
source tests/fixtures/lab.sh
start_wm
export XDG_DATA_HOME="$HOME/Данные Orbit"
tray() { /usr/bin/python3 tests/fixtures/session.py "$1"; }
tray serve &
wait_for test -f "$HOME/host"
echo '{"met_orbi":true,"motion":false}' >"$profile"
mkdir "$HOME/Съёмный диск"
binary="$HOME/Съёмный диск/Orbit"
cp "$1/Orbit" "$binary"
start_client --tray
geometry 58x41
wait_for test -s "$HOME/indicator"
tray Настройки
geometry 335x417
tap 119 247
auto="$XDG_CONFIG_HOME/autostart/orbit.desktop"
wait_for test -f "$auto"
grep -Fq "$binary" "$auto"
stop_client
cp "$profile" "$HOME/before"
full="$XDG_DATA_HOME/orbit/app/full/Orbit"
lite="$XDG_DATA_HOME/orbit/app/lite/Orbit-Lite"
launcher="$XDG_DATA_HOME/applications/io.github.fxfd24"
for edition in full lite; do
    if [[ $edition == full ]]; then
        source_file=$binary
        installed=$full
    else
        source_file="$1/Orbit-Lite"
        installed=$lite
    fi
    name=$(basename "$installed")
    "$source_file" --install
    "$installed" --install
    cmp "$source_file" "$installed"
    "$installed" --version | grep -q 'Linux x86_64'
    version=$("$installed" --version | sed -E 's/^Orbit( Lite)? ([^ ]+).*/\2/')
    grep -aFq "Orbit/Linux/x86_64/$version/$edition" "$installed"
    desktop-file-validate "$launcher.$name.desktop"
    grep -Fq "Exec=\"$installed\"" "$launcher.$name.desktop"
    grep -Fq "$full" "$auto"
done
desktop-file-validate "$auto"
# Refuse to overwrite or remove a launcher that somebody has changed.
cp "$launcher.Orbit.desktop" "$HOME/launcher"
echo '# edited by user' >>"$launcher.Orbit.desktop"
if "$full" --uninstall || "$binary" --install; then exit 1; fi
grep -q 'edited by user' "$launcher.Orbit.desktop"
cmp "$full" "$binary"
cp "$HOME/launcher" "$launcher.Orbit.desktop"
"$lite" --uninstall
[[ ! -e "$lite" && ! -e "$launcher.Orbit-Lite.desktop" && -x "$full" && -e "$auto" ]]
"$full" --uninstall
[[ ! -e "$full" && ! -e "$launcher.Orbit.desktop" && ! -e "$auto" ]]
cmp "$profile" "$HOME/before"
"$binary" --install
cmp "$profile" "$HOME/before"
"$binary" --uninstall
"$binary" --uninstall
[[ ! -e "$full" && ! -e "$launcher.Orbit.desktop" && ! -e "$auto" ]]
cmp "$profile" "$HOME/before"
echo 'Portable launch + full/Lite install + reinstall + foreign edits + uninstall + profile passed'
LAB
