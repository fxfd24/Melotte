"""Local GTK fixture. Nothing is sent outside this process."""
import os
import sys
import gi

gi.require_version("Gtk", "3.0")
from gi.repository import GLib, Gtk

assert os.getenv("ORBIT_TEST_X11") == "1"
GLib.set_prgname("AtleyraExample")
mode = sys.argv[1] if len(sys.argv) > 1 else "single"
name = "Роман"
window = Gtk.Window(title="Роман @ Пример")
window.set_default_size(520, 390)
window.set_border_width(18)
window.connect("destroy", Gtk.main_quit)
box = Gtk.Box(orientation=Gtk.Orientation.VERTICAL, spacing=12)
window.add(box)
label = Gtk.Label()
label.set_markup('<span size="xx-large">Email  roman@example.test</span>')
box.pack_start(label, True, True, 0)
row = Gtk.ListBox()
for _ in range(2 if mode == "duplicate" else 1):
    item = Gtk.ListBoxRow()
    item.add(Gtk.Label(label=name))
    item.get_accessible().set_name(name)
    row.add(item)
box.pack_start(row, True, True, 0)
row.select_row(row.get_row_at_index(0))
field = Gtk.Entry()
field.get_accessible().set_name("Сообщение")
field.set_placeholder_text("Сообщение")
if mode == "password":
    field.set_visibility(False)
    field.set_text("demo")
box.pack_start(field, False, False, 0)
info = Gtk.Label(label="Черновик")
box.pack_start(info, False, False, 0)
button = Gtk.Button(label="Отправить")
button.get_accessible().set_name("Отправить")
box.pack_start(button, False, False, 0)
count = 0


def submit(_widget):
    global count
    count += 1
    print("local attempt", count, field.get_text(), flush=True)
    info.set_text("Только в тесте · " + str(count))
    field.set_text("")


def change_title():
    window.set_title("Пример")
    window.set_title("Роман @ Пример")
    return False


button.connect("clicked", submit)
field.connect("activate", submit)
field.connect("changed", lambda entry: print("draft", entry.get_text(), flush=True))
window.show_all()
window.present()
field.grab_focus()
if mode == "title":
    GLib.timeout_add(1800, change_title)
print("ready", flush=True)
Gtk.main()
