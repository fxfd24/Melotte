"""One local URI source and drop target, without a real file manager."""
import os
from pathlib import Path

import gi

gi.require_version("Gtk", "3.0")
gi.require_version("Gdk", "3.0")
from gi.repository import Gdk, Gtk

assert os.environ["ORBIT_TEST_X11"] == "1"
assert os.environ["ORBIT_TEST_HOME"] == os.environ["HOME"]

item = Path.home() / "Заметка #3.txt"
item.write_text("demo", encoding="utf-8")
view = Gtk.Window(title="Shelf Fixture")
view.set_default_size(360, 340)
box = Gtk.Box(orientation=Gtk.Orientation.VERTICAL)
source = Gtk.Button(label="Файл")
sink = Gtk.Button(label="Получатель")
box.pack_start(source, True, True, 0)
box.pack_start(sink, True, True, 0)
view.add(box)
targets = [Gtk.TargetEntry.new("text/uri-list", 0, 0)]
source.drag_source_set(Gdk.ModifierType.BUTTON1_MASK, targets, Gdk.DragAction.COPY)
sink.drag_dest_set(Gtk.DestDefaults.ALL, targets, Gdk.DragAction.COPY)


def begin(widget, context, selection, info, time):
    print("offer", flush=True)
    selection.set_uris([item.as_uri()])


def receive(widget, context, x, y, selection, info, time):
    from urllib.parse import unquote
    urls = [unquote(s) for s in selection.get_uris()]
    ok = urls == [unquote(item.as_uri())]
    print("received" if ok else "unexpected", flush=True)
    Gtk.drag_finish(context, ok, False, time)


source.connect("drag-data-get", begin)
sink.connect("drag-data-received", receive)
view.show_all()
view.move(20, 365)
Gtk.main()
