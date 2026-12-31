using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

[assembly: AssemblyTitle("Atleyra — установка и удаление")]
#if ORBIT_PACKAGE
[assembly: AssemblyProduct("Orbit")]
#else
[assembly: AssemblyProduct("Atleyra")]
#endif
[assembly: AssemblyCompany("fxfd24")]
[assembly: AssemblyCopyright("© 2026 fxfd24 · Melotte")]

namespace Orbit
{
    sealed class Setup : Window
    {
        readonly bool remove, update;
        readonly StackPanel page = new StackPanel();
        readonly TextBlock error = Text("", 14, "#FFADB2");
        readonly CheckBox desktop, launch, atLogin;
        readonly bool? previousLogin;
        readonly Button action;
        readonly Border frame;
        bool busy;

        [STAThread]
        static int Main(string[] args)
        {
            bool test = args.Contains("--check");
            try
            {
                var app = new Application();
                if (test) { Check(); return 0; }
                bool free;
                using (var single = new Mutex(false, @"Local\Orbit.Island.Setup.1", out free))
                {
                    if (!free)
                    {
                        MessageBox.Show("Установка Atleyra уже открыта.", "Atleyra");
                        return 1;
                    }
                    bool removing = Install.Removing || args.Contains("--remove");
                    bool installed = Install.Installed;
                    if (!removing && args.Contains("--upgrade"))
                    {
                        // Let the instance that opened this window finish saving and releasing its mutex.
                        for (var i = 0; i < 50; i++)
                        {
                            Mutex gate;
                            if (!Mutex.TryOpenExisting(@"Local\Orbit.Island.App.1", out gate)) break;
                            gate.Dispose();
                            Thread.Sleep(100);
                        }
                    }
                    return app.Run(new Setup(removing, installed, installed && Install.OnDesktop, removing ? null : Install.ReadStartup()));
                }
            }
            catch (Exception ex)
            {
                if (test) File.WriteAllText("check.log", ex.ToString());
                else MessageBox.Show(ex.Message, "Atleyra", MessageBoxButton.OK, MessageBoxImage.Warning);
                return 1;
            }
        }

