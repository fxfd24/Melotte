using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Windows.Foundation;
using Windows.Media.Control;
using Windows.Storage.Streams;
using Manager = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager;
using Session = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
using Status = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus;

namespace Orbit
{
    internal static class WinRT
    {
        // The individual OS WinMetadata assemblies lack the SDK's merged Windows.winmd
        // reference used by AsTask(). Adapt the WinRT completion callback directly.
        internal static Task<T> WinTask<T>(IAsyncOperation<T> operation)
        {
            var result = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
            operation.Completed = delegate(IAsyncOperation<T> op, AsyncStatus status)
            {
                try { result.TrySetResult(op.GetResults()); }
                catch (Exception error) { result.TrySetException(error); }
            };
            return result.Task;
        }
    }

    // WinRT raises events on arbitrary threads. Keep all mutable player state on the
    // WPF dispatcher and expose a clock so drawing progress doesn't require polling.
    internal sealed class MediaBridge : IDisposable
    {
        private Dispatcher dispatcher;
        private Manager manager;
        private Session session;
        internal object PlayerIdentity {get{return session;}}
        internal async Task<bool> PauseMatching(object identity) {
            var target=session;
            if(disposed || target==null || target!=identity) return false;
            try {
                var status=target.GetPlaybackInfo().PlaybackStatus;
                if(status==Status.Paused || status==Status.Stopped) return true;
                var pause=WinRT.WinTask(target.TryPauseAsync());
                return await Task.WhenAny(pause,Task.Delay(4000))==pause && await pause;
            } catch(Exception) {return false;}
        }
        private volatile bool disposed;
        private int metadataVersion, playbackQueued;
        private double position, speed, start, minSeek, maxSeek;
        private long stamp;
        private TimeSpan? reportedPosition;
        private DateTimeOffset reportedAt;

        public event Action Changed;
        public bool Connected { get { return manager != null; } }
        public bool Available { get { return session != null; } }
        public bool Playing { get; private set; }
        public bool Paused { get; private set; }
        public bool CanSeek { get; private set; }
        public string Title { get; private set; }
        public string Artist { get; private set; }
        public string SourceName { get; private set; }
        public BitmapSource Cover { get; private set; }
        public double Duration { get; private set; }
        public double Position
        {
            get
            {
                double elapsed = (Stopwatch.GetTimestamp() - stamp) / (double)Stopwatch.Frequency;
                return Math.Max(0, Math.Min(Duration, position + elapsed * speed));
            }
        }

        public MediaBridge()
        {
            Title = Artist = SourceName = "";
        }

        public void Start()
        {
            if (disposed || dispatcher != null) return;
            dispatcher = Dispatcher.CurrentDispatcher;
            Post(Connect);
        }

        private void Post(Action callback)
        {
            if (disposed || dispatcher.HasShutdownStarted) return;
            dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(delegate
            {
                if (!disposed) callback();
            }));
        }

        private void Notify()
        {
            var handler = Changed;
            if (!disposed && handler != null) handler();
        }

        private async void Connect()
        {
            try
            {
                var result = await WinRT.WinTask(Manager.RequestAsync());
                if (disposed || result == null) return;
                manager = result;
                manager.CurrentSessionChanged += CurrentChanged;
                manager.SessionsChanged += SessionsChanged;
            }
            catch (Exception error)
            {
                Debug.WriteLine(error);
                Disconnect();
                Notify();
                return;
            }
            SelectPlayer();
        }

        private void CurrentChanged(Manager sender, CurrentSessionChangedEventArgs args) { Post(SelectPlayer); }
        private void SessionsChanged(Manager sender, SessionsChangedEventArgs args) { Post(SelectPlayer); }
        private void TrackChanged(Session sender, MediaPropertiesChangedEventArgs args)
        {
            // A callback queued before a player switch must refresh only the new player.
            Post(delegate { if (session != null) LoadTrack(); });
        }
        private void PlaybackChanged(Session sender, PlaybackInfoChangedEventArgs args) { QueuePlayback(); }
        private void TimelineChanged(Session sender, TimelinePropertiesChangedEventArgs args) { QueuePlayback(); }

        private void QueuePlayback()
        {
            if (Interlocked.Exchange(ref playbackQueued, 1) != 0) return;
            Post(delegate
            {
                Interlocked.Exchange(ref playbackQueued, 0);
                ReadPlayback();
            });
        }

