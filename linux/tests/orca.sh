#!/usr/bin/env bash
# Optional Orca 46 check. Use a private session, speech service and null sink.
set -euo pipefail
cd "$(dirname "$0")/.."
if [[ -z "${ORBIT_BIN:-}" ]]; then cargo build --locked; fi
tests/isolated.sh --loopback unshare --mount --pid --fork --mount-proc bash <<'LAB'
source tests/fixtures/lab.sh
[[ $$ == 1 && $(readlink /proc/self/ns/net) != "$ORBIT_PARENT_NET" ]]
[[ "$PULSE_SERVER" == "unix:$HOME/no-audio" ]]
ulimit -c 0
export DBUS_SYSTEM_BUS_ADDRESS="$DBUS_SESSION_BUS_ADDRESS" GSETTINGS_BACKEND=keyfile
export LC_ALL=C.UTF-8 TMPDIR=$HOME/temp
mkdir -p "$TMPDIR" "$HOME/sound" "$HOME/logs" "$XDG_RUNTIME_DIR/speech-dispatcher"
start_wm
export PULSE_SINK=silent PULSE_SOURCE=silent.monitor
pulseaudio --daemonize=no --use-pid-file=no --disable-shm=yes --exit-idle-time=-1 -n \
    --load="module-native-protocol-unix socket=$HOME/no-audio" \
    --load="module-null-sink sink_name=silent rate=22050 channels=1 format=s16le" >"$HOME/pa.log" 2>&1 &
wait_for test -S "$HOME/no-audio"
[[ $(pactl list sources short | cut -f2) == silent.monitor ]]
[[ $(pactl list sinks short | cut -f2) == silent ]]
socket="$XDG_RUNTIME_DIR/speech-dispatcher/speechd.sock"
export SPEECHD_ADDRESS="unix_socket:$socket"
cp -r /etc/speech-dispatcher/. "$HOME/sound/"
cat >>"$HOME/sound/speechd.conf" <<'CONF'

AudioOutputMethod "pulse"
AddModule "espeak-ng" "sd_espeak-ng" "espeak-ng.conf"
DefaultModule espeak-ng
CONF
speech-dispatcher -s -t 0 -C "$HOME/sound" -L "$HOME/logs" -S "$socket" >"$HOME/speech.log" 2>&1 &
wait_for test -S "$socket"
gdbus call --session --dest org.a11y.Bus --object-path /org/a11y/bus \
    --method org.freedesktop.DBus.Properties.Set org.a11y.Status ScreenReaderEnabled '<true>'
gsettings set org.gnome.desktop.interface toolkit-accessibility true
orca -e speech -d braille --debug-file="$HOME/reader.log" >"$HOME/orca.log" 2>&1 &
reader=$!
reported() {
    [[ -s "$HOME/reader.log" ]] || return 1
    local n
    n=$(grep -F 'SPEECH OUTPUT:' "$HOME/reader.log" | grep -Fc "$1" || true)
    (( n >= ${2:-1} ))
}
wait_for reported 'SPEECH OUTPUT:'
sleep 2
# Read only the null sink's virtual monitor in this temporary profile.
parec --server="$PULSE_SERVER" --device=silent.monitor --raw --rate=22050 \
    --channels=1 --format=s16le >"$HOME/speech.raw" &
monitor=$!
echo '{"met_orbi":true,"motion":false,"auto_updates":false}' >"$profile"
start_client --tray
geometry 58x41
xdotool windowactivate --sync "$win"
sleep 1
tap 29 20
geometry 335x513
wait_for active
sleep 1
xdotool key Tab
sleep 1
xdotool key Shift+Tab
sleep 1
xdotool key Escape
geometry 58x41
# Orca buffers its debug log. Check the names after focus changes have
# produced the remaining events instead of blocking between key presses.
wait_for reported 'Открыть чат с Айлби'
wait_for reported 'Сообщение Айлби' 2
wait_for reported 'Смена модели'
kill -0 "$reader"
kill "$monitor"
wait "$monitor" || true
python3 - "$HOME/speech.raw" <<'PY'
from array import array
from pathlib import Path
import sys
audio = array("h", Path(sys.argv[1]).read_bytes())
assert sum(abs(s) > 30 for s in audio) > 400, "No speech on the virtual sink"
PY
echo 'Orca, chat and editor names, model control, reverse focus and virtual audio OK'
LAB