        Setup(bool removing, bool installed, bool onDesktop, bool? registered = false)
        {
            remove = removing;
            previousLogin = registered;
            update = installed && !removing;
            Title = remove ? "Удаление Atleyra" : "Установка Atleyra";
            FontFamily = new FontFamily("Segoe UI");
            Icon = Artwork.Logo(64, true);
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            SizeToContent = SizeToContent.WidthAndHeight;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            var shell = new StackPanel();
            frame = new Border {
                Width = 456, Background = Artwork.Ink("#0E1420"),
                BorderBrush = Artwork.Ink("#39465B"), BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(24), Child = shell
            };
            shell.Children.Add(Header());
            page.Margin = new Thickness(27, 16, 27, 26);
            shell.Children.Add(page);
            Heading(remove ? "Удалить Atleyra?" : update ? "Обновление Atleyra" : "Установка Atleyra",
                remove ? "Приложение и его ярлыки будут удалены. Ваши настройки и файлы сохранятся."
                : update ? "Настройки и чаты сохранятся. После обновления ищите Atleyra в меню «Пуск»."
                : "Виджеты работают сразу. Для чата с Айлби выберите и скачайте модель в приложении. Ярлык появится в меню «Пуск».");

            var rows = new StackPanel();
            page.Children.Add(new Border {
                Background = Artwork.Ink("#171F2E"), CornerRadius = new CornerRadius(16), Child = rows,
                Padding = new Thickness(0, 4, 0, 4)
            });
            var pathRow = new DockPanel { Margin = new Thickness(16, 10, 14, 11) };
            var folder = Shape("M1,6 V4 Q1,2 3,2 H8 L11,5 H20 Q22,5 22,7 V17 Q22,19 20,19 H3 Q1,19 1,17 Z M1,8H22", "#7DE8F0", 1.65);
            folder.Margin = new Thickness(0, 0, 13, 0);
            folder.VerticalAlignment = VerticalAlignment.Center;
            pathRow.Children.Add(folder);
            var path = new StackPanel();
            path.Children.Add(Text("Папка приложения", 14, "#F2F6FC", true));
            var location = Text(@"%LocalAppData%\Programs\" + (installed ? Path.GetFileName(Install.Folder) : "Atleyra"), 12.5, "#ADBBD0");
            location.TextTrimming = TextTrimming.CharacterEllipsis;
            location.TextWrapping = TextWrapping.NoWrap;
            location.ToolTip = Install.Folder;
            location.Margin = new Thickness(0, 2, 0, 0);
            path.Children.Add(location);
            pathRow.Children.Add(path);
            rows.Children.Add(pathRow);
            if (!remove)
            {
                rows.Children.Add(new Border {
                    Background = Artwork.Ink("#2B3647"), Height = 1, Margin = new Thickness(16, 0, 16, 4)
                });
                rows.Children.Add(desktop = Option("Создать ярлык на рабочем столе", onDesktop));
                rows.Children.Add(launch = Option("Запустить Atleyra после установки", true));
                if (registered.HasValue)
                    rows.Children.Add(atLogin = Option("Запускать при входе в Windows", registered.Value));
            }
            error.Visibility = Visibility.Collapsed;
            error.Margin = new Thickness(0, 13, 0, 0);
            page.Children.Add(error);
            var buttons = new DockPanel { Margin = new Thickness(0, 23, 0, 0) };
            var cancel = ButtonFor("Отмена", false, false, delegate { Close(); });
            cancel.Width = 127;
            cancel.Margin = new Thickness(0, 0, 10, 0);
            buttons.Children.Add(cancel);
            string label = remove ? "Удалить Atleyra" : update ? "Обновить Atleyra" : "Установить Atleyra";
            action = ButtonFor(label, true, remove, Apply);
            action.IsDefault = !remove;
            buttons.Children.Add(action);
            page.Children.Add(buttons);
            Content = new ScrollViewer {
                Content = frame, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, MaxHeight = SystemParameters.WorkArea.Height - 12
            };
            PreviewKeyDown += delegate(object sender, KeyEventArgs e) { if (e.Key == Key.Escape && !busy) Close(); };
            Closing += delegate(object sender, System.ComponentModel.CancelEventArgs e) { e.Cancel = busy; };
        }

        static TextBlock Text(string text, double size, string color, bool bold = false)
        {
            return new TextBlock {
                Text = text, FontSize = size, Foreground = Artwork.Ink(color),
                FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap
            };
        }

        static System.Windows.Shapes.Path Shape(string data, string stroke, double width)
        {
            return new System.Windows.Shapes.Path {
                Data = Geometry.Parse(data), Stroke = Artwork.Ink(stroke), StrokeThickness = width,
                StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round
            };
        }

        void Heading(string title, string copy)
        {
            page.Children.Add(Text(title, 24, "#F7FAFF", true));
            var intro = Text(copy, 14.5, "#B4C0D4");
            intro.LineHeight = 21;
            intro.Margin = new Thickness(0, 5, 0, 19);
            page.Children.Add(intro);
        }

        Grid Header()
        {
            var hero = new Grid { Height = 164 };
            var clip = Geometry.Parse("M0,24Q0,0 24,0 H430Q454,0 454,24 V164 H0 Z");
            var background = new Border {
                Background = new ImageBrush(Artwork.Night()) { Stretch = Stretch.Fill },
                Clip = clip
            };
            background.Child = new Border {
                Background = new LinearGradientBrush {
                    StartPoint = new Point(0,0), EndPoint = new Point(0,1),
                    GradientStops = new GradientStopCollection {
                        new GradientStop(Artwork.ColorOf("#000E1420"), .6),
                        new GradientStop(Artwork.ColorOf("#0E1420"), 1)
                    }
                }
            };
            hero.Children.Add(background);
            var mark = new StackPanel {
                VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(27, 0, 0, 2), IsHitTestVisible = false
            };
            var brand = new StackPanel { Orientation = Orientation.Horizontal };
            brand.Children.Add(new Orbi(true) { VerticalAlignment=VerticalAlignment.Center });
            var name = Text("Atleyra", 34, "#FFFFFF", true);
            name.Margin = new Thickness(8, -2, 0, 2);
            brand.Children.Add(name);
            var version = Text(Install.Version, 12, "#C2DAEB", true);
            version.VerticalAlignment = VerticalAlignment.Center;
            version.Margin = new Thickness(9, 10, 0, 0);
            brand.Children.Add(version);
            mark.Children.Add(brand);
            var tagline = Text("Melotte  ·  Айлби всегда рядом", 15, "#E4F6FF");
            tagline.Margin = new Thickness(2, 5, 0, 0);
            mark.Children.Add(tagline);
            hero.Children.Add(mark);
            var close = ButtonFor("Закрыть", false, false, delegate { Close(); });
            close.HorizontalAlignment = HorizontalAlignment.Right;
            close.VerticalAlignment = VerticalAlignment.Top;
            close.Width = close.Height = 32;
            close.Margin = new Thickness(0, 13, 13, 0);
            var icon = Shape("M1,1L11,11 M1,11L11,1", "#E0EAFA", 1.6);
            icon.HorizontalAlignment = HorizontalAlignment.Center;
            icon.VerticalAlignment = VerticalAlignment.Center;
            ((Border)close.Content).Child = icon;
            ((Border)close.Content).CornerRadius = new CornerRadius(16);
            hero.Children.Add(close);
            hero.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e)
            {
                if (!busy && e.ButtonState == MouseButtonState.Pressed) DragMove();
            };
            return hero;
        }