        private void SelectPlayer()
        {
            if (manager == null) return;
            try
            {
                var current = manager.GetCurrentSession();
                if (current == null)
                {
                    // Windows can leave the current player empty while a player is paused.
                    var players = manager.GetSessions();
                    if (players.Count != 0) current = players[0];
                }
                if (current != session)
                {
                    ClearPlayer();
                    session = current;
                    if (session != null)
                    {
                        SourceName = AppLabel(session.SourceAppUserModelId);
                        session.MediaPropertiesChanged += TrackChanged;
                        session.PlaybackInfoChanged += PlaybackChanged;
                        session.TimelinePropertiesChanged += TimelineChanged;
                        LoadTrack();
                    }
                }
            }
            catch (Exception error)
            {
                Debug.WriteLine(error);
                ClearPlayer();
            }
            ReadPlayback();
        }

        private static string AppLabel(string id)
        {
            if (String.IsNullOrWhiteSpace(id)) return "";
            string app = id.Split('!')[0].Split('_')[0];
            if (app.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                app = app.Substring(0, app.Length - 4);
            app = app.Substring(app.LastIndexOf('.') + 1);
            switch (app.ToLowerInvariant())
            {
                case "zunemusic": return "Медиаплеер";
                case "spotifymusic": return "Spotify";
                case "msedge": return "Edge";
                default: return app;
            }
        }

        private void ReadPlayback()
        {
            if (session != null)
            {
                try
                {
                    var info = session.GetPlaybackInfo();
                    var timeline = session.GetTimelineProperties();
                    position = Position;
                    stamp = Stopwatch.GetTimestamp();
                    Playing = info != null && info.PlaybackStatus == Status.Playing;
                    Paused = info != null && info.PlaybackStatus == Status.Paused;
                    speed = Playing ? (info.PlaybackRate ?? 1.0) : 0;
                    if (Double.IsNaN(speed) || Double.IsInfinity(speed)) speed = 1;
                    CanSeek = false;
                    if (timeline == null)
                    {
                        Duration = position = 0;
                        reportedPosition = null;
                    }
                    else
                    {
                        start = timeline.StartTime.TotalSeconds;
                        Duration = Math.Max(0, timeline.EndTime.TotalSeconds - start);
                        minSeek = Math.Max(start, timeline.MinSeekTime.TotalSeconds);
                        maxSeek = timeline.MaxSeekTime.TotalSeconds;
                        if (maxSeek <= minSeek || maxSeek > start + Duration) maxSeek = start + Duration;
                        CanSeek = Duration > 0 && maxSeek > minSeek && info != null &&
                            info.Controls != null && info.Controls.IsPlaybackPositionEnabled;
                        // Pause/resume events often reuse the previous timeline snapshot.
                        // Reapplying it would rewind or include time spent paused.
                        if (reportedAt != timeline.LastUpdatedTime || reportedPosition != timeline.Position)
                        {
                            reportedAt = timeline.LastUpdatedTime;
                            reportedPosition = timeline.Position;
                            double age = (DateTimeOffset.UtcNow - reportedAt).TotalSeconds;
                            position = timeline.Position.TotalSeconds - start;
                            if (age > 0 && age < Duration) position += age * speed;
                        }
                    }
                }
                catch (Exception error)
                {
                    Debug.WriteLine(error);
                    ClearPlayer();
                }
            }
            Notify();
        }

        private async void LoadTrack()
        {
            int version = ++metadataVersion;
            IRandomAccessStreamReference thumbnail;
            try
            {
                var data = await WinRT.WinTask(session.TryGetMediaPropertiesAsync());
                if (disposed || version != metadataVersion || data == null) return;
                Title = (data.Title ?? "").Replace('\r', ' ').Replace('\n', ' ').Trim();
                Artist = (data.Artist ?? "").Replace('\r', ' ').Replace('\n', ' ').Trim();
                Cover = null;
                thumbnail = data.Thumbnail;
            }
            catch (Exception error) { Debug.WriteLine(error); return; }
            Notify();
            if (thumbnail == null) return;
            try
            {
                var image = await Task.Run(() => ReadCover(thumbnail));
                if (disposed || version != metadataVersion || image == null) return;
                Cover = image;
            }
            catch (Exception error) { Debug.WriteLine(error); return; }
            Notify();
        }

        private static async Task<BitmapSource> ReadCover(IRandomAccessStreamReference thumbnail)
        {
            using (var stream = await WinRT.WinTask(thumbnail.OpenReadAsync()))
            {
                if (stream.Size == 0 || stream.Size > 8 * 1024 * 1024) return null;
                using (var reader = new DataReader(stream.GetInputStreamAt(0)))
                {
                    var bytes = new byte[await WinRT.WinTask(reader.LoadAsync((uint)stream.Size))];
                    reader.ReadBytes(bytes);
                    using (var input = new MemoryStream(bytes, false))
                    {
                        var image = new BitmapImage();
                        image.BeginInit();
                        image.CacheOption = BitmapCacheOption.OnLoad;
                        image.DecodePixelWidth = 256;
                        image.StreamSource = input;
                        image.EndInit();
                        image.Freeze();
                        return image;
                    }
                }
            }
        }

        // Spoken/typed requests specify a state. A multimedia toggle can
        // reverse it or reach a different player after the review appeared.
        internal Action RequestPlayback(bool play, Action<string> unavailable)
        {
            var target = session;
            return async delegate {
                if (disposed) return;
                if (target == null || target != session) {
                    unavailable("Плеер закрыт или сменился. Выбери нужное окно в «Действиях».");
                    return;
                }
                try {
                    var status = target.GetPlaybackInfo().PlaybackStatus;
                    if (play ? status == Status.Playing : status == Status.Paused || status == Status.Stopped) return;
                    if (await WinRT.WinTask(play ? target.TryPlayAsync() : target.TryPauseAsync())) return;
                } catch (Exception error) { Debug.WriteLine(error); }
                if (!disposed) unavailable("Плеер не подтвердил команду. Проверь его окно.");
            };
        }

        public void Toggle() { Control(0xB3, s => s.TryTogglePlayPauseAsync()); }
        public void Previous() { Control(0xB1, s => s.TrySkipPreviousAsync()); }
        public void Next() { Control(0xB0, s => s.TrySkipNextAsync()); }

        [DllImport("user32.dll")]
        private static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extra);

