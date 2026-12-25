#!/usr/bin/env bash
# Optional end-to-end check using pre-fetched, pinned files in a disposable profile.
set -euo pipefail
cd "$(dirname "$0")/.."
: "${ORBIT_ENGINE_FIXTURES:?Set ORBIT_ENGINE_FIXTURES as described in README.md}"
if [[ -z "${ORBIT_BIN:-}" ]]; then cargo build --locked; fi
tests/isolated.sh --loopback bash <<'LAB'
source tests/fixtures/lab.sh
start_wm
# The CPU path also runs on headless builders. The optional second run
# keeps the normal probe so the client can use the installed Vulkan driver.
if [[ ${ORBIT_TEST_VULKAN:-0} != 1 ]]; then
    export VK_DRIVER_FILES="$HOME/no-vulkan.json" VK_ICD_FILENAMES="$HOME/no-vulkan.json"
fi
gdbus call --session --dest org.a11y.Bus --object-path /org/a11y/bus --method org.freedesktop.DBus.Properties.Set org.a11y.Status ScreenReaderEnabled '<true>'
id=$(printf %s "$XDG_CONFIG_HOME" | sha256sum | cut -c1-24)
dir="$XDG_DATA_HOME/orbit/profiles/$id/models"
mkdir -p "$dir"
key=SmolLM2-135M-Instruct
mkdir -p "$dir/$key"
cp "$ORBIT_ENGINE_FIXTURES/$key-Q4_K_M.gguf" "$dir/$key/"
cp "$ORBIT_ENGINE_FIXTURES"/llama-b13368-bin-ubuntu-x64.tar.gz "$dir/"
if [[ ${ORBIT_TEST_VULKAN:-0} == 1 ]]; then
    cp "$ORBIT_ENGINE_FIXTURES"/llama-b13368-bin-ubuntu-vulkan-x64.tar.gz "$dir/"
fi
printf '{"performance":"Full","met_orbi":true,"motion":false,"brain":"%s"}' "$key" >"$profile"
start_client
wait_for active
sleep .5
snapshot ready
ask() {
    local question=$1
    submit "$question"
    printf reset | xclip -selection clipboard
    /usr/bin/python3 tests/fixtures/accessibility.py "$pid" copy-reply "$question" "$win"
    wait_for copied_answer "$question"
}
copied_answer() {
    local word
    word=$(get_clipboard)
    [[ -n "$word" && "$word" != reset && "$word" != "$1" ]]
}
ask 'Capital of France? One word.'
server=$(pgrep -P "$pid" -x llama-server)
[[ -n "$server" ]]
if [[ ${ORBIT_TEST_VULKAN:-0} == 1 ]]; then
    grep -Fq 'libggml-vulkan.so' "/proc/$server/maps"
fi
snapshot first-reply
ask 'A second city? One word.'
snapshot second-reply
[[ $(pgrep -P "$pid" -x llama-server) == "$server" ]]
submit 'List 500 names of cities, one per line.'
tap 291 471
stopped() { ! pgrep -P "$pid" -x llama-server >/dev/null; }
wait_for stopped
snapshot stopped
kill -0 "$pid"
echo 'Two turns with a real GGUF, local process reuse and Stop passed'
LAB
