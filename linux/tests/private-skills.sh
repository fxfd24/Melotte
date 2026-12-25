#!/usr/bin/env bash
# No sound is played. Only virtual sinks and a temporary, empty keyring.
set -euo pipefail
cd "$(dirname "$0")/.."
if [[ -z "${ORBIT_BIN:-}" ]]; then cargo build --locked; fi
tests/isolated.sh bash <<'LAB'
source tests/fixtures/lab.sh
start_wm
printf 'local-fixture' | gnome-keyring-daemon --components=secrets --unlock --foreground \
    --control-directory="$XDG_RUNTIME_DIR/keyring" >"$HOME/gk.log" 2>&1 &
pulseaudio --daemonize=no --use-pid-file=no --disable-shm=yes --exit-idle-time=-1 -n \
    --load="module-native-protocol-unix socket=$HOME/no-audio" \
    --load="module-null-sink sink_name=example" \
    --load="module-null-sink sink_name=other" >"$HOME/pa.log" 2>&1 &
wait_for test -S "$HOME/no-audio"
wait_for test -S "$XDG_RUNTIME_DIR/keyring/control"
gdbus wait --session --timeout 15 org.freedesktop.secrets
pactl set-default-sink example
echo '{"met_orbi":true,"motion":false}' >"$profile"
start_client
geometry 335x513
wait_for active
review() { [[ $(size) == 335x170 ]]; }
run_command() {
    submit "$1"
    snapshot command
    wait_for review
    xdotool key Return
    geometry 335x513
    sleep .25
}
volume() { pactl get-sink-volume "$1" | grep -q " $2%"; }
for _ in 1 2 3; do
    pactl set-sink-volume example 60%
    run_command 'Громкость 20%'
    wait_for volume example 20
    run_command 'Поставь таймер на 25 минут'
done
xdotool key Ctrl+comma
sleep .15
tap 160 106
center=$(timeout 8 xdotool search --all --onlyvisible --sync --pid "$pid" --name '^Atleyra .' | head -1)
sleep .45
snapshot skills "$center"
skill_file=$(find "$XDG_DATA_HOME/orbit" -name skills.dat -type f -print -quit)
test -s "$skill_file"
if grep -aFq 'Фокус' "$skill_file"; then exit 1; fi
tap 730 321 "$center"
xdotool key Ctrl+a
paste 'Мой пример'
xdotool key Return
sleep .2
tap 767 137 "$center"
snapshot skills-off "$center"
wait_for grep -q '"learn_skills": false' "$profile"
stop_client
pactl set-default-sink other
pactl set-sink-volume example 45%
pactl set-sink-volume other 70%
start_client
wait_for active
run_command 'Запусти навык Мой пример'
wait_for volume other 20
volume example 45
grep -q '"learn_skills": false' "$profile"
snapshot skill-restart
# Encrypted history is separate and off by default.
submit 'Оставь только планету'
[[ -z $(find "$XDG_DATA_HOME/orbit" -name chats.dat) ]]
tap 166 28
tap 96 481
xdotool key Return
wait_for grep -q '"save_chats": true' "$profile"
chats=$(find "$XDG_DATA_HOME/orbit" -name chats.dat -type f -print -quit)
test -s "$chats"
if grep -aFq 'только планету' "$chats"; then exit 1; fi
stop_client
start_client
geometry 335x513
wait_for active
# Restart starts on a blank chat. Reopen the stored one and verify its text.
tap 166 28
tap 132 151
snapshot history
printf reset | xclip -selection clipboard
tap 294 72
[[ $(xclip -selection clipboard -o) == 'Оставь только планету' ]]
tap 166 28
tap 96 481
xdotool key Return
wait_for grep -q '"save_chats": false' "$profile"
[[ ! -e "$chats" && -e "$skill_file" ]]
echo 'private-skills + audio + history OK'
LAB
