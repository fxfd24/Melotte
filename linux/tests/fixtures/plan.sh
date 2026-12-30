#!/usr/bin/env bash
source tests/fixtures/lab.sh
mode=$ORBIT_FIXTURE_PLAN
/usr/bin/python3 tests/fixtures/ollama.py &
wait_for test -f "$HOME/listening"
echo '{"brain":"ollama:qwen3.5:4b","met_orbi":true,"motion":false,"performance":"Full"}' >"$profile"
start_client
wait_for active
tap 174 469
submit 'Заполни поле словом «Радуга»'
card() { local dim; dim=$(size); [[ $dim == 335x* && $dim != 335x513 && $dim != 335x116 ]] && active; }
wait_for card
snapshot "prepare-plan-$mode"
[[ ! -e "$HOME/request-1.json" && ! -e "$HOME/tags" ]]
xdotool key Return
wait_for test -f "$HOME/request-1.json"
case "$mode" in
    type)
        wait_for test -s "$HOME/request-2.json"
        wait_for card
        snapshot plan-choice
        if grep -q '^draft' "$HOME/app.log"; then exit 1; fi
        xdotool key Return
        entered() { grep -qx 'draft Радуга' "$HOME/app.log"; }
        returned() { entered || geometry_is 335x513; }
        if ! wait_for returned || ! entered; then
            sleep .35
            snapshot plan-rejected
            exit 1
        fi
        wait_for test -s "$HOME/request-3.json";;
    scan)
        wait_for card
        snapshot scan-review
        xdotool key Escape;;
    wait)
        wait_for test -s "$HOME/request-4.json";;
esac
geometry 335x513
sleep .35
snapshot "plan-$mode"
if [[ "$mode" == ask ]]; then
    xdotool windowactivate --sync "$win"
    sleep .18
    printf 'empty' | xclip -selection clipboard
    xdotool key Ctrl+a Ctrl+c
    sleep .25
    [[ $(xclip -selection clipboard -o) == 'Заполни поле словом «Радуга»' ]]
fi
if grep -q '^local attempt' "$HOME/app.log"; then exit 1; fi
if [[ $mode != type ]] && grep -q '^draft' "$HOME/app.log"; then exit 1; fi
case "$mode" in
    type) [[ ! -e "$HOME/request-4.json" ]];;
    wait) [[ ! -e "$HOME/request-5.json" ]];;
    *) [[ ! -e "$HOME/request-2.json" ]];;
esac
echo "Planner · $mode OK"
