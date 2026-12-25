// Optional GNOME 46 bridge. Only new messages, no notification history.
import Gio from 'gi://Gio';
import GLib from 'gi://GLib';
import {Extension} from 'resource:///org/gnome/shell/extensions/extension.js';
import * as Main from 'resource:///org/gnome/shell/ui/main.js';

export default class AtleyraNotices extends Extension {
    enable() {
        this._sources = new Map();
        this._added = Main.messageTray.connect('source-added', (_tray, source) => this._watch(source));
        this._removed = Main.messageTray.connect('source-removed', (_tray, source) => this._forget(source));
        for (const source of Main.messageTray.getSources())
            this._watch(source);
    }

    _watch(source) {
        if (!this._sources.has(source)) {
            const id = source.connect('notification-added', (app, notice) => this._send(app, notice));
            this._sources.set(source, id);
        }
    }

    _forget(source) {
        const id = this._sources.get(source);
        if (id)
            source.disconnect(id);
        this._sources.delete(source);
    }

    _send(source, notice) {
        if (Main.sessionMode.isLocked || Main.sessionMode.isGreeter || !source.policy?.showBanners)
            return;
        const root = GLib.build_filenamev([GLib.get_user_runtime_dir(), 'atleyra']);
        // An absent socket means no access. Don't even read title/body in private mode.
        for (const mode of ['private', 'preview']) {
            const path = GLib.build_filenamev([root, mode + '.sock']);
            if (!GLib.file_test(path, GLib.FileTest.EXISTS))
                continue;
            let socket;
            try {
                socket = Gio.Socket.new(Gio.SocketFamily.UNIX, Gio.SocketType.DATAGRAM, Gio.SocketProtocol.DEFAULT);
                socket.set_blocking(false);
                socket.connect(Gio.UnixSocketAddress.new(path), null);
                const payload = {app: String(source.title ?? '').slice(0, 100)};
                if (mode === 'preview') {
                    payload.title = String(notice.title ?? '').slice(0, 160);
                    payload.body = String(notice.body ?? '').slice(0, 240);
                }
                socket.send(new TextEncoder().encode(JSON.stringify(payload)), null);
                return;
            } catch {
                // App stopped, socket full or permission revoked. Never log the payload.
            } finally {
                socket?.close(null);
            }
        }
    }

    disable() {
        Main.messageTray.disconnect(this._added);
        Main.messageTray.disconnect(this._removed);
        for (const source of this._sources.keys())
            this._forget(source);
        this._sources = null;
    }
}
