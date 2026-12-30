"""Private D-Bus host for StatusNotifierItem and the GNOME extensions query."""
import os
from pathlib import Path
import sys

import dbus
import dbus.service
from dbus.mainloop.glib import DBusGMainLoop
from gi.repository import GLib

assert os.environ["ORBIT_TEST_X11"] == "1"
assert os.environ["ORBIT_TEST_HOME"] == os.environ["HOME"]
WATCHER = "org.kde.StatusNotifierWatcher"
EXTENSIONS = "org.gnome.Shell.Extensions"
REGISTRATION = Path.home() / "indicator"


class Watcher(dbus.service.Object):
    @dbus.service.method(WATCHER, in_signature="s", sender_keyword="sender")
    def RegisterStatusNotifierItem(self, name, sender):
        REGISTRATION.write_text(sender)


class Extensions(dbus.service.Object):
    @dbus.service.method(EXTENSIONS, in_signature="s", out_signature="a{sv}")
    def GetExtensionInfo(self, name):
        assert name == "atleyra-notices@fxfd24.github.io"
        return {"state": dbus.Double(1)}


DBusGMainLoop(set_as_default=True)
bus = dbus.SessionBus()
if sys.argv[1] == "serve":
    host = Watcher(dbus.service.BusName(WATCHER, bus), "/StatusNotifierWatcher")
    extension = Extensions(dbus.service.BusName(EXTENSIONS, bus), "/org/gnome/Shell/Extensions")
    (Path.home() / "host").touch()
    GLib.MainLoop().run()
else:
    owner = REGISTRATION.read_text()
    item = bus.get_object(owner, "/StatusNotifierItem")
    props = dbus.Interface(item, "org.freedesktop.DBus.Properties")
    assert props.Get("org.kde.StatusNotifierItem", "Title") == "Atleyra"
    if sys.argv[1] == "activate":
        dbus.Interface(item, "org.kde.StatusNotifierItem").Activate(1, 1)
    else:
        menu = dbus.Interface(bus.get_object(owner, "/MenuBar"), "com.canonical.dbusmenu")
        _, (_, _, items) = menu.GetLayout(0, -1, ["label"])
        labels = {str(data.get("label")): i for i, data, _ in items}
        assert sys.argv[1] in labels, list(labels)
        menu.Event(labels[sys.argv[1]], "clicked", dbus.Int32(0, variant_level=1), 0)