        static void StyleButton(ButtonBase button, string name, Border panel, string idle, string hover, string pressed)
        {
            AutomationProperties.SetName(button, name);
            button.Template = new ControlTemplate(button.GetType()) {
                VisualTree = new FrameworkElementFactory(typeof(ContentPresenter))
            };
            button.Cursor = Cursors.Hand;
            button.Content = panel;
            var normal = Artwork.Ink(idle);
            var highlight = Artwork.Ink(hover);
            var down = Artwork.Ink(pressed);
            Action paint = delegate
            {
                panel.Background = button.IsPressed ? down : button.IsMouseOver || button.IsKeyboardFocused ? highlight : normal;
            };
            button.MouseEnter += delegate { paint(); };
            button.MouseLeave += delegate { paint(); };
            button.IsKeyboardFocusedChanged += delegate { paint(); };
            button.IsEnabledChanged += delegate { panel.Opacity = button.IsEnabled ? 1 : .65; };
            System.ComponentModel.DependencyPropertyDescriptor.FromProperty(ButtonBase.IsPressedProperty, typeof(ButtonBase))
                .AddValueChanged(button, delegate { paint(); });
            paint();
        }

        static Button ButtonFor(string name, bool primary, bool danger, Action handler)
        {
            var button = new Button { Height = 46 };
            var title = Text(name, 15, primary ? "#05161F" : "#E8F0FE", true);
            title.HorizontalAlignment = HorizontalAlignment.Center;
            title.VerticalAlignment = VerticalAlignment.Center;
            var panel = new Border { CornerRadius = new CornerRadius(14), Child = title };
            StyleButton(button, name, panel, danger ? "#FFA3A5" : primary ? "#74E6EE" : "#202A3A",
                danger ? "#FFC0C1" : primary ? "#A4F5FA" : "#2F4059",
                danger ? "#E6878A" : primary ? "#55C6D1" : "#172231");
            button.Click += delegate { handler(); };
            return button;
        }

        static CheckBox Option(string label, bool initial)
        {
            var toggle = new CheckBox { Height = 42, IsChecked = initial };
            var row = new DockPanel { Margin = new Thickness(16, 0, 8, 0) };
            var tick = Shape("M1,6L5,10L13,1", "#092231", 2);
            tick.HorizontalAlignment = HorizontalAlignment.Center;
            tick.VerticalAlignment = VerticalAlignment.Center;
            var check = new Border {
                Width = 21, Height = 21, CornerRadius = new CornerRadius(6),
                BorderThickness = new Thickness(1.5), Child = tick, Margin = new Thickness(0, 0, 13, 0)
            };
            Action update = delegate
            {
                bool on = toggle.IsChecked == true;
                check.BorderBrush = Artwork.Ink(on ? "#74E6EE" : "#8192AB");
                check.Background = on ? check.BorderBrush : Brushes.Transparent;
                tick.Visibility = on ? Visibility.Visible : Visibility.Hidden;
            };
            toggle.Checked += delegate { update(); };
            toggle.Unchecked += delegate { update(); };
            update();
            row.Children.Add(check);
            var text = Text(label, 14, "#EBF1FC");
            text.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(text);
            StyleButton(toggle, label, new Border { Child = row, CornerRadius = new CornerRadius(12) },
                "#00171F2E", "#233044", "#2B3A52");
            return toggle;
        }

