# shellcheck shell=bash
# Resolve the test executable before switching to a fresh XDG profile.
# Cargo and rustup must retain their normal HOME while compiling.
set -euo pipefail
test_features=()
if [[ ${ORBIT_TEST_LITE:-0} == 1 ]]; then
    test_features+=(--features lite)
fi
test_bin=$(cargo test --locked --lib -p atleyra-linux "${test_features[@]}" --no-run --message-format=json | /usr/bin/python3 -c '
import json, sys
bins = [o["executable"] for s in sys.stdin if (o := json.loads(s)).get("executable")]
if len(bins) != 1:
    raise SystemExit("Expected one Rust test binary")
print(bins[0])')

[[ -x "$test_bin" ]] || { echo "Missing Rust test executable" >&2; exit 1; }
