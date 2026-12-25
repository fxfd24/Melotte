#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
cargo_args=(--locked --lib -p atleyra-linux)
test_bin=$(cargo test "${cargo_args[@]}" --no-run --message-format=json | /usr/bin/python3 -c 'import json,sys; print(next(o["executable"] for s in sys.stdin if (o:=json.loads(s)).get("executable")))')
for mode in single duplicate password title capture; do
    echo "GTK lab · $mode"
    ORBIT_FIXTURE_MODE="$mode" tests/isolated.sh tests/fixtures/gtk.sh "$mode" "$test_bin" --ignored --exact lab::selected_gtk_window
done
