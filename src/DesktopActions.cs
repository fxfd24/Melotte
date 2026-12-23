using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using System.Windows.Automation;

namespace Orbit
{
    // Called on the assistant's UI thread. A preview binds one confirmation to one
    // target. No speech fragment is ever used as a command line or executable path.
    internal static class DesktopActions
    {
        enum Kind { Open, TelegramStore, Switch, Search, Minimize, Maximize, Restore, NewTab, NextTab, PrevTab, Back, Forward, Type }

        sealed class Plan
        {
            public Kind Action;
            public string Phrase, Preview, Payload, App;
            public IntPtr Target, Window;
            public uint ProcessId;
            public long Started;
        }

        static Plan pending;
        static readonly int ownId = Process.GetCurrentProcess().Id;
        static readonly string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        static readonly string system = Environment.SystemDirectory;
        static readonly string programs = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        static readonly string programs86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        static readonly string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        static readonly string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

        public static string Describe(string phrase, IntPtr target)
        {
            pending = null;
            try
            {
                if (String.IsNullOrWhiteSpace(phrase) || phrase.Length > 900) return null;
                foreach (char c in phrase)
                    if (Char.IsControl(c) || Char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format ||
                        c == '\u2028' || c == '\u2029') return null;
                Plan p = Parse(phrase.Trim(), target);
                if (p == null) return null;
                p.Phrase = phrase;
                p.Target = target;
                pending = p;
                return p.Preview;
            }
            catch (Exception ex) { Debug.WriteLine(ex.GetType()); return null; }
        }

        public static string Execute(string phrase, IntPtr target)
        {
            var p = pending;
            pending = null;
            if (p == null || p.Phrase != phrase || p.Target != target) return "Подтверди команду ещё раз.";
            try
            {
                if (p.Action == Kind.Open)
                {
                    if (!File.Exists(p.Payload)) return "Приложение не найдено.";
                    Process.Start(new ProcessStartInfo(p.Payload) {
                        UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(p.Payload)
                    });
                    return "Запускаю приложение.";
                }
                if (p.Action == Kind.TelegramStore)
                {
                    var manager = (IAppActivation)new AppActivation();
                    try
                    {
                        uint pid;
                        const string id = "TelegramMessengerLLP.TelegramDesktop_t4vj0pshhgkwm!Telegram.TelegramDesktop.Store";
                        return manager.ActivateApplication(id, null, 2, out pid) >= 0
                            ? "Открываю Telegram." : "Telegram Desktop не найден.";
                    }
                    finally { Marshal.ReleaseComObject(manager); }
                }
                if (p.Action == Kind.Search)
                {
                    string url = "https://www.google.com/search?q=" + Uri.EscapeDataString(p.Payload);
                    Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
                    return "Запрос передан браузеру.";
                }
                var now = Inspect(p.Window);
                if (now == null || now.ProcessId != p.ProcessId || now.Started != p.Started || now.App != p.App)
                    return "Выбери окно заново.";
                switch (p.Action)
                {
                    case Kind.Minimize: return ChangeWindow(p.Window, 6, "Сворачиваю окно.");
                    case Kind.Maximize: return ChangeWindow(p.Window, 3, "Разворачиваю окно.");
                    case Kind.Restore: return ChangeWindow(p.Window, 9, "Восстанавливаю окно.");
                    case Kind.Switch:
                        if (IsIconic(p.Window)) ShowWindowAsync(p.Window, 9);
                        return SetForegroundWindow(p.Window) ? "Переключаюсь на " + p.App + "." : "Не удалось сменить окно.";
                    default: return SendToWindow(p);
                }
            }
            catch (Exception ex) { Debug.WriteLine(ex.GetType()); return "Действие недоступно."; }
        }

        static string ChangeWindow(IntPtr window, int command, string status)
        {
            return ShowWindowAsync(window, command) ? status : "Не удалось изменить окно.";
        }

