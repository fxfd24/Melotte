"""Local GTK fixture. Nothing is sent outside this process."""
import os
import signal
import sys
import gi

gi.require_version("Gtk", "3.0")
gi.require_version("Gdk", "3.0")
from gi.repository import Gdk, GLib, Gtk

assert os.getenv("ORBIT_TEST_X11") == "1"
GLib.set_prgname("AtleyraExample")
mode = sys.argv[1] if len(sys.argv) > 1 else "single"
if mode == "browser":
    # The X11 client is our disposable window. It records navigation events
    # without starting a browser, following a link or opening a tab.
    Gdk.set_program_class("Firefox")
name = "Роман"
window = Gtk.Window(title="Роман" if mode == "alternate" else "Роман @ Пример")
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
if mode == "occupied":
    field.set_text("Прежний текст")
box.pack_start(field, False, False, 0)
info = Gtk.Label(label="Черновик")
box.pack_start(info, False, False, 0)
button = Gtk.Button(label="Отправить")
button.get_accessible().set_name("Отправить")
box.pack_start(button, False, False, 0)
if mode == "alternate":
    box.reorder_child(button, 0)
    box.reorder_child(field, 1)
    field.get_accessible().set_name("Type a message")
    button.set_label("Send message")
    button.get_accessible().set_name("Send message")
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


if mode == "browser":
    def record_key(_window, event):
        if event.send_event:
            print("navigation", Gdk.keyval_name(event.keyval), int(event.state), flush=True)
            return True
        return False

    window.connect("key-press-event", record_key)

button.connect("clicked", submit)
field.connect("activate", submit)
field.connect("changed", lambda entry: print("draft", entry.get_text(), flush=True))
window.show_all()
window.present()
field.grab_focus()
if mode == "focus":
    def fullscreen():
        if window.get_window().get_state() & Gdk.WindowState.FULLSCREEN:
            window.unfullscreen()
        else:
            window.fullscreen()
        return GLib.SOURCE_CONTINUE
    GLib.unix_signal_add(GLib.PRIORITY_DEFAULT, signal.SIGUSR2, fullscreen)
if mode == "title":
    GLib.timeout_add(1800, change_title)
if mode == "changed":
    GLib.unix_signal_add(GLib.PRIORITY_DEFAULT, signal.SIGUSR1,
                         lambda: field.set_text("Другая фраза"))
if mode == "recipient":
    GLib.unix_signal_add(GLib.PRIORITY_DEFAULT, signal.SIGUSR1,
                         lambda: window.set_title("Ирина @ Пример"))
if mode == "shield":
    def toggle_content():
        box.set_visible(not box.get_visible())
        return GLib.SOURCE_CONTINUE
    GLib.unix_signal_add(GLib.PRIORITY_DEFAULT, signal.SIGUSR1, toggle_content)
print("ready", flush=True)
Gtk.main()
