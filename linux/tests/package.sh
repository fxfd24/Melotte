#!/usr/bin/env bash
# Build the exact release files. Only the publisher can sign and upload them.
set -euo pipefail
cd "$(dirname "$0")/.."
out="$PWD/target/packages"
mkdir -p "$out"
version=$(python3 -c 'import tomllib; print(tomllib.load(open("client/Cargo.toml","rb"))["package"]["version"])')
root_version=$(tr -d '\r\n' < ../VERSION)
materials=..
if [[ "$version" != "$root_version" ]]; then
    [[ "$root_version" == 2.2.1 && "$version" == 2.3.0 ]] || { echo 'Version mismatch' >&2; exit 1; }
    materials=compat/2.3.0
fi
if [[ -z "${SOURCE_DATE_EPOCH:-}" ]]; then
    SOURCE_DATE_EPOCH=$(git log -1 --format=%ct 2>/dev/null || stat -c %Y client/Cargo.toml)
fi
export SOURCE_DATE_EPOCH
[[ "$SOURCE_DATE_EPOCH" =~ ^[0-9]+$ ]]
python3 tests/notices.py "$out/Atleyra-Linux-Notices.txt"
tests/build-pair.sh
for variant in full lite; do
    suffix=''
    label='Atleyra'
    if [[ $variant == lite ]]; then
        suffix=-Lite
        label='Atleyra Lite'
    fi
    bin="Atleyra-Linux${suffix}-x86_64"
    install -m755 "target/test/Atleyra$suffix" "$out/$bin"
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
    stage="$PWD/target/linux-$variant"
    mkdir -p "$stage"
    install -m755 "$out/$bin" "$stage/Atleyra$suffix"
    install -m644 "$out/Atleyra-Linux-Notices.txt" "$stage/NOTICES.txt"
    install -m644 "$materials/THIRD_PARTY.md" "$stage/THIRD_PARTY.md"
    sed "s/@EXE@/Atleyra$suffix/g" docs/START.txt > "$stage/README.txt"
    chmod 644 "$stage/README.txt"
    tar -C "$stage" --sort=name --owner=0 --group=0 --numeric-owner --mtime="@$SOURCE_DATE_EPOCH" \
        -cf - "Atleyra$suffix" README.txt NOTICES.txt THIRD_PARTY.md | gzip -n > "$out/$bin.tar.gz"
done
cd "$out"
sha256sum Atleyra-Linux-{,Lite-}x86_64{,.tar.gz} Atleyra-Linux-Notices.txt > SHA256SUMS-Linux.txt
