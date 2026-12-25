#!/usr/bin/env bash
# Exact quotations use the deterministic route, with no network or model calls.
set -euo pipefail
cd "$(dirname "$0")/.."
if [[ -z "${ORBIT_BIN:-}" ]]; then cargo build --locked; fi
modes=(single alternate cancel keyboard stop duplicate password occupied changed recipient switched unrelated overlay)
if /usr/bin/python3 -c 'from PyQt5 import QtWidgets' 2>/dev/null; then
    modes+=(qt)
else
    echo 'Skipping the additional Qt application. Install python3-pyqt5 to enable it.'
fi
for mode in "${modes[@]}"; do
    echo "Review · $mode"
    tests/isolated.sh tests/fixtures/gtk.sh "$mode" bash tests/fixtures/review.sh "$mode"
done
