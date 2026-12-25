#!/usr/bin/env bash
# Build the exact release files. Only the publisher can sign and upload them.
set -euo pipefail
cd "$(dirname "$0")/.."
out="$PWD/target/packages"
mkdir -p "$out"
version=$(cat ../VERSION)
for variant in full lite; do
    suffix=''
    flags=()
    label='Atleyra'
    if [[ $variant == lite ]]; then
        suffix=-Lite
        flags=(--features lite)
        label='Atleyra Lite'
    fi
    cargo build --locked --release -p atleyra-linux "${flags[@]}"
    bin="Atleyra-Linux${suffix}-x86_64"
    install -m755 target/release/atleyra-linux "$out/$bin"
    test "$("$out/$bin" --version)" = "$label $version · Linux x86_64"
    python3 - "$out/$bin" "$version" "$variant" <<'PY'
from pathlib import Path
import sys
exe = Path(sys.argv[1]).read_bytes()
assert exe[:6] == b'\x7fELF\x02\x01' and exe[18:20] == b'\x3e\x00'
assert f'Atleyra/Linux/x86_64/{sys.argv[2]}/{sys.argv[3]}\0'.encode() in exe
assert 0 < len(exe) < 200 * 1024 * 1024
PY
    timeout 60s tests/isolated.sh bash tests/installed.sh "$out/$bin" "$suffix"
done
cd "$out"
sha256sum Atleyra-Linux-x86_64 Atleyra-Linux-Lite-x86_64 > SHA256SUMS-Linux.txt
