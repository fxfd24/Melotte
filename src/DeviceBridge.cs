using System;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace Orbit
{
    // Keep every Core Audio object on the UI apartment. Native callbacks only
    // enqueue work, including when a device disappears during a volume change.
    internal sealed class DeviceBridge : IDisposable
    {
        private readonly DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Background);
        private IMMDeviceEnumerator devices;
        private IAudioEndpointVolume endpoint;
        private IAudioMeterInformation meter;
        private AudioEvents events;
        private string outputId;
        internal string EndpointId {get{return outputId;}}
        private bool disposed;
        private static readonly PropertyKey FriendlyName = new PropertyKey {
            Format = new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"), Id = 14
        };

        public event Action Changed;
        public bool HasAudio { get { return endpoint != null; } }
        public int Volume { get; private set; }
        public bool Muted { get; private set; }
        public string OutputName { get; private set; }
        public bool HasBattery { get; private set; }
        public int Battery { get; private set; }
        public bool OnAC { get; private set; }
        public bool Charging { get; private set; }

        public DeviceBridge()
        {
            OutputName = String.Empty;
            timer.Interval = TimeSpan.FromSeconds(2);
            timer.Tick += delegate { Refresh(true); };
        }

        public void Start()
        {
            if (disposed || timer.IsEnabled) return;
            events = new AudioEvents(Dispatcher.CurrentDispatcher, Refresh);
            timer.Start();
            Refresh(true);
        }

        public void SetVolume(int percent)
        {
            if (!HasAudio) return;
            float value = Math.Max(0, Math.Min(100, percent)) / 100f;
            try
            {
                if (endpoint.SetMasterVolumeLevelScalar(value, IntPtr.Zero) >= 0 && value > 0 && Muted)
                    endpoint.SetMute(false, IntPtr.Zero);
            }
            catch (COMException) { }
            Refresh(false);
        }

        public void ToggleMute()
        {
            if (!HasAudio) return;
            try { endpoint.SetMute(!Muted, IntPtr.Zero); }
            catch (COMException) { }
            Refresh(false);
        }

        // The meter is intentionally sampled only while the UI needs it.
        public double ReadPeak()
        {
            if (meter == null) return 0;
            try
            {
                float peak;
                if (meter.GetPeakValue(out peak) >= 0)
                    return peak > 0 ? Math.Min(1.0, peak) : 0;
            }
            catch (COMException) { }
            Release(ref meter);
            return 0;
        }

        private void Refresh(bool checkDevice)
        {
            if (disposed) return;
            string id = outputId, name = OutputName;
            int volume = Volume;
            bool muted = Muted;
            bool powerChanged = checkDevice && RefreshPower();
            try
            {
                if (checkDevice) CheckOutput();
                if (HasAudio)
                {
                    float level;
                    bool mute;
                    if (endpoint.GetMasterVolumeLevelScalar(out level) < 0 || endpoint.GetMute(out mute) < 0)
                        Disconnect();
                    else
                    {
                        Volume = Math.Min(100, Math.Max(0, (int)Math.Round(level * 100)));
                        Muted = mute;
                    }
                }
            }
            catch (COMException) { ResetAudio(); }
            catch (UnauthorizedAccessException) { ResetAudio(); }
            catch (InvalidCastException) { ResetAudio(); }

            if (powerChanged || volume != Volume || muted != Muted || id != outputId || name != OutputName)
            {
                Action handler = Changed;
                if (handler != null) handler();
            }
        }

        private bool RefreshPower()
        {
            PowerStatus status;
            if (!GetSystemPowerStatus(out status)) return false;
            // 255 indicates an unknown percentage; 128 means no battery.
            bool present = status.Percent <= 100 && (status.Flags == 255 || (status.Flags & 128) == 0);
            int percent = present ? status.Percent : 0;
            bool charging = present && status.Flags != 255 && (status.Flags & 8) != 0;
            bool ac = status.Line == 1;
            bool changed = HasBattery != present || Battery != percent || OnAC != ac || Charging != charging;
            HasBattery = present;
            Battery = percent;
            OnAC = ac;
            Charging = charging;
            return changed;
        }

        private void CheckOutput()
        {
            if (devices == null)
            {
                devices = (IMMDeviceEnumerator)new MMDeviceEnumerator();
                devices.RegisterEndpointNotificationCallback(events);
            }
            IMMDevice device = null;
            try
            {
                string id;
                // eRender, eMultimedia. Never activate a recording device.
                int result = devices.GetDefaultAudioEndpoint(0, 1, out device);
                if (result < 0 || device == null || device.GetId(out id) < 0)
                {
                    if (result == unchecked((int)0x80070490)) Disconnect(); // no output
                    else ResetAudio(); // the audio service may have restarted
                    return;
                }
                if (id != outputId)
                {
                    Disconnect();
                    endpoint = Activate<IAudioEndpointVolume>(device);
                    if (endpoint == null) return;
                    outputId = id;
                    events.NameChanged = true;
                    // Still usable with drivers that support polling only.
                    if (endpoint.RegisterControlChangeNotify(events) < 0)
                        timer.Interval = TimeSpan.FromMilliseconds(300);
                }
                if (events.NameChanged)
                {
                    events.NameChanged = false;
                    OutputName = ReadName(device) ?? "Выход звука";
                }
                if (meter == null) meter = Activate<IAudioMeterInformation>(device);
            }
            finally { Release(ref device); }
        }

        private static T Activate<T>(IMMDevice device) where T : class
        {
            Guid iid = typeof(T).GUID;
            object value;
            return device.Activate(ref iid, 23, IntPtr.Zero, out value) >= 0 ? (T)value : null;
        }

        private static string ReadName(IMMDevice device)
        {
            IPropertyStore store = null;
            PropVariant value = new PropVariant();
            try
            {
                PropertyKey key = FriendlyName;
                if (device.OpenPropertyStore(0, out store) >= 0 && store.GetValue(ref key, out value) >= 0 &&
                    value.Type == (ushort)VarEnum.VT_LPWSTR)
                    return Marshal.PtrToStringUni(value.Text);
                return null;
            }
            finally
            {
                PropVariantClear(ref value);
                Release(ref store);
            }
        }

        private static void Release<T>(ref T value) where T : class
        {
            if (value != null) Marshal.ReleaseComObject(value);
            value = null;
        }

        private void Disconnect()
        {
            if (endpoint != null)
            {
                try { endpoint.UnregisterControlChangeNotify(events); }
                catch (COMException) { }
                Release(ref endpoint);
            }
            Release(ref meter);
            timer.Interval = TimeSpan.FromSeconds(2);
            outputId = null;
            OutputName = String.Empty;
            Volume = 0;
            Muted = false;
        }

        private void ResetAudio()
        {
            Disconnect();
            if (devices == null) return;
            try { devices.UnregisterEndpointNotificationCallback(events); }
            catch (COMException) { }
            Release(ref devices);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            timer.Stop();
            ResetAudio();
            Changed = null;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PowerStatus
        {
            public byte Line, Flags, Percent, Saver;
            public uint Remaining, Lifetime;
        }
        [DllImport("kernel32.dll")]
        private static extern bool GetSystemPowerStatus(out PowerStatus status);

        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        private struct PropertyKey { public Guid Format; public uint Id; }
        [StructLayout(LayoutKind.Explicit, Size = 24)]
        private struct PropVariant
        {
            [FieldOffset(0)] public ushort Type;
            [FieldOffset(8)] public IntPtr Text;
        }
        [DllImport("ole32.dll")]
        private static extern int PropVariantClear(ref PropVariant value);

        [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
        private sealed class AudioEvents : IAudioEndpointVolumeCallback, IMMNotificationClient
        {
            private readonly Dispatcher ui;
            private readonly Action<bool> refresh;
            public volatile bool NameChanged;

            public AudioEvents(Dispatcher ui, Action<bool> refresh)
            {
                this.ui = ui;
                this.refresh = refresh;
            }
            public int OnNotify(IntPtr data)
            {
                ui.BeginInvoke(DispatcherPriority.Background, refresh, false);
                return 0;
            }
            public int OnDefaultDeviceChanged(int flow, int role, IntPtr id)
            {
                if (flow == 0 && role == 1) ui.BeginInvoke(DispatcherPriority.Background, refresh, true);
                return 0;
            }
            public int OnDeviceStateChanged(IntPtr id, int state) { return 0; }
            public int OnDeviceAdded(IntPtr id) { return 0; }
            public int OnDeviceRemoved(IntPtr id) { return 0; }
            public int OnPropertyValueChanged(IntPtr id, PropertyKey key)
            {
                if (key.Id == FriendlyName.Id && key.Format == FriendlyName.Format)
                {
                    NameChanged = true;
                    ui.BeginInvoke(DispatcherPriority.Background, refresh, true);
                }
                return 0;
            }
        }

        [ComVisible(true), Guid("657804FA-D6AD-4496-8A60-352752AF4F89"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioEndpointVolumeCallback
        {
            [PreserveSig] int OnNotify(IntPtr data);
        }

        [ComVisible(true), Guid("7991EEC9-7E89-4D85-8390-6C703CEC60C0"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMNotificationClient
        {
            [PreserveSig] int OnDeviceStateChanged(IntPtr id, int state);
            [PreserveSig] int OnDeviceAdded(IntPtr id);
            [PreserveSig] int OnDeviceRemoved(IntPtr id);
            [PreserveSig] int OnDefaultDeviceChanged(int flow, int role, IntPtr id);
            [PreserveSig] int OnPropertyValueChanged(IntPtr id, PropertyKey key);
        }

        // Slots follow native vtable order. Only the required prefix is declared.
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
        private class MMDeviceEnumerator { }
        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDeviceEnumerator
        {
            [PreserveSig] int EnumAudioEndpoints(int flow, int mask, out IntPtr list);
            [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice device);
            [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice device);
            [PreserveSig] int RegisterEndpointNotificationCallback(IMMNotificationClient callback);
            [PreserveSig] int UnregisterEndpointNotificationCallback(IMMNotificationClient callback);
        }
        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDevice
        {
            [PreserveSig] int Activate(ref Guid iid, int context, IntPtr args, [MarshalAs(UnmanagedType.IUnknown)] out object value);
            [PreserveSig] int OpenPropertyStore(int mode, out IPropertyStore store);
            [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
        }
        [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IPropertyStore
        {
            [PreserveSig] int GetCount(out uint count);
            [PreserveSig] int GetAt(uint index, out PropertyKey key);
            [PreserveSig] int GetValue(ref PropertyKey key, out PropVariant value);
        }
        [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioMeterInformation
        {
            [PreserveSig] int GetPeakValue(out float peak);
        }
        [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioEndpointVolume
        {
            [PreserveSig] int RegisterControlChangeNotify(IAudioEndpointVolumeCallback callback);
            [PreserveSig] int UnregisterControlChangeNotify(IAudioEndpointVolumeCallback callback);
            [PreserveSig] int GetChannelCount(out uint count);
            [PreserveSig] int SetMasterVolumeLevel(float db, IntPtr context);
            [PreserveSig] int SetMasterVolumeLevelScalar(float value, IntPtr context);
            [PreserveSig] int GetMasterVolumeLevel(out float db);
            [PreserveSig] int GetMasterVolumeLevelScalar(out float value);
            [PreserveSig] int SetChannelVolumeLevel(uint channel, float db, IntPtr context);
            [PreserveSig] int SetChannelVolumeLevelScalar(uint channel, float value, IntPtr context);
            [PreserveSig] int GetChannelVolumeLevel(uint channel, out float db);
            [PreserveSig] int GetChannelVolumeLevelScalar(uint channel, out float value);
            [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool muted, IntPtr context);
            [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool muted);
        }
    }
}
