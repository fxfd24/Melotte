#!/usr/bin/env bash
# Optional end-to-end check using pre-fetched, pinned files in a disposable profile.
set -euo pipefail
cd "$(dirname "$0")/.."
: "${ORBIT_ENGINE_FIXTURES:?Set ORBIT_ENGINE_FIXTURES as described in README.md}"
if [[ -z "${ORBIT_BIN:-}" ]]; then cargo build --locked; fi
tests/isolated.sh --loopback bash <<'LAB'
source tests/fixtures/lab.sh
start_wm
id=$(printf %s "$XDG_CONFIG_HOME" | sha256sum | cut -c1-24)
dir="$XDG_DATA_HOME/orbit/profiles/$id/models"
mkdir -p "$dir"
cp "$ORBIT_ENGINE_FIXTURES"/vosk-0.3.45-*.whl "$dir/"
cp "$ORBIT_ENGINE_FIXTURES"/vosk-model-small-ru-0.22.zip "$dir/"
pulseaudio --daemonize=no --use-pid-file=no --disable-shm=yes --exit-idle-time=-1 -n \
    --load="module-native-protocol-unix socket=$HOME/no-audio" \
    --load="module-null-sink sink_name=silent rate=16000 channels=1 format=s16le" >"$HOME/pa.log" 2>&1 &
wait_for test -S "$HOME/no-audio"
export PULSE_SOURCE=silent.monitor
[[ $(pactl list sources short | cut -f2) == "$PULSE_SOURCE" ]]
[[ $(pactl list sinks short | cut -f2) == silent ]]
espeak-ng -v ru -s 126 -w "$HOME/voice.wav" 'Который час?'
echo '{"performance":"Full","met_orbi":true,"motion":false}' >"$profile"
start_client
wait_for active
sleep .45
paste 'Начало'
tap 245 473
listening() { [[ -n $(pactl list source-outputs short) ]]; }
silent() { [[ -z $(pactl list source-outputs short) ]]; }
wait_for listening
sleep .3
snapshot listening
paplay --server="unix:$HOME/no-audio" --device=silent "$HOME/voice.wav"
sleep .42
tap 245 473
wait_for silent
# Wait for transcription, even when the CPU is busy compiling other tests.
draft() {
    xdotool key Ctrl+a Ctrl+c
    sleep .12
    [[ $(get_clipboard) == 'Начало который час' ]]
}
wait_for draft
snapshot recognized
xdotool key Right
tap 245 473
wait_for listening
xdotool key Escape
wait_for silent
sleep .55
snapshot voice-aborted
printf reset | xclip -selection clipboard
wait_for draft
[[ -z $(find "$dir/runtime" -type f -print -quit) ]]
echo 'Vosk, virtual source, insertion into the existing draft and cancellation OK'
LAB
