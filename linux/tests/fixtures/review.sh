#!/usr/bin/env bash
source tests/fixtures/lab.sh
mode=$1
if [[ "$mode" == overlay ]]; then
    xcompmgr -n >"$HOME/compositor.log" 2>&1 &
    sleep .25
fi
echo '{"met_orbi":true,"motion":false,"brain":"ollama:qwen3.5:4b","performance":"Full"}' >"$profile"
start_client
geometry 335x513
wait_for active
tap 176 473
if [[ "$mode" == single ]]; then
    submit 'Открой в приложении Пример чат „Роман“ и отправь сообщение „Встречаемся в пять?“'
elif [[ "$mode" == unrelated ]]; then
    submit 'Открой в приложении Меридиан чат «Роман» и отправь сообщение «Встречаемся в пять?»'
    sleep .5
    geometry 335x513
    snapshot unrelated
    if grep -Eq '^(local attempt|draft)' "$HOME/app.log"; then exit 1; fi
    echo 'Unrelated application with a matching recipient rejected'
    exit 0
else
    submit 'Отправь в чат «Роман» сообщение «Встречаемся в пять?»'
fi
on_card() { local dim; dim=$(size); [[ $dim == 335x* && $dim != 335x513 && $dim != 335x116 ]] && active; }
wait_for on_card
snapshot "prepare-$mode"
first=$(size)
xdotool key Ctrl+Return
sleep .3
geometry_is "$first"
if [[ "$mode" == cancel ]]; then
    xdotool key Escape
elif [[ "$mode" == keyboard ]]; then
    xdotool key Tab
    sleep .25
    snapshot keyboard-cancel
    xdotool key Return
else
    xdotool keydown Return sleep .7
    geometry_is "$first"
    xdotool keyup Return
fi
if [[ "$mode" == overlay ]]; then
    # The pointer must be click-through and must not steal focus or Esc.
    pointer=$(timeout 5 xdotool search --all --onlyvisible --sync --pid "$pid" --name '^Atleyra .' | head -1)
    [[ $(xdotool getwindowname "$pointer") == 'Atleyra — Указатель' ]]
    [[ $(xdotool getactivewindow) == "$ORBIT_FIXTURE_ID" ]]
    xdotool mousemove --window "$ORBIT_FIXTURE_ID" 220 165
    if xdotool getmouselocation --shell | grep -qx "WINDOW=$pointer"; then exit 1; fi
    xdotool key Escape
elif [[ "$mode" =~ ^(single|alternate|qt|stop|changed|switched|recipient)$ ]]; then
    wait_for grep -qx 'draft Встречаемся в пять?' "$HOME/app.log"
    wait_for on_card
    snapshot "decision-$mode"
    if grep -q '^local attempt' "$HOME/app.log"; then exit 1; fi
    if [[ "$mode" == stop ]]; then
        xdotool key Escape
    elif [[ "$mode" == recipient ]]; then
        kill -USR1 "$ORBIT_FIXTURE_PID"
    elif [[ "$mode" == switched ]]; then
        # A second process with the very same window title is still a new target.
        /usr/bin/python3 tests/fixtures/window.py single >"$HOME/other.log" 2>&1 &
        other=$(timeout 8 xdotool search --all --onlyvisible --sync --pid "$!" --name 'Роман' | head -1)
        xdotool windowactivate --sync "$other"
        geometry 335x513
        if grep -Eq '^(local attempt|draft)' "$HOME/other.log"; then exit 1; fi
    else
        if [[ "$mode" == changed ]]; then
            kill -USR1 "$ORBIT_FIXTURE_PID"
            wait_for grep -qx 'draft Другая фраза' "$HOME/app.log"
        fi
        xdotool keydown Return sleep .85 keyup Return
    fi
fi
geometry 335x513
sleep .4
snapshot "result-$mode"
case "$mode" in
    single|alternate|qt)
        grep -qx 'local attempt 1 Встречаемся в пять?' "$HOME/app.log"
        [[ $(grep -c '^local attempt' "$HOME/app.log") == 1 ]];;
    changed|stop|recipient|switched)
        if grep -q '^local attempt' "$HOME/app.log"; then exit 1; fi;;
    *)
        if grep -Eq '^(local attempt|draft)' "$HOME/app.log"; then exit 1; fi;;
esac
if grep -R -F 'Встречаемся' "$XDG_CONFIG_HOME/orbit" --include='*.json'; then exit 1; fi
echo "$mode OK"
