#!/usr/bin/env bash
# The previous executable is supplied explicitly. Both installs and all data
# live on the private bus under a disposable HOME, never the tester's profile.
set -euo pipefail
[[ $# == 1 ]] || { echo "Usage: tests/profile-transition.sh /path/to/previous/full-edition" >&2; exit 2; }
previous=$(realpath "$1")
cd "$(dirname "$0")/.."
if [[ -z "${ORBIT_BIN:-}" ]]; then cargo build --locked; fi
tests/isolated.sh --loopback bash -s "$previous" <<'LAB'
source tests/fixtures/lab.sh
case "$("$1" --version)" in
    "Orbit 2.2.1 · Linux x86_64") product=Orbit; cover=Orbi; dir=orbit;;
    "Atleyra 2.3.0 · Linux x86_64") product=Atleyra; cover=Aylbi; dir=atleyra;;
    *) echo "Expected Orbit 2.2.1 or Atleyra 2.3.0, full edition" >&2; exit 2;;
esac
start_wm
printf 'local-fixture' | gnome-keyring-daemon --components=secrets --unlock --foreground \
    --control-directory="$XDG_RUNTIME_DIR/keyring" >"$HOME/gk.log" 2>&1 &
wait_for test -S "$XDG_RUNTIME_DIR/keyring/control"
gdbus wait --session --timeout 15 org.freedesktop.secrets
old="$XDG_DATA_HOME/$dir/app/full/$product"
new="$XDG_DATA_HOME/atleyra/app/full/Atleyra"
auto="$XDG_CONFIG_HOME/autostart/orbit.desktop"
"$1" --install
printf '{"met_orbi":true,"motion":false,"view":"Clock","save_chats":true,"learn_skills":false,"music":{"cover":"%s"}}\n' \
    "$cover" >"$profile"
client_title="$product" binary="$old" start_client
wait_for active
question='Орби, оставь только планету'
history_ready() {
    [[ -d "$XDG_DATA_HOME/orbit/profiles" ]] || return 1
    chats=$(find "$XDG_DATA_HOME/orbit/profiles" -name chats.dat -type f -print -quit)
    [[ -n "$chats" && -s "$chats" ]]
}
history_changed() { [[ $(stat -c '%i %y' "$chats") != "$before" ]]; }
# Do not replace the X11 clipboard while a slow first launch is still
# handling the preceding paste. Wait for the encrypted turn on disk.
tap 164 424
submit "$question"
wait_for history_ready
before=$(stat -c '%i %y' "$chats")
submit нет
wait_for history_changed
if grep -aFq "$question" "$chats"; then exit 1; fi
xdotool key Ctrl+comma
sleep .3
tap 143 205
geometry 335x417
sleep .3
tap 119 247
wait_for test -s "$auto"
wait_for grep -qF "$old" "$auto"
stop_client
sha256sum "$chats" >"$HOME/before"
"$binary" --install
grep -qF "$new" "$auto"
grep -qF 'Name=Atleyra' "$auto"
sha256sum --check "$HOME/before"
binary="$new" start_client --tray
geometry 133x36
tap 114 20
geometry 335x513
wait_for active
tap 166 28
tap 132 151
snapshot "history-from-$product"
printf reset | xclip -selection clipboard
tap 294 72
[[ $(xclip -selection clipboard -o) == "$question" ]]
before=$(stat -c '%i %y' "$chats")
submit 'Айлби, оставь только планету'
wait_for history_changed
submit 'только айлби'
wait_for grep -q '"Planet"' "$profile"
grep -q '"learn_skills": false' "$profile"
grep -q '"cover": "Orbi"' "$profile"
stop_client
"$binary" --uninstall
[[ -s "$chats" && -f "$profile" && ! -e "$auto" && ! -e "$new" ]]
if [[ "$product" == Orbit ]]; then
    # Check that Orbit reads the new view. Its original --tray build can
    # leave a static planet transparent on startup, so fold the old chat.
    client_title=Orbit binary="$old" start_client
    wait_for active
    xdotool key Escape
    geometry 58x41
    /usr/bin/python3 tests/fixtures/first_frame.py "$win"
    stop_client
fi
echo "Profile, history, learning refusal and autostart from $product OK"
LAB
