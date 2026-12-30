#!/usr/bin/env bash
# No hardware devices. This server has a single virtual sink and no other sources.
set -euo pipefail
cd "$(dirname "$0")/.."
source tests/fixtures/test-binary.sh
tests/isolated.sh bash -s "$test_bin" <<'LAB'
source tests/fixtures/lab.sh
pulseaudio --daemonize=no --use-pid-file=no --disable-shm=yes --exit-idle-time=-1 -n \
    --load="module-native-protocol-unix socket=$HOME/no-audio" \
    --load="module-null-sink sink_name=silent rate=16000 channels=1 format=s16le" >"$HOME/pa.log" 2>&1 &
wait_for test -S "$HOME/no-audio"
export PULSE_SOURCE=silent.monitor
[[ $(pactl list sources short | cut -f2) == "$PULSE_SOURCE" ]]
"$1" --ignored --exact voice::tests::silent_monitor
[[ -z $(pactl list source-outputs short) ]]
LAB
