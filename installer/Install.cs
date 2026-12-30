using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32;

namespace Orbit
{
    static class Install
    {
        public const string Version = ReleaseInfo.Version;
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string AppsKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\OrbitIsland";
        public const string CloseFirst = "Закройте Atleyra через значок в трее и повторите попытку.";
        // Old shortcuts, pinned targets and autorun commands still point here. Never use a
        // directory from the registry as a write destination. Only these two paths are ours.
        static readonly string Programs = Path.Combine(UserFolder(Environment.SpecialFolder.LocalApplicationData), "Programs");
        static readonly string LegacyFolder = Path.Combine(Programs, "OrbitIsland");
        public static readonly bool LegacyLocation = HasLegacyLocation();
        public static readonly string Folder = LegacyLocation ? LegacyFolder : Path.Combine(Programs, "Atleyra");
        public static readonly string Exe = Path.Combine(Folder, LegacyLocation ? "Orbit.exe" : "Atleyra.exe");
        static Install() { }
        static bool HasLegacyLocation()
        {
            using (var key = Registry.CurrentUser.OpenSubKey(AppsKey))
                return key != null && Same(key.GetValue("InstallLocation") as string, LegacyFolder);
        }
        static readonly string Remover = Path.Combine(Folder, "Uninstall.exe");
        static readonly string Source = Assembly.GetExecutingAssembly().Location;
        static readonly string UninstallCommand = "\"" + Remover + "\" --remove";
        static readonly string StartLink = Path.Combine(UserFolder(Environment.SpecialFolder.Programs), "Atleyra.lnk");
        static readonly string DesktopLink = Path.Combine(UserFolder(Environment.SpecialFolder.DesktopDirectory), "Atleyra.lnk");
        static readonly string OldStart = Path.Combine(UserFolder(Environment.SpecialFolder.Programs), "Orbit.lnk");
        static readonly string OldDesktop = Path.Combine(UserFolder(Environment.SpecialFolder.DesktopDirectory), "Orbit.lnk");

        static string UserFolder(Environment.SpecialFolder name)
        {
            var result = Environment.GetFolderPath(name, Environment.SpecialFolderOption.DoNotVerify);
            if (!Path.IsPathRooted(result)) throw new IOException("Недоступна папка профиля Windows.");
            return result;
        }

