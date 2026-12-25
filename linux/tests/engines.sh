#!/usr/bin/env bash
# No network downloads. Supply only the pinned CPU, Vulkan and Vosk runtimes.
set -euo pipefail
cd "$(dirname "$0")/.."
: "${ORBIT_ENGINE_FIXTURES:?Set ORBIT_ENGINE_FIXTURES to the directory of verified Linux runtime archives}"
source tests/fixtures/test-binary.sh
tests/isolated.sh --loopback "$test_bin" --ignored --exact runtime::tests::linux_binaries brain::tests::llama_protocol --test-threads=1
