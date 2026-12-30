#!/usr/bin/env bash
# All keyboard, D-Bus, accessibility and screenshot fixtures run on a new X server.
set -euo pipefail
cd "$(dirname "$0")/.."
if [[ ${1:-} == --loopback ]]; then
    shift
    ORBIT_PARENT_NET=$(readlink /proc/self/ns/net)
    export ORBIT_PARENT_NET
    exec unshare --user --map-root-user --net bash -ec '
        [[ $(readlink /proc/self/ns/net) != "$ORBIT_PARENT_NET" ]]
        ip link set dev lo up
        exec tests/isolated.sh "$@"
    ' bash "$@"
fi
work=$(mktemp -d /tmp/orbit-lab.XXXXXXXX)
trap 'rm -rf -- "$work"' EXIT
mkdir -m 700 "$work"/{config,cache,data,runtime,state}
export HOME="$work" XDG_CONFIG_HOME="$work/config" XDG_CACHE_HOME="$work/cache"
export XDG_DATA_HOME="$work/data" XDG_RUNTIME_DIR="$work/runtime" XDG_STATE_HOME="$work/state"
export PULSE_SERVER=unix:"$work/no-audio" PIPEWIRE_REMOTE=offline-orbit
export XDG_SESSION_TYPE=x11 GDK_BACKEND=x11 LP_NUM_THREADS=2 OMP_THREAD_LIMIT=2
export ORBIT_TEST_HOME="$work" ORBIT_TEST_X11=1 GSETTINGS_BACKEND=memory GIO_USE_VFS=local
export XDG_DATA_DIRS="/usr/local/share:/usr/share:$PWD/target/lab/usr/share"
unset IBUS_ADDRESS GTK_MODULES XDG_SESSION_ID SESSION_MANAGER SSH_AUTH_SOCK
export XMODIFIERS=@im=none GTK_IM_MODULE=gtk-im-context-simple QT_IM_MODULE=compose
unset WAYLAND_DISPLAY DISPLAY DBUS_SESSION_BUS_ADDRESS AT_SPI_BUS_ADDRESS XAUTHORITY GNOME_KEYRING_CONTROL
# The private bus must not auto-start the host desktop portals, file mounts,
# accounts or keyring. The only required D-Bus activation is AT-SPI. Tests
# for a keyring, tray host or player start their own services explicitly.
mkdir "$work/services"
cp /usr/share/dbus-1/services/org.a11y.Bus.service "$work/services/"
cat >"$work/session.conf" <<XML
<busconfig>
  <type>session</type>
  <listen>unix:tmpdir=$work/runtime</listen>
  <auth>EXTERNAL</auth>
  <servicedir>$work/services</servicedir>
  <policy context="default">
    <allow send_destination="*"/>
    <allow receive_sender="*"/>
    <allow own="*"/>
  </policy>
</busconfig>
XML
xvfb-run -a -s '-screen 0 1280x1024x24 -nolisten tcp -noreset' dbus-run-session --config-file="$work/session.conf" -- "$@"
