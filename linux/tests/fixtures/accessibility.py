"""Read the AT-SPI tree of our own Atleyra process in the private test bus."""
import os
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
        if expected.startswith("turns-"):
            turns = int(expected.removeprefix("turns-"))
            return ("Отправить" in names and "Стоп" not in names and
                    sum(n.get_name() == "Скопировать" for n in tree) == 2 * turns)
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
    for _ in range(1200 if expected.startswith("turns-") else 20):
        if inspect():
            print(f"AT-SPI · {expected} OK")
            break
        time.sleep(.1)
    else:
        raise SystemExit(f"Unexpected focus or controls for {expected}")
finally:
    Atspi.exit()
