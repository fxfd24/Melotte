#!/usr/bin/env bash
# Only a private model protocol fixture and local GTK fields, no actual messages.
set -euo pipefail
cd "$(dirname "$0")/.."
if [[ -z "${ORBIT_BIN:-}" ]]; then cargo build --locked; fi
for mode in type ask scan wrong unavailable wait; do
    echo "Plan · $mode"
    ORBIT_FIXTURE_PLAN="$mode" tests/isolated.sh --loopback \
        tests/fixtures/gtk.sh single bash tests/fixtures/plan.sh
done