        static string After(string input, params string[] prefixes)
        {
            foreach (string prefix in prefixes)
                if (input.StartsWith(prefix + " ", StringComparison.OrdinalIgnoreCase))
                    return input.Substring(prefix.Length).Trim();
            return null;
        }

        static Plan Parse(string text, IntPtr target)
        {
            string value = After(text, "найди в интернете", "поищи в интернете", "найди в гугле", "загугли");
            if (value != null)
                return new Plan { Action = Kind.Search, Payload = value, Preview = "Искать в Google «" + value + "»" };

            string key = text.TrimEnd('.', '!', '?').ToLowerInvariant().Replace('ё', 'е');
            Kind action;
            string label;
            switch (key)
            {
                case "сверни": case "сверни окно": case "сверни текущее окно":
                    action = Kind.Minimize; label = "Свернуть окно"; break;
                case "разверни": case "разверни окно": case "разверни текущее окно":
                    action = Kind.Maximize; label = "Развернуть окно"; break;
                case "восстанови окно": case "восстанови размер окна":
                    action = Kind.Restore; label = "Восстановить размер окна"; break;
                case "новая вкладка": case "открой новую вкладку": case "создай вкладку":
                    action = Kind.NewTab; label = "Открыть новую вкладку"; break;
                case "следующая вкладка": case "следующую вкладку": case "переключись на следующую вкладку":
                    action = Kind.NextTab; label = "Перейти на следующую вкладку"; break;
                case "предыдущая вкладка": case "предыдущую вкладку": case "переключись на предыдущую вкладку":
                    action = Kind.PrevTab; label = "Перейти на предыдущую вкладку"; break;
                case "назад": case "назад в браузере": case "вернись назад":
                    action = Kind.Back; label = "Назад в браузере"; break;
                case "вперед": case "вперед в браузере":
                    action = Kind.Forward; label = "Вперёд в браузере"; break;
                default:
                    value = After(text, "напечатай текст", "напечатай", "введи текст", "введи", "вставь текст");
                    if (value == null) return AppCommand(key);
                    action = Kind.Type;
                    label = "Напечатать без отправки";
                    break;
            }
            var plan = Inspect(target);
            if (plan == null) return null;
            if (action == Kind.Type && !TextApp(plan.App)) return null;
            if (action >= Kind.NewTab && action <= Kind.Forward && !Browser(plan.App)) return null;
            plan.Action = action;
            plan.Payload = value;
            plan.Preview = label + " · " + plan.App + (value == null ? "" : " · «" + value + "»");
            return plan;
        }

        static bool Browser(string name)
        {
            switch (name.ToLowerInvariant())
            {
                case "chrome": case "msedge": case "firefox": case "brave": case "vivaldi":
                case "opera": case "browser": return true;
                default: return false;
            }
        }

        static bool TextApp(string name)
        {
            // Embedded terminals in other apps can look like ordinary text fields.
            switch (name.ToLowerInvariant())
            {
                case "notepad": case "notepad++": case "wordpad": case "winword":
                case "telegram": case "slack": case "discord": case "whatsapp": return true;
                default: return Browser(name);
            }
        }

        static string Alias(string name)
        {
            switch (name)
            {
                case "блокнот": return "notepad";
                case "калькулятор": case "calculator": return "calc";
                case "проводник": case "проводник windows": return "explorer";
                case "хром": case "гугл хром": case "google chrome": return "chrome";
                case "эдж": case "edge": case "microsoft edge": return "msedge";
                case "мозилу": case "мазилу": case "фаерфокс": case "файрфокс": case "mozilla firefox": return "firefox";
                case "яндекс браузер": case "яндекс": case "yandex browser": return "browser";
                case "телеграм": case "телеграмм": case "telegram desktop": return "telegram";
                case "ворд": case "microsoft word": case "word": return "winword";
                case "эксель": case "microsoft excel": return "excel";
                case "спотифай": return "spotify";
                case "дискорд": return "discord";
                default: return name;
            }
        }

