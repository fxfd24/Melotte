"""Wait for the disposable client's first painted frame before sending input."""
import os
import sys
import time

assert os.environ["ORBIT_TEST_X11"] == "1"
assert os.environ["ORBIT_TEST_HOME"] == os.environ["HOME"]
os.environ["NO_AT_BRIDGE"] = "1"
import gi

gi.require_version("Gdk", "3.0")
gi.require_version("GdkX11", "3.0")
from gi.repository import Gdk, GdkX11

# A mapped XID can still contain only the initial clear colour. On slow
# software renderers even the first keypress may precede the layout.
display = Gdk.Display.get_default()
window = GdkX11.X11Window.foreign_new_for_display(display, int(sys.argv[1]))
if window is None:
    raise SystemExit("The test window disappeared")
deadline = time.monotonic() + 10
while time.monotonic() < deadline:
    _, _, width, height = window.get_geometry()
    if width > 1 and height > 1:
        row = Gdk.pixbuf_get_from_window(window, 0, height // 2, width, 1)
        if row:
            pixels = row.get_pixels()
            channels = row.get_n_channels()
            if pixels[:channels] * width != pixels:
                break
    time.sleep(.08)
else:
    raise SystemExit("Timeout waiting for the test window's first frame")
