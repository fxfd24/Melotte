#!/usr/bin/env bash
# All keyboard, D-Bus, accessibility and screenshot fixtures run on a new X server.
set -euo pipefail
cd "$(dirname "$0")/.."
work=$(mktemp -d)
trap 'rm -rf -- "$work"' EXIT
mkdir -p -m 700 "$work"/{config,cache,data,runtime,state}
export HOME="$work" XDG_CONFIG_HOME="$work/config" XDG_CACHE_HOME="$work/cache"
export XDG_DATA_HOME="$work/data" XDG_RUNTIME_DIR="$work/runtime" XDG_STATE_HOME="$work/state"
export PULSE_SERVER=unix:"$work/no-audio" PIPEWIRE_REMOTE=offline-orbit
export XDG_SESSION_TYPE=x11 GDK_BACKEND=x11 LP_NUM_THREADS=2 OMP_THREAD_LIMIT=2
export ORBIT_TEST_HOME="$work" ORBIT_TEST_X11=1 GSETTINGS_BACKEND=memory
export XDG_DATA_DIRS="/usr/local/share:/usr/share:$PWD/target/lab/usr/share"
unset WAYLAND_DISPLAY DISPLAY DBUS_SESSION_BUS_ADDRESS AT_SPI_BUS_ADDRESS XAUTHORITY SESSION_MANAGER
xvfb-run -a -s '-screen 0 1280x1024x24 -nolisten tcp -noreset' dbus-run-session -- "$@"
