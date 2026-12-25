#!/usr/bin/env bash
# Unsigned local copies for testing. Both variants share Cargo's output name.
set -euo pipefail
cd "$(dirname "$0")/.."
mkdir -p target/test
temp=$(mktemp -d target/test/.stage-XXXXXXXX)
trap 'rm -rf -- "$temp"' EXIT
build() {
    local name=$1
    shift
    cargo build --locked --release --target-dir target --bin atleyra-linux "$@"
    install -m 755 target/release/atleyra-linux "$temp/$name"
    "$temp/$name" --version
}
build Atleyra-Lite --features lite
build Atleyra
mv -f "$temp/Atleyra-Lite" "$temp/Atleyra" target/test/