        private async void Control(byte key, Func<Session, IAsyncOperation<bool>> action)
        {
            if (disposed) return;
            var target = session;
            if (target != null)
            {
                try { if (await WinRT.WinTask(action(target))) return; }
                catch (Exception error) { Debug.WriteLine(error); }
                if (disposed || target != session) return;
            }
            // Legacy players may only support hardware media keys.
            keybd_event(key, 0, 1, UIntPtr.Zero);
            keybd_event(key, 0, 3, UIntPtr.Zero);
        }

        public async void Seek(double seconds)
        {
            if (disposed || !CanSeek || Double.IsNaN(seconds)) return;
            double target = Math.Max(minSeek, Math.Min(maxSeek, start + seconds));
            int version = metadataVersion;
            DateTimeOffset before = reportedAt;
            try
            {
                if (!await WinRT.WinTask(session.TryChangePlaybackPositionAsync(TimeSpan.FromSeconds(target).Ticks))) return;
                if (disposed || version != metadataVersion || before != reportedAt) return;
                position = target - start;
                stamp = Stopwatch.GetTimestamp();
            }
            catch (Exception error) { Debug.WriteLine(error); return; }
            Notify();
        }

        // Session teardown can race with the player process exiting.
        private static void Detach(Action unsubscribe)
        {
            try { unsubscribe(); }
            catch (Exception error) { Debug.WriteLine(error); }
        }

        private void ClearPlayer()
        {
            if (session != null)
            {
                Detach(() => session.MediaPropertiesChanged -= TrackChanged);
                Detach(() => session.PlaybackInfoChanged -= PlaybackChanged);
                Detach(() => session.TimelinePropertiesChanged -= TimelineChanged);
            }
            metadataVersion++;
            session = null;
            Title = Artist = SourceName = "";
            Cover = null;
            reportedPosition = null;
            position = Duration = speed = 0;
            CanSeek = Playing = Paused = false;
        }

        private void Disconnect()
        {
            ClearPlayer();
            if (manager == null) return;
            Detach(() => manager.CurrentSessionChanged -= CurrentChanged);
            Detach(() => manager.SessionsChanged -= SessionsChanged);
            manager = null;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            Disconnect();
        }
    }
}