        void Apply()
        {
            if (busy) return;
            busy = true;
            Cursor = Cursors.Wait;
            frame.IsEnabled = false;
            try { Install.Apply(remove, !remove && desktop.IsChecked == true); }
            catch (Exception ex)
            {
                error.Text = ex.Message;
                error.Visibility = Visibility.Visible;
                return;
            }
            finally
            {
                busy = false;
                frame.IsEnabled = true;
                Cursor = Cursors.Arrow;
            }
            bool loginFailed = !remove && atLogin != null && previousLogin != atLogin.IsChecked
                && !Install.SetStartup(atLogin.IsChecked == true);
            bool failed = false;
            if (!remove && launch.IsChecked == true)
            {
                try
                {
                    using (Process.Start(new ProcessStartInfo(Install.Exe) {
                        UseShellExecute = false, WorkingDirectory = Install.Folder
                    })) { }
                    if (!loginFailed) { Close(); return; }
                }
                catch { failed = true; }
            }
            Finish(failed, loginFailed);
        }

        void Finish(bool launchFailed, bool loginFailed = false)
        {
            action.IsDefault = false;
            page.Children.Clear();
            Heading(remove ? "Atleyra удалена" : "Atleyra установлена",
                remove ? "Ваши настройки сохранены на этом компьютере."
                : loginFailed ? "Откройте Атлейру через «Пуск». Изменить автозапуск не удалось. Проверьте «При запуске» в настройках островка."
                : launchFailed ? "Откройте Atleyra через меню «Пуск»."
                : "Откройте Atleyra через меню «Пуск». Нажмите на планету и скажите Айлби «Настрой всё под меня».");
            var done = ButtonFor("Готово", true, false, delegate { Close(); });
            done.IsDefault = true;
            page.Children.Add(done);
        }

        static void Check()
        {
            using (var input = Install.Payload())
            using (var output = new MemoryStream())
            {
                input.CopyTo(output);
                if (!File.ReadAllBytes(@"..\..\build\Atleyra.exe").SequenceEqual(output.ToArray())) throw new Exception("Payload mismatch");
            }
            var info = FileVersionInfo.GetVersionInfo(Assembly.GetExecutingAssembly().Location);
#if ORBIT_PACKAGE
            const string product = "Orbit";
#else
            const string product = "Atleyra";
#endif
            if (info.OriginalFilename != product + "-Setup.exe" || info.ProductName != product) throw new Exception("Installer metadata");
            if (Install.OurStartup("\"C:\\other\\Atleyra.exe\" --tray") || !Install.OurStartup("\"" + Install.Exe + "\" --tray"))
                throw new Exception("Startup ownership");
            var install = new Setup(false, false, false);
            if (install.desktop.IsChecked == true || install.launch.IsChecked != true || install.atLogin.IsChecked != false)
                throw new Exception("Default choices");
            if (new Setup(false, false, false, null).atLogin != null) throw new Exception("Another copy owns startup");
            install.Snapshot("install");
            install.Finish(false);
            install.Snapshot("ready");
            var update = new Setup(false, true, true, true);
            if (update.atLogin.IsChecked != true) throw new Exception("Retain existing login choice");
            update.Snapshot("update");
            update.error.Text = Install.CloseFirst;
            update.error.Visibility = Visibility.Visible;
            update.Snapshot("retry");
            new Setup(true, true, false).Snapshot("remove");
            File.WriteAllText("check.log", "OK: exact payload, metadata, startup ownership, defaults and 5 WPF views. No installation.");
        }

        void Snapshot(string name)
        {
            frame.UpdateLayout();
            frame.Measure(new Size(456, Double.PositiveInfinity));
            var size = new Size(456, Math.Ceiling(frame.DesiredSize.Height));
            frame.Arrange(new Rect(size));
            frame.UpdateLayout();
            var bitmap = new RenderTargetBitmap(912, (int)size.Height * 2, 192, 192, PixelFormats.Pbgra32);
            bitmap.Render(frame);
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(bitmap));
            using (var file = File.Create(name + ".png")) png.Save(file);
        }
    }
}