        static Plan AppCommand(string key)
        {
            string name = After(key, "переключись на", "переключись в", "перейди в", "покажи окно");
            bool activate = name != null;
            if (!activate) name = After(key, "открой приложение", "запусти приложение", "открой", "запусти");
            if (String.IsNullOrWhiteSpace(name) || name.Length > 90 || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                return null;
            string id = Alias(name);
            string path = KnownApp(id);
            if (path == null)
            {
                path = StartMenuApp(name);
                if (path != null) id = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
            }
            if (!activate && path != null)
                return new Plan { Action = Kind.Open, App = name, Payload = path,
                    Preview = "Запустить «" + name + "» · " + Path.GetFileName(path) };
            if (!activate)
                return id == "telegram" ? new Plan { Action = Kind.TelegramStore,
                    Preview = "Запустить Telegram Desktop из Microsoft Store" } : null;

            Plan found = null;
            EnumWindows(delegate(IntPtr window, IntPtr unused) {
                var candidate = Inspect(window);
                if (candidate == null) return true;
                string app = candidate.App.ToLowerInvariant();
                if (app != id && !(id == "calc" && (app == "calculatorapp" || app == "calculator"))) return true;
                found = candidate;
                return false;
            }, IntPtr.Zero);
            if (found == null) return null;
            found.Action = Kind.Switch;
            found.Preview = "Переключиться на «" + found.App + "»";
            return found;
        }

        static string KnownApp(string id)
        {
            switch (id)
            {
                case "notepad": return Path.Combine(system, "notepad.exe");
                case "calc": return Path.Combine(system, "calc.exe");
                case "explorer": return Path.Combine(windows, "explorer.exe");
                case "chrome": return Installed(@"Google\Chrome\Application\chrome.exe");
                case "msedge": return Installed(@"Microsoft\Edge\Application\msedge.exe");
                case "firefox": return Installed(@"Mozilla Firefox\firefox.exe");
                case "browser": return Installed(@"Yandex\YandexBrowser\Application\browser.exe");
                case "telegram": return Installed(@"Telegram Desktop\Telegram.exe");
                case "winword": return Installed(@"Microsoft Office\root\Office16\WINWORD.EXE");
                case "excel": return Installed(@"Microsoft Office\root\Office16\EXCEL.EXE");
                case "spotify": return Installed(@"Spotify\Spotify.exe");
                default: return null;
            }
        }

        static string Installed(string relative)
        {
            foreach (var root in new[] { programs, programs86, local, roaming, Path.Combine(local, "Programs") })
            {
                if (String.IsNullOrEmpty(root)) continue;
                string path = Path.Combine(root, relative);
                if (File.Exists(path)) return path;
            }
            return null;
        }

        // Read a Start menu link's target. Never invoke a .lnk, its arguments, a
        // protocol handler, a script, a network path or a path spoken by the user.
        static string StartMenuApp(string name)
        {
            string result = null;
            foreach (var folder in new[] { Environment.SpecialFolder.Programs, Environment.SpecialFolder.CommonPrograms })
            {
                string root = Environment.GetFolderPath(folder);
                if (String.IsNullOrEmpty(root) || root.StartsWith(@"\\")) continue;
                foreach (string link in Links(root, name, 5))
                {
                    string exe = LinkTarget(link);
                    if (exe == null) continue;
                    if (result != null && !String.Equals(result, exe, StringComparison.OrdinalIgnoreCase)) return null;
                    result = exe;
                }
            }
            return result;
        }

        static IEnumerable<string> Links(string root, string name, int depth)
        {
            DirectoryInfo[] children;
            FileInfo[] links;
            try
            {
                var dir = new DirectoryInfo(root);
                if (dir.Attributes.HasFlag(FileAttributes.ReparsePoint)) yield break;
                links = dir.GetFiles("*.lnk");
                children = dir.GetDirectories();
            }
            catch (IOException) { yield break; }
            catch (UnauthorizedAccessException) { yield break; }
            foreach (var link in links)
                if (String.Equals(link.Name, name + ".lnk", StringComparison.OrdinalIgnoreCase) &&
                    !link.Attributes.HasFlag(FileAttributes.ReparsePoint)) yield return link.FullName;
            if (depth > 0) foreach (var dir in children)
                foreach (var item in Links(dir.FullName, name, depth - 1)) yield return item;
        }

        static string LinkTarget(string file)
        {
            var link = (IShellLink)new ShellLink();
            try
            {
                ((IPersistFile)link).Load(file, 0);
                var buffer = new StringBuilder(32768);
                if (link.GetArguments(buffer, buffer.Capacity) < 0 || buffer.Length != 0) return null;
                if (link.GetPath(buffer, buffer.Capacity, IntPtr.Zero, 4) != 0) return null;
                string raw = buffer.ToString();
                if (raw.Length < 4 || raw[1] != ':' || raw[2] != '\\' || raw.IndexOf(':', 2) >= 0) return null;
                string path = Path.GetFullPath(raw);
                if (!String.Equals(Path.GetExtension(path), ".exe", StringComparison.OrdinalIgnoreCase)) return null;
                bool allowed = false;
                foreach (string root in new[] { programs, programs86, Path.Combine(local, "Programs") })
                    if (root.Length > 0 && path.StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase)) allowed = true;
                if (!allowed) return null;
                string id = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                foreach (string token in new[] { "unins", "remove", "setup", "install", "update", "cleanup", "repair",
                    "terminal", "powershell", "pwsh", "script", "cmd", "python", "node", "shell", "удал" })
                    if (id.Contains(token)) return null;
                return File.Exists(path) ? path : null;
            }
            catch (Exception ex) { Debug.WriteLine(ex.GetType()); return null; }
            finally { Marshal.ReleaseComObject(link); }
        }

