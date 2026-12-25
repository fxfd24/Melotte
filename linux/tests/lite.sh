#!/usr/bin/env bash
# Pass either a normal build (tested with --lite) or the fixed Lite variant.
set -euo pipefail
cd "$(dirname "$0")/.."
if [[ -z "${ORBIT_BIN:-}" ]]; then cargo build --locked; fi
tests/isolated.sh --loopback bash <<'LAB'
source tests/fixtures/lab.sh
start_wm
flags=()
if ! "$binary" --version | grep -q '^Atleyra Lite '; then flags+=(--lite); fi
printf '{"layout":' >"$profile"
start_client "${flags[@]}"
geometry 335x513
wait_for active
snapshot lite-recovery
tap 119 246
submit нет
xdotool key Escape
geometry 58x41
stop_client
echo '{"met_orbi":true,"motion":true,"performance":"Full","brain":"ollama:qwen3.5:4b"}' >"$profile"
# With no animation there may be no later frame to repair a blank tray startup.
start_client "${flags[@]}" --tray
geometry 58x41
snapshot lite-island
tap 29 20
geometry 335x513
wait_for active
tap 78 470
snapshot lite-models
xdotool key Escape
sleep .25
xdotool key Ctrl+comma
sleep .3
tap 143 205
geometry 335x417
tap 171 58
center=$(timeout 8 xdotool search --all --onlyvisible --sync --pid "$pid" --name '^Atleyra .' | head -1)
sleep .45
snapshot fixed-lite "$center"
tap 760 383 "$center"
sleep .4
snapshot fixed-after "$center"
# The forced mode must neither enable large models nor overwrite the
# preference previously selected in a normal build.
grep -q '"performance": *"Full"' "$profile"
grep -q 'ollama:qwen3.5:4b' "$profile"
xdotool key Escape
sleep .3
tap 29 20
geometry 335x513
submit 'Оставь только планету'
submit 'Часы и плеер'
wait_for grep -q '"Clock"' "$profile"
xdotool key Escape
geometry 133x36
stop_client
start_client "${flags[@]}" --tray
geometry 133x36
echo 'Lite + corrupt configuration + fixed mode + local commands + restart OK'
LAB
