"""Check AT-SPI controls of our own Atleyra process on the private test bus."""
import os
import subprocess
import sys
import time

import gi
gi.require_version("Atspi", "2.0")
from gi.repository import Atspi

assert os.environ["ORBIT_TEST_HOME"] == os.environ["HOME"]
assert os.environ["ORBIT_TEST_X11"] == "1"
pid = int(sys.argv[1])
expected = sys.argv[2]


def nodes(item, depth=0):
    if depth > 12:
        return
    yield item
    for i in range(min(item.get_child_count(), 256)):
        child = item.get_child_at_index(i)
        if child is not None:
            yield from nodes(child, depth + 1)


def inspect():
    desktop = Atspi.get_desktop(0)
    for i in range(desktop.get_child_count()):
        app = desktop.get_child_at_index(i)
        if app is None or app.get_process_id() != pid:
            continue
        tree = list(nodes(app))
        names = {node.get_name() for node in tree}
        if expected == "city-pending":
            return "Стоп" in names and "Отправить" not in names
        if expected == "city-idle":
            return "Отправить" in names and "Стоп" not in names
        if expected == "widgets":
            return {"Плеер", "Время", "Файлы", "Система"} <= names
        if expected == "timer":
            return {"Убавить минуту", "Добавить минуту", "Запустить"} <= names
        if expected == "stopwatch":
            return {"Круг", "Запустить"} <= names and "Убавить минуту" not in names
        if expected == "copy-reply":
            if "Отправить" not in names or "Стоп" in names:
                return False
            # AccessKit omits controls scrolled out of view. A long reply
            # can hide all copy buttons. Find the answer after this prompt,
            # even if previous turns are outside the visible viewport.
            for index, node in enumerate(tree):
                if node.get_name() == sys.argv[3] and node.get_role() == Atspi.Role.LABEL:
                    for button in tree[index + 1:]:
                        if (button.get_name() == "Скопировать" and
                                button.get_role() == Atspi.Role.PUSH_BUTTON):
                            return button.get_action_iface().do_action(0)
            subprocess.run(["xdotool", "mousemove", "--window", sys.argv[4],
                            "115", "200", "click", "4"], check=True, timeout=3)
            return False
        if expected in ("offer", "no-offer"):
            return ("Действия" in names and
                    ("Перенести в «Действия»" in names) == (expected == "offer"))
        if expected in ("reading", "bottom"):
            return ("Действия" in names and
                    ("К последнему ответу" in names) == (expected == "reading"))
        focused = [n for n in tree if n.get_state_set().contains(Atspi.StateType.FOCUSED)]
        if len(focused) != 1:
            continue
        focus = focused[0]
        if expected == "compact":
            if focus.get_name() == "Открыть чат с Айлби":
                assert focus.get_role() == Atspi.Role.PUSH_BUTTON
                return "Отправить" not in names
        elif expected == "editor":
            if focus.get_name().startswith("Сообщение Айлби"):
                assert focus.get_role() == Atspi.Role.ENTRY
                controls = {"Действия", "Смена модели", "Микрофон", "Отправить"}
                return controls <= names and "Открыть чат с Айлби" not in names
        elif expected == "tab" and focus.get_role() == Atspi.Role.PUSH_BUTTON:
            return True
    return False


Atspi.init()
try:
    # AccessKit publishes visibility changes after the next painted frame.
    time.sleep(.4)
    for _ in range(1200 if expected == "copy-reply" else 20):
        if inspect():
            print(f"AT-SPI · {expected} OK")
            break
        time.sleep(.1)
    else:
        raise SystemExit(f"Unexpected focus or controls for {expected}")
finally:
    Atspi.exit()
