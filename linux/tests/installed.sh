#!/usr/bin/env bash
set -euo pipefail
test "${ORBIT_TEST_X11:-}" = 1
test "$HOME" = "${ORBIT_TEST_HOME:?}"
bin=$1
suffix=$2
name="Atleyra$suffix"
desktop="$XDG_DATA_HOME/applications/io.github.fxfd24.$name.desktop"
variant=full
if [[ -n $suffix ]]; then variant=lite; fi
installed="$XDG_DATA_HOME/atleyra/app/$variant/$name"
mkdir -p "$XDG_CONFIG_HOME/orbit"
printf '{}\n' > "$XDG_CONFIG_HOME/orbit/settings.json"
"$bin" --install
cmp "$bin" "$installed"
test -x "$installed"
test -f "$desktop"
grep -q '^Name=Atleyra' "$desktop"
"$bin" --install
"$installed" --version
"$installed" --uninstall
test ! -e "$desktop"
test ! -e "$installed"
test -f "$XDG_CONFIG_HOME/orbit/settings.json"
