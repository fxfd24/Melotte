using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Threading;
using Windows.Foundation;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;

namespace Orbit
{
    // Opt-in only. Never remove Windows notifications or retain their contents.
    internal sealed class NoticeBridge : IDisposable
    {
        readonly Dispatcher ui = Dispatcher.CurrentDispatcher;
        readonly DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Background);
        UserNotificationListener listener;
        TypedEventHandler<UserNotificationListener, UserNotificationChangedEventArgs> onAdded;
        DateTimeOffset enabledAt;
        HashSet<uint> seen = new HashSet<uint>();
        int generation;
        bool requesting, disposed;

        public event Action<string, string, string, bool> Received;
        public event Action Changed;
        public bool Enabled { get; private set; }
        public string Status { get; private set; }

        public NoticeBridge()
        {
            Status = "Выключены";
            timer.Tick += Check;
        }

        public async void Enable(bool askPermission)
        {
            ui.VerifyAccess();
            if (disposed || requesting || Enabled) return;
            int current = ++generation;
            requesting = true;
            SetStatus(askPermission ? "Запрос доступа…" : "Проверка…");

            UserNotificationListener service;
            UserNotificationListenerAccessStatus access;
            try
            {
                service = UserNotificationListener.Current;
                access = askPermission ? await WinRT.WinTask(service.RequestAccessAsync())
                                       : service.GetAccessStatus();
            }
            catch (Exception ex)
            {
                Post(delegate { if (current == generation) Fail(ex); });
                return;
            }

            // Enable can also be called before Application.Run sets up the UI context.
            Post(delegate { if (current == generation && Allowed(access)) Start(service); });
        }

        void Start(UserNotificationListener service)
        {
            int current = generation;
            requesting = false;
            enabledAt = DateTimeOffset.UtcNow;
            listener = service;
            onAdded = delegate(UserNotificationListener sender, UserNotificationChangedEventArgs args)
            {
                if (args.ChangeKind != UserNotificationChangedKind.Added) return;
                uint id = args.UserNotificationId;
                Post(delegate
                {
                    if (current != generation) return;
                    UserNotification toast;
                    try { toast = service.GetNotification(id); }
                    catch (Exception) { return; } // Already dismissed.
                    Show(toast);
                });
            };
            try { service.NotificationChanged += onAdded; }
            catch (Exception)
            {
                // Some desktop hosts allow reading but do not support this event.
                onAdded = null;
            }
            timer.Interval = TimeSpan.FromSeconds(onAdded == null ? 2 : 20);
            timer.Start();
            Enabled = true;
            SetStatus("Включены");
        }

        void Post(Action callback)
        {
            ui.BeginInvoke(callback);
        }

        async void Check(object sender, EventArgs e)
        {
            if (!Enabled) return;
            int current = generation;
            timer.Stop();
            try
            {
                if (!Allowed(listener.GetAccessStatus()) || onAdded != null) return;
                var toasts = await WinRT.WinTask(listener.GetNotificationsAsync(NotificationKinds.Toast));
                if (current != generation) return;
                var ids = new HashSet<uint>();
                foreach (var toast in toasts.OrderBy(item => item.CreationTime))
                {
                    if (current != generation) return;
                    ids.Add(toast.Id);
                    if (!seen.Contains(toast.Id)) Show(toast);
                }
                if (current == generation) seen = ids;
            }
            catch (Exception ex)
            {
                if (current == generation) Fail(ex);
            }
            finally
            {
                if (current == generation && Enabled) timer.Start();
            }
        }

        void Show(UserNotification toast)
        {
            string app = "Windows";
            string[] lines;
            try
            {
                if (toast == null || toast.CreationTime < enabledAt ||
                    toast.CreationTime < DateTimeOffset.UtcNow.AddSeconds(-12)) return;
                var binding = toast.Notification.Visual.GetBinding(KnownNotificationBindings.ToastGeneric);
                if (binding == null) return;
                lines = binding.GetTextElements().Select(t => t.Text)
                    .Where(s => !String.IsNullOrWhiteSpace(s)).Take(3)
                    .Select(s => s.Replace('\r', ' ').Replace('\n', ' ').Trim()).ToArray();
                if (lines.Length == 0) return;
            }
            catch (Exception) { return; } // Unsupported or incomplete notification.
            try { app = toast.AppInfo.DisplayInfo.DisplayName ?? app; }
            catch (Exception) { } // Some Win32 senders have no AppInfo.

            string title = lines[0];
            string body = String.Join(" ", lines.Skip(1));
            string text = (title + " " + body).ToLowerInvariant();
            bool call = text.Contains("входящий звонок") || text.Contains("входящий вызов")
                || text.Contains("входящий видеозвонок") || text.Contains("звонит вам")
                || text.Contains("incoming call") || text.Contains("incoming video call")
                || text.Contains("is calling you");
            var received = Received;
            if (received != null) received(app, title, body, call);
        }

        bool Allowed(UserNotificationListenerAccessStatus status)
        {
            if (status == UserNotificationListenerAccessStatus.Allowed) return true;
            Stop(status == UserNotificationListenerAccessStatus.Denied ? "Нет доступа" : "Нужен доступ");
            return false;
        }

        void Fail(Exception ex)
        {
            if (ex is UnauthorizedAccessException) Stop("Нет доступа");
            else if (ex.HResult == unchecked((int)0x80073D54)) Stop("Нужен пакет MSIX");
            else Stop("Недоступны");
        }

        void SetStatus(string value)
        {
            Status = value;
            var changed = Changed;
            if (changed != null) changed();
        }

        void Stop(string status)
        {
            ++generation;
            Enabled = requesting = false;
            timer.Stop();
            if (onAdded != null)
            {
                try { listener.NotificationChanged -= onAdded; }
                catch (Exception) { }
            }
            onAdded = null;
            listener = null;
            seen.Clear();
            SetStatus(status);
        }

        public void Disable()
        {
            ui.VerifyAccess();
            if (!disposed) Stop("Выключены");
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            timer.Tick -= Check;
            Changed = null;
            Received = null;
            Stop("Выключены");
        }
    }
}