        public static Stream Payload() { return Assembly.GetExecutingAssembly().GetManifestResourceStream("Orbit.Payload"); }
        static bool Same(string a, string b) { return String.Equals(a, b, StringComparison.OrdinalIgnoreCase); }
        public static bool Removing { get { return Same(Source, Remover); } }
        public static bool OurStartup(string command) { return Same(command, "\"" + Exe + "\" --tray"); }
        static bool? Registration(object entry)
        {
            if (entry == null) return false;
            return OurStartup(entry as string) ? (bool?)true : null;
        }
        public static bool? ReadStartup()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunKey))
                    return Registration(key == null ? null : key.GetValue("OrbitIsland"));
            }
            catch (Exception) { return null; }
        }
        // Only invoked for a changed checkbox after installation succeeded.
        public static bool SetStartup(bool enabled)
        {
            try
            {
                string command = "\"" + Exe + "\" --tray";
                if (enabled && (command.Length > 260 || !File.Exists(Exe))) return false;
                using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    bool? current = Registration(key.GetValue("OrbitIsland"));
                    if (!current.HasValue) return false;
                    if (current == enabled) return true;
                    if (enabled) key.SetValue("OrbitIsland", command);
                    else key.DeleteValue("OrbitIsland", false);
                }
                return ReadStartup() == enabled;
            }
            catch (Exception) { return false; }
        }
        public static bool OnDesktop { get { return OwnLink(DesktopLink) || (LegacyLocation && OwnLink(OldDesktop)); } }
        public static bool Installed
        {
            get
            {
                using (var key = Registry.CurrentUser.OpenSubKey(AppsKey))
                {
                    if (key == null) return false;
                    if (!Same(key.GetValue("InstallLocation") as string, Folder) ||
                        !Same(key.GetValue("UninstallString") as string, UninstallCommand))
                        throw new IOException("Имя OrbitIsland в списке приложений уже занято.");
                    return true;
                }
            }
        }

        // The Windows shortcut API is used only for the two fixed, per-user links.
        static bool Link(string path, bool write)
        {
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true));
            try
            {
                dynamic link = shell.CreateShortcut(path);
                try
                {
                    if (!write) return Same((string)link.TargetPath, Exe) && String.IsNullOrEmpty((string)link.Arguments);
                    link.TargetPath = Exe;
                    link.WorkingDirectory = Folder;
                    link.IconLocation = Exe + ",0";
                    link.Description = "Atleyra от Melotte · Чат с Айлби и виджеты Windows";
                    link.Save();
                    return true;
                }
                finally { Marshal.FinalReleaseComObject(link); }
            }
            finally { Marshal.FinalReleaseComObject(shell); }
        }

        static bool OwnLink(string path)
        {
            if (!File.Exists(path) || IsRedirected(path)) return false;
            try { return Link(path, false); } catch { return false; }
        }

        static bool IsRedirected(string path)
        {
            return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;
        }

        static void Validate(string path, bool installed, string original, string previous)
        {
            if (!File.Exists(path)) return;
            if (!installed || IsRedirected(path)) throw new IOException("Путь занят. Проверьте папку установки.\n" + path);
            var info = FileVersionInfo.GetVersionInfo(path);
            bool current = Same(info.ProductName, "Atleyra") && Same(info.OriginalFilename, original);
            bool compatible = (LegacyLocation || Same(path, Remover)) &&
                Same(info.ProductName, "Orbit") && Same(info.OriginalFilename, previous);
            if (!current && !compatible)
                throw new IOException("Путь занят другим файлом. Переместите его и повторите попытку.\n" + path);
        }

        public static void Apply(bool remove, bool desktop)
        {
            bool free;
            // Hold the same single-instance gate as Orbit throughout replacement.
            using (var gate = new Mutex(false, @"Local\Orbit.Island.App.1", out free))
            {
                if (!free) throw new InvalidOperationException(CloseFirst);
                bool installed = Installed;
                if (Directory.Exists(Folder) && IsRedirected(Folder))
                    throw new IOException("Папка Atleyra перенаправлена. Проверьте путь установки.");
                Validate(Exe, installed, "Atleyra.exe", "Orbit.exe");
                Validate(Remover, installed, "Atleyra-Setup.exe", "Orbit-Setup.exe");
                if (remove)
                {
                    if (!installed) throw new IOException("Atleyra уже удалена.");
                    Remove();
                }
                else Put(installed, desktop);
            }
        }

        // Staging stays on the destination volume. Never overwrite another app's link.
        static void Put(bool installed, bool desktop)
        {
            Directory.CreateDirectory(Folder);
            using (var files = new Changes())
            {
                files.Write(Exe, delegate(string staged)
                {
                    using (var source = Payload())
                    using (var output = new FileStream(staged, FileMode.CreateNew, FileAccess.Write))
                        source.CopyTo(output);
                });
                files.Write(Remover, delegate(string staged) { File.Copy(Source, staged); });
                files.Shortcut(StartLink, true);
                files.Shortcut(DesktopLink, desktop);
                if (LegacyLocation)
                {
                    files.Shortcut(OldStart, false);
                    files.Shortcut(OldDesktop, false);
                }
                try
                {
                    using (var key = Registry.CurrentUser.CreateSubKey(AppsKey))
                    {
                        key.SetValue("InstallLocation", Folder);
                        key.SetValue("UninstallString", UninstallCommand);
                        key.SetValue("DisplayIcon", "\"" + Exe + "\",0");
                        key.SetValue("Publisher", "fxfd24");
                        key.SetValue("URLInfoAbout", "https://fxfd24.github.io/Melotte/");
                        key.SetValue("NoModify", 1);
                        key.SetValue("NoRepair", 1);
                        key.SetValue("EstimatedSize", (int)((new FileInfo(Exe).Length + new FileInfo(Remover).Length + 1023) / 1024));
                        key.SetValue("DisplayVersion", Version);
                        key.SetValue("DisplayName", "Atleyra");
                    }
                }
                catch
                {
                    if (!installed) Registry.CurrentUser.DeleteSubKey(AppsKey, false);
                    throw;
                }
                files.Commit();
            }
        }

        static void Remove()
        {
            // Keep preferences, shelf items and any unrelated files intact.
            if (Same(Environment.CurrentDirectory, Folder)) Environment.CurrentDirectory = Path.GetTempPath();
            using (var files = new Changes())
            {
                files.Shortcut(StartLink, false);
                files.Shortcut(DesktopLink, false);
                if (LegacyLocation)
                {
                    files.Shortcut(OldStart, false);
                    files.Shortcut(OldDesktop, false);
                }
                files.Retire(Exe);
                // A running image can be renamed, but Windows may keep it locked
                // through process exit. Leave only that temporary file to Windows.
                files.Retire(Remover, Removing ? Path.Combine(Path.GetTempPath(), "Atleyra-" + Guid.NewGuid().ToString("N") + ".tmp") : null);
                using (var key = Registry.CurrentUser.OpenSubKey(RunKey, true))
                {
                    if (key != null && OurStartup(key.GetValue("OrbitIsland") as string))
                        key.DeleteValue("OrbitIsland", false);
                }
                Registry.CurrentUser.DeleteSubKey(AppsKey, false);
                files.Commit();
            }
            try { Directory.Delete(Folder, false); }
            catch (IOException) { } // Not empty, or still in use.
            catch (UnauthorizedAccessException) { }
        }

        sealed class Changes : IDisposable
        {
            readonly Stack<Action> rollback = new Stack<Action>();
            readonly List<string> retired = new List<string>();
            static string Temp(string path) { return Path.Combine(Path.GetDirectoryName(path), "Atleyra-" + Guid.NewGuid().ToString("N")); }
            static void Delete(string path) { try { File.Delete(path); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
            public void Write(string path, Action<string> create)
            {
                string staged = Temp(path) + Path.GetExtension(path);
                try
                {
                    create(staged);
                    if (File.Exists(path))
                    {
                        string previous = Temp(path);
                        File.Replace(staged, path, previous);
                        retired.Add(previous);
                        rollback.Push(delegate { File.Replace(previous, path, null); });
                    }
                    else
                    {
                        File.Move(staged, path);
                        rollback.Push(delegate { File.Delete(path); });
                    }
                }
                finally { Delete(staged); }
            }

            public void Shortcut(string path, bool wanted)
            {
                if (OwnLink(path)) { if (!wanted) Retire(path); return; }
                if (!wanted) return;
                if (File.Exists(path)) throw new IOException("Ярлык Atleyra уже используется. Переименуйте его перед установкой.\n" + path);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                Write(path, staged => Link(staged, true));
            }

            public void Retire(string path, string destination = null)
            {
                if (!File.Exists(path)) return;
                var previous = destination ?? Temp(path);
                File.Move(path, previous);
                retired.Add(previous);
                rollback.Push(delegate { File.Move(previous, path); });
            }

            public void Commit()
            {
                rollback.Clear();
                foreach (var path in retired) Delete(path);
            }

            public void Dispose()
            {
                while (rollback.Count > 0)
                {
                    try { rollback.Pop()(); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
        }
    }
}
