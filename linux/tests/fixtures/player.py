"""Silent session-bus MPRIS fixture. Only synthetic metadata and counters."""
import os

import dbus
import dbus.service
from dbus.mainloop.glib import DBusGMainLoop
from gi.repository import GLib

assert os.environ["ORBIT_TEST_X11"] == "1"
assert os.environ["ORBIT_TEST_HOME"] == os.environ["HOME"]
PLAYER = 'org.mpris.MediaPlayer2.Player'


class Player(dbus.service.Object):
    current = 1
    playing = True
    position = 12_000_000

    @property
    def track_id(self):
        return dbus.ObjectPath('/test/number' + str(self.current))

    @dbus.service.method('org.freedesktop.DBus.Properties', in_signature='s', out_signature='a{sv}')
    def GetAll(self, interface):
        assert interface == PLAYER
        return {
            'PlaybackStatus': 'Playing' if self.playing else 'Paused',
            'Position': dbus.Int64(self.position),
            'CanPlay': True, 'CanPause': True, 'CanSeek': True,
            'CanGoNext': True, 'CanGoPrevious': True, 'CanControl': True,
            'Metadata': dbus.Dictionary({
                'mpris:trackid': self.track_id,
                'mpris:length': dbus.Int64(120_000_000),
                'xesam:title': 'Запись ' + str(self.current),
                'xesam:artist': dbus.Array(['Пример'], signature='s'),
            }, signature='sv'),
        }

    @dbus.service.method(PLAYER)
    def PlayPause(self):
        self.playing = not self.playing
        print('PlayPause', self.playing, flush=True)

    @dbus.service.method(PLAYER)
    def Next(self):
        self.current += 1
        print('Next', self.current, flush=True)

    @dbus.service.method(PLAYER)
    def Previous(self):
        self.current -= 1
        print('Previous', self.current, flush=True)

    @dbus.service.method(PLAYER, in_signature='ox')
    def SetPosition(self, target, position):
        assert target == self.track_id
        self.position = position
        print('Seek', position, flush=True)


DBusGMainLoop(set_as_default=True)
name = dbus.service.BusName('org.mpris.MediaPlayer2.AtleyraFixture', dbus.SessionBus())
fixture = Player(name, '/org/mpris/MediaPlayer2')
print('ready', flush=True)
GLib.MainLoop().run()
