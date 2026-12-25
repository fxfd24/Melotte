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
    cargo build --locked --release --target-dir target --bin orbit-linux "$@"
    install -m 755 target/release/orbit-linux "$temp/$name"
    "$temp/$name" --version
}
build Orbit-Lite --features lite
build Orbit
mv -f "$temp/Orbit-Lite" "$temp/Orbit" target/test/
