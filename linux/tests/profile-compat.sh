#!/usr/bin/env bash
# Two historical application IDs, one temporary Secret Service. No host keyring.
set -euo pipefail
cd "$(dirname "$0")/.."
source tests/fixtures/test-binary.sh
tests/isolated.sh bash -s "$test_bin" <<'LAB'
source tests/fixtures/lab.sh
printf 'local-fixture' | gnome-keyring-daemon --components=secrets --unlock --foreground \
    --control-directory="$XDG_RUNTIME_DIR/keyring" >"$HOME/gk.log" 2>&1 &
wait_for test -S "$XDG_RUNTIME_DIR/keyring/control"
gdbus wait --session --timeout 15 org.freedesktop.secrets
"$1" --ignored --exact profile::tests::preview_key_compatibility
LAB
