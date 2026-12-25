#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
source tests/fixtures/test-binary.sh
export ORBIT_OCR_FIXTURES=${ORBIT_OCR_FIXTURES:-${TESSDATA_PREFIX:-/usr/share/tesseract-ocr/5/tessdata}}
modes=(single duplicate password title focus)
if [[ -f "$ORBIT_OCR_FIXTURES/rus.traineddata" && -f "$ORBIT_OCR_FIXTURES/eng.traineddata" ]]; then
    modes+=(capture)
else
    echo 'Skipping OCR. Tesseract 5 and the rus and eng dictionaries are required.'
fi
for mode in "${modes[@]}"; do
    echo "GTK lab · $mode"
    ORBIT_FIXTURE_MODE="$mode" tests/isolated.sh tests/fixtures/gtk.sh "$mode" "$test_bin" --ignored --exact lab::selected_gtk_window
done
