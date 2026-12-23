using System;
using System.Windows.Threading;

namespace Orbit
{
    // Read-only integration smoke test. Never sends commands or prints media metadata.
    internal static class MediaTest
    {
        [STAThread]
        public static int Main(string[] args)
        {
            bool requireAccess = Array.IndexOf(args, "--require-access") >= 0;
            var dispatcher = Dispatcher.CurrentDispatcher;
            var done = new DispatcherFrame();
            var timeout = new DispatcherTimer { Interval = TimeSpan.FromSeconds(8) };
            timeout.Tick += delegate { done.Continue = false; };
            int updates = 0;
            using (var player = new MediaBridge())
            {
                player.Changed += delegate
                {
                    dispatcher.VerifyAccess();
                    if (player.Title == null || player.Artist == null || player.SourceName == null ||
                        player.Position < 0 || player.Position > player.Duration ||
                        (player.CanSeek && player.Duration <= 0) ||
                        (!player.Available && (player.Playing || player.CanSeek || player.Cover != null)))
                        throw new Exception("Invalid player state");
                    ++updates;
                    done.Continue = false;
                };
                timeout.Start();
                player.Start();
                player.Start();
                Dispatcher.PushFrame(done);
                timeout.Stop();
                if (updates == 0) throw new TimeoutException("GSMTC connection timed out.");
                Console.WriteLine("Media: connected={0}, player={1}", player.Connected, player.Available);
                if (requireAccess && !player.Connected) return 1;
                player.Dispose();
                if (player.Available || player.Connected) return 1;
            }
            return 0;
        }
    }
}
