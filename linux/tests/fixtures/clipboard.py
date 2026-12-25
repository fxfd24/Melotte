"""Serve one test selection until an X11 client actually requests its text."""
import os
from pathlib import Path
import sys

assert os.environ["ORBIT_TEST_X11"] == "1"
assert os.environ["ORBIT_TEST_HOME"] == os.environ["HOME"]
os.environ["NO_AT_BRIDGE"] = "1"
import gi

gi.require_version("Gtk", "3.0")
gi.require_version("Gdk", "3.0")
from gi.repository import Gdk, GLib, Gtk

selection = Gdk.SELECTION_CLIPBOARD
if len(sys.argv) == 1:
    value = Gtk.Clipboard.get(selection).wait_for_text()
    if value is None:
        raise SystemExit("No text on the test clipboard")
    sys.stdout.write(value)
else:
    folder = Path(sys.argv[1])

    def send(_owner, data, _info, _timestamp):
        if data.set_text(sys.argv[2], -1):
            GLib.idle_add((folder / "served").touch)

    owner = Gtk.Invisible()
    owner.connect("selection-get", send)
    owner.connect("selection-clear-event", lambda *_: Gtk.main_quit())
    for name in ("UTF8_STRING", "text/plain;charset=utf-8", "TEXT", "STRING"):
        Gtk.selection_add_target(owner, selection, Gdk.Atom.intern(name, False), 0)
    if not Gtk.selection_owner_set(owner, selection, Gdk.CURRENT_TIME):
        raise SystemExit("Cannot own the test clipboard")
    Gdk.Display.get_default().sync()
    (folder / "ready").touch()
    GLib.timeout_add_seconds(60, Gtk.main_quit)
    Gtk.main()