        [ComImport, Guid("45BA127D-10A8-46EA-8AB7-56EA9078943C")]
        class AppActivation { }

        [ComImport, Guid("2E941141-7F97-4756-BA1D-9DECDE894A3D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAppActivation
        {
            [PreserveSig] int ActivateApplication([MarshalAs(UnmanagedType.LPWStr)] string appId,
                [MarshalAs(UnmanagedType.LPWStr)] string args, uint flags, out uint pid);
        }

        [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
        class ShellLink { }

        [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellLink
        {
            [PreserveSig] int GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder file, int length, IntPtr data, uint flags);
            void GetIDList(); void SetIDList(); void GetDescription(); void SetDescription();
            void GetWorkingDirectory(); void SetWorkingDirectory();
            [PreserveSig] int GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder arguments, int length);
        }

        static Plan Inspect(IntPtr handle)
        {
            try
            {
                uint pid;
                if (handle == IntPtr.Zero || handle == GetShellWindow() || !IsWindowVisible(handle) ||
                    !IsWindowEnabled(handle) || GetAncestor(handle, 2) != handle || GetWindowTextLength(handle) == 0 ||
                    GetWindowThreadProcessId(handle, out pid) == 0 || pid == ownId) return null;
                using (var app = Process.GetProcessById((int)pid))
                    return new Plan { Window = handle, App = app.ProcessName, ProcessId = pid, Started = app.StartTime.Ticks };
            }
            catch (Exception) { return null; } // Closed or inaccessible window.
        }

        static bool Editable(Plan p)
        {
            // UI Automation is queried only after the user confirms and focus returns.
            var field = AutomationElement.FocusedElement;
            if (field == null || field.Current.ProcessId != p.ProcessId || !field.Current.HasKeyboardFocus ||
                !field.Current.IsEnabled || field.Current.IsOffscreen || field.Current.IsPassword) return false;
            var type = field.Current.ControlType;
            if (type != ControlType.Edit && type != ControlType.Document) return false;
            object pattern;
            if (field.TryGetCurrentPattern(ValuePattern.Pattern, out pattern))
            {
                if (((ValuePattern)pattern).Current.IsReadOnly) return false;
            }
            else
            {
                if (!field.TryGetCurrentPattern(TextPattern.Pattern, out pattern)) return false;
                var readOnly = ((TextPattern)pattern).DocumentRange.GetAttributeValue(TextPattern.IsReadOnlyAttribute);
                if (!Object.Equals(readOnly, false)) return false;
            }
            return field.Current.HasKeyboardFocus && !field.Current.IsPassword &&
                Automation.Compare(field, AutomationElement.FocusedElement);
        }

        static string SendToWindow(Plan p)
        {
            const string retry = "Выбери окно заново.";
            uint id;
            IntPtr front = GetForegroundWindow();
            if (front != p.Window)
            {
                if (GetWindowThreadProcessId(front, out id) == 0 || id != ownId || !SetForegroundWindow(p.Window))
                    return retry;
                // Activation crosses input queues. Wait briefly for the target to
                // process its pending messages before inspecting keyboard focus.
                IntPtr ignored;
                SendMessageTimeout(p.Window, 0, IntPtr.Zero, IntPtr.Zero, 2, 200, out ignored);
            }
            if (GetForegroundWindow() != p.Window || IsIconic(p.Window)) return retry;
            var keys = new List<Input>();
            if (p.Action == Kind.Type)
            {
                if (!Editable(p)) return "Выбери поле ввода текста.";
                foreach (char c in p.Payload)
                {
                    keys.Add(new Input { Type = 1, Scan = c, Flags = 4 }); // KEYEVENTF_UNICODE
                    keys.Add(new Input { Type = 1, Scan = c, Flags = 6 });
                }
            }
            else
            {
                ushort[] chord;
                switch (p.Action)
                {
                    case Kind.NewTab: chord = new ushort[] { 17, 84 }; break;
                    case Kind.NextTab: chord = new ushort[] { 17, 9 }; break;
                    case Kind.PrevTab: chord = new ushort[] { 17, 16, 9 }; break;
                    case Kind.Back: chord = new ushort[] { 18, 37 }; break;
                    case Kind.Forward: chord = new ushort[] { 18, 39 }; break;
                    default: return "Неизвестная команда.";
                }
                foreach (ushort key in chord)
                    keys.Add(new Input { Type = 1, Key = key, Flags = key == 37 || key == 39 ? 1u : 0u });
                for (int i = chord.Length - 1; i >= 0; --i)
                    keys.Add(new Input { Type = 1, Key = chord[i], Flags = keys[i].Flags | 2 });
            }
            foreach (int modifier in new[] { 16, 17, 18, 91, 92 })
                if (GetAsyncKeyState(modifier) < 0) return "Сначала отпусти клавиши.";
            if (GetForegroundWindow() != p.Window || GetWindowThreadProcessId(p.Window, out id) == 0 ||
                id != p.ProcessId || IntPtr.Size != 8) return retry;
            uint sent = SendInput((uint)keys.Count, keys.ToArray(), Marshal.SizeOf(typeof(Input)));
            if (sent != keys.Count) return "Сбой ввода. Проверь окно.";
            return p.Action == Kind.Type ? "Текст введён без отправки." : "Команда передана браузеру.";
        }

        // Native INPUT layout for x64. Include the full union even for keyboard input.
        [StructLayout(LayoutKind.Explicit, Size = 40)]
        struct Input
        {
            [FieldOffset(0)] public uint Type;
            [FieldOffset(8)] public ushort Key;
            [FieldOffset(10)] public ushort Scan;
            [FieldOffset(12)] public uint Flags;
        }

        delegate bool WindowCallback(IntPtr handle, IntPtr data);
        [DllImport("user32.dll")] static extern bool EnumWindows(WindowCallback callback, IntPtr data);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr handle);
        [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr handle);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr handle);
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr handle, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowTextLength(IntPtr handle);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr handle, out uint pid);
        [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr handle);
        [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr handle, uint message, IntPtr wParam,
            IntPtr lParam, uint flags, uint timeout, out IntPtr result);
        [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr handle, int command);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")] static extern uint SendInput(uint count, [In] Input[] keys, int bytes);
    }
}
