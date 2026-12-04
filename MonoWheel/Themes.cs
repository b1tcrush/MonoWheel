using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

namespace MonoWheel
{
    // Themes are data only: a theme.json file plus optional pictures and fonts
    public partial class MainWindow
    {
        private class Theme
        {
            public string Name { get; set; } = "My Theme";
            public string Body { get; set; } = "#F5F5F7";
            public string Ring { get; set; } = "#E5E5EA";
            public string Icons { get; set; } = "#6E6E73";
            public string Center { get; set; } = "#FFFFFF";
            public string Screen { get; set; } = "#FFFFFF";
            public string Text { get; set; } = "#1D1D1F";
            public string Title { get; set; } = "#1D1D1F";
            public string Selection { get; set; } = "#0066CC";
            public string SelectionText { get; set; } = "#FFFFFF";
            public string Font { get; set; } = "Inter, Segoe UI";
            public string FontFile { get; set; } = "";      // for example "myfont.ttf"
            public string Wallpaper { get; set; } = "";     // for example "wallpaper.png"
            public string Pattern { get; set; } = "";       // "cross", "hex" or empty
            public bool ShowArt { get; set; } = true;
            public double ScreenHeight { get; set; } = 220; // 180 to 260
            public double WheelSize { get; set; } = 240;    // 180 to 240
            public double WheelOffset { get; set; } = 0;    // -30 (left) to 30 (right)
            public bool WheelOnTop { get; set; } = false;
        }

        private static string ThemesFolder => Path.Combine(DataFolder, "Themes");
        private static string ThemeChoiceFile => Path.Combine(DataFolder, "theme.txt");

        // Folder is empty for built-in themes
        private static List<(Theme Theme, string Folder)> BuiltInThemes() => new()
        {
            (new Theme { Name = "Retro White" }, ""),
            (new Theme
            {
                Name = "Silver Cross", Body = "#111113", Ring = "#2A2A2E", Icons = "#D8D8DC", Center = "#8E8E93",
                Screen = "#08080A", Text = "#F2F2F7", Title = "#F2F2F7", Selection = "#8E8E93",
                SelectionText = "#FFFFFF", Font = "Old English Text MT, Palatino Linotype", Pattern = "cross"
            }, ""),
            (new Theme
            {
                Name = "Red Grid", Body = "#140506", Ring = "#8F0F14", Icons = "#FFFFFF", Center = "#1A1A1A",
                Screen = "#2A070A", Text = "#FFFFFF", Title = "#FFFFFF", Selection = "#000000",
                SelectionText = "#FF4B4B", Font = "Verdana, Segoe UI", Pattern = "hex"
            }, ""),
            (new Theme
            {
                Name = "Hazy Blush", Body = "#E9DADD", Ring = "#C9AEB5", Icons = "#3B2A30", Center = "#F6ECEE",
                Screen = "#7D626B", Text = "#FFFFFF", Title = "#FFFFFF", Selection = "#F6ECEE",
                SelectionText = "#3B2A30", Font = "Georgia", Pattern = "haze"
            }, ""),
            (new Theme
            {
                Name = "Deep Tide", Body = "#0B1A24", Ring = "#16384A", Icons = "#BFE6EF", Center = "#2C6276",
                Screen = "#06121B", Text = "#E5F7FA", Title = "#E5F7FA", Selection = "#2C6276",
                SelectionText = "#FFFFFF", Font = "Trebuchet MS", Pattern = "waves"
            }, ""),
            (new Theme
            {
                Name = "Static Violet", Body = "#17101F", Ring = "#35234A", Icons = "#E4D6F5", Center = "#6B4A91",
                Screen = "#120B1B", Text = "#F1E9FA", Title = "#F1E9FA", Selection = "#6B4A91",
                SelectionText = "#FFFFFF", Font = "Consolas", Pattern = "static"
            }, "")
        };

        private List<(Theme Theme, string Folder)> AllThemes()
        {
            var themes = BuiltInThemes();
            try
            {
                if (!Directory.Exists(ThemesFolder)) return themes;
                foreach (var folder in Directory.GetDirectories(ThemesFolder))
                {
                    var theme = ReadTheme(folder);
                    if (theme != null) themes.Add((theme, folder));
                }
            }
            catch (Exception)
            {
                // The built-in themes still work
            }
            return themes;
        }

        private static Theme? ReadTheme(string folder)
        {
            try
            {
                var options = new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true,
                    ReadCommentHandling = JsonCommentHandling.Skip,
                    AllowTrailingCommas = true
                };
                return JsonSerializer.Deserialize<Theme>(File.ReadAllText(Path.Combine(folder, "theme.json")), options);
            }
            catch (Exception)
            {
                return null;
            }
        }

        private List<Item> ThemeItems()
        {
            var items = AllThemes()
                .Select(t => new Item(t.Theme.Name, () => ChooseTheme(t.Theme, t.Folder)))
                .ToList();
            items.Add(new Item("Import Theme (.zip)", ImportTheme));
            items.Add(new Item("Open Themes Folder", OpenThemesFolder));
            return items;
        }

        private void ChooseTheme(Theme theme, string folder)
        {
            ApplyTheme(theme, folder);
            try
            {
                Directory.CreateDirectory(DataFolder);
                File.WriteAllText(ThemeChoiceFile, theme.Name);
            }
            catch (Exception)
            {
                // The theme still applies for this session
            }
            Render();
        }

        private void LoadTheme()
        {
            // Ctrl+R always brings back the starter theme, even if a theme is unreadable
            PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.R && Keyboard.Modifiers == ModifierKeys.Control)
                    ChooseTheme(new Theme { Name = "Retro White" }, "");
            };

            var batteryClock = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
            batteryClock.Tick += (s, e) => UpdateBattery();
            batteryClock.Start();
            UpdateBattery();

            string name = "Retro White";
            try
            {
                if (File.Exists(ThemeChoiceFile)) name = File.ReadAllText(ThemeChoiceFile).Trim();
            }
            catch (Exception)
            {
                // Use the starter theme
            }
            var all = AllThemes();
            var match = all.FirstOrDefault(t => t.Theme.Name == name);
            if (match.Theme == null) match = all[0];
            ApplyTheme(match.Theme, match.Folder);
        }

        private void ApplyTheme(Theme t, string folder)
        {
            var fallback = new Theme();
            Resources["BodyBrush"] = Paint(t.Body, fallback.Body);
            Resources["RingBrush"] = Paint(t.Ring, fallback.Ring);
            Resources["IconBrush"] = Paint(t.Icons, fallback.Icons);
            Resources["CenterBrush"] = Paint(t.Center, fallback.Center);
            Resources["TextBrush"] = Paint(t.Text, fallback.Text);
            Resources["TitleBrush"] = Paint(t.Title, fallback.Title);
            Resources["SelectBrush"] = Paint(t.Selection, fallback.Selection);
            Resources["SelectTextBrush"] = Paint(t.SelectionText, fallback.SelectionText);

            var background = Paint(t.Screen, fallback.Screen);
            if (!string.IsNullOrEmpty(t.Pattern)) background = DrawPattern(t.Pattern, background);
            var picture = ThemeFile(folder, t.Wallpaper);
            if (picture != null) background = LoadWallpaper(picture) ?? background;
            Resources["ScreenBrush"] = background;

            try
            {
                var fontFile = ThemeFile(folder, t.FontFile);
                if (fontFile != null)
                {
                    var family = Fonts.GetFontFamilies(new Uri(fontFile)).FirstOrDefault();
                    FontFamily = family ?? new FontFamily("Segoe UI");
                }
                else FontFamily = new FontFamily(string.IsNullOrWhiteSpace(t.Font) ? fallback.Font : t.Font);
            }
            catch (Exception)
            {
                FontFamily = new FontFamily("Segoe UI");
            }

            ArtPanel.Visibility = t.ShowArt ? Visibility.Visible : Visibility.Collapsed;
            ScreenBorder.Height = Limit(t.ScreenHeight, 180, 260, 220);

            double scale = Limit(t.WheelSize, 180, 240, 240) / 240;
            WheelHost.LayoutTransform = new ScaleTransform(scale, scale);
            WheelHost.RenderTransform = new TranslateTransform(Limit(t.WheelOffset, -30, 30, 0), 0);

            // Move only the screen and wheel, so the title bar stays put
            Root.Children.Remove(ScreenBorder);
            Root.Children.Remove(WheelHost);
            if (t.WheelOnTop)
            {
                WheelHost.Margin = new Thickness(0, 0, 0, 38);
                Root.Children.Add(WheelHost);
                Root.Children.Add(ScreenBorder);
            }
            else
            {
                WheelHost.Margin = new Thickness(0, 38, 0, 0);
                Root.Children.Add(ScreenBorder);
                Root.Children.Add(WheelHost);
            }
        }

        private static double Limit(double value, double low, double high, double normal) =>
            double.IsFinite(value) ? Math.Clamp(value, low, high) : normal;

        private static Brush Paint(string color, string fallback)
        {
            try
            {
                return new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
            }
            catch (Exception)
            {
                return new SolidColorBrush((Color)ColorConverter.ConvertFromString(fallback));
            }
        }

        // Only plain file names inside the theme's own folder are allowed
        private static string? ThemeFile(string folder, string name)
        {
            if (folder.Length == 0 || string.IsNullOrWhiteSpace(name) || name != Path.GetFileName(name)) return null;
            var path = Path.Combine(folder, name);
            return File.Exists(path) ? path : null;
        }

        private static Brush? LoadWallpaper(string path)
        {
            try
            {
                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.DecodePixelWidth = 600;
                image.UriSource = new Uri(path);
                image.EndInit();
                image.Freeze();
                return new ImageBrush(image) { Stretch = Stretch.UniformToFill };
            }
            catch (Exception)
            {
                return null;
            }
        }

        // Original wallpapers drawn with code
        private static Brush DrawPattern(string pattern, Brush background)
        {
            var group = new DrawingGroup();
            group.Children.Add(new GeometryDrawing(background, null, new RectangleGeometry(new Rect(0, 0, 300, 220))));

            if (pattern == "haze")
            {
                // Soft overlapping clouds of light
                var random = new Random(7);
                for (int i = 0; i < 14; i++)
                {
                    var glow = new RadialGradientBrush(Color.FromArgb(70, 255, 225, 232), Color.FromArgb(0, 255, 225, 232));
                    var middle = new Point(random.Next(300), random.Next(220));
                    group.Children.Add(new GeometryDrawing(glow, null, new EllipseGeometry(middle, 80, 55)));
                }
            }
            else if (pattern == "waves")
            {
                var pen = new Pen(new SolidColorBrush(Color.FromArgb(90, 80, 180, 205)), 1.5);
                for (int y = 20; y < 230; y += 18)
                    group.Children.Add(new GeometryDrawing(null, pen, Geometry.Parse(FormattableString.Invariant(
                        $"M0,{y} C50,{y - 18} 100,{y + 18} 150,{y} C200,{y - 18} 250,{y + 18} 300,{y}"))));
            }
            else if (pattern == "static")
            {
                var random = new Random(11);
                for (int i = 0; i < 450; i++)
                {
                    var dash = new SolidColorBrush(Color.FromArgb((byte)random.Next(20, 90), 190, 140, 235));
                    var area = new Rect(random.Next(300), random.Next(220), random.Next(2, 16), 1);
                    group.Children.Add(new GeometryDrawing(dash, null, new RectangleGeometry(area)));
                }
            }
            else if (pattern == "cross")
            {
                var shape = Geometry.Parse("M90,10 L112,38 L103,80 L165,72 L205,95 L165,118 L103,110 L110,185 L90,215 L70,185 L77,110 L30,118 L5,95 L30,72 L77,80 L68,38 Z");
                var fill = new SolidColorBrush(Color.FromArgb(70, 200, 200, 210));
                var edge = new Pen(new SolidColorBrush(Color.FromArgb(110, 235, 235, 240)), 2);
                group.Children.Add(new GeometryDrawing(fill, edge, shape));
            }
            else
            {
                var pen = new Pen(new SolidColorBrush(Color.FromArgb(80, 255, 60, 60)), 1);
                for (int column = 0; column < 14; column++)
                    for (int row = 0; row < 12; row++)
                    {
                        double x = column * 24, y = row * 21 + (column % 2) * 10.5;
                        var hex = FormattableString.Invariant(
                            $"M{x + 8},{y} L{x + 24},{y} L{x + 32},{y + 10.5} L{x + 24},{y + 21} L{x + 8},{y + 21} L{x},{y + 10.5} Z");
                        group.Children.Add(new GeometryDrawing(null, pen, Geometry.Parse(hex)));
                    }
            }

            group.ClipGeometry = new RectangleGeometry(new Rect(0, 0, 300, 220));
            return new DrawingBrush(group) { Stretch = Stretch.UniformToFill };
        }

        private void ImportTheme()
        {
            var dialog = new OpenFileDialog { Filter = "MonoWheel theme|*.zip" };
            if (dialog.ShowDialog(this) != true) return;
            try
            {
                using var zip = ZipFile.OpenRead(dialog.FileName);
                var allowed = new[] { ".json", ".png", ".jpg", ".jpeg", ".ttf", ".otf", ".txt" };
                var files = zip.Entries
                    .Where(f => f.Name.Length > 0 && allowed.Contains(Path.GetExtension(f.Name).ToLowerInvariant()))
                    .ToList();
                if (!files.Any(f => f.Name == "theme.json")) throw new InvalidDataException("No theme.json inside.");
                if (files.Count > 20 || files.Sum(f => f.Length) > 30_000_000)
                    throw new InvalidDataException("The theme is too big.");

                var target = Path.Combine(ThemesFolder, Path.GetFileNameWithoutExtension(dialog.FileName));
                Directory.CreateDirectory(target);
                // Using only the file name keeps everything inside the theme's folder
                foreach (var file in files) file.ExtractToFile(Path.Combine(target, file.Name), true);

                var theme = ReadTheme(target) ?? throw new InvalidDataException("theme.json couldn't be read.");
                ChooseTheme(theme, target);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Couldn't import that theme: " + ex.Message, "MonoWheel");
            }
        }

        private void OpenThemesFolder()
        {
            try
            {
                // Include an editable example to copy
                var example = Path.Combine(ThemesFolder, "Example");
                var file = Path.Combine(example, "theme.json");
                if (!File.Exists(file))
                {
                    Directory.CreateDirectory(example);
                    File.WriteAllText(file, JsonSerializer.Serialize(
                        new Theme { Name = "Example", Wallpaper = "wallpaper.png" },
                        new JsonSerializerOptions { WriteIndented = true }));
                }
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(ThemesFolder) { UseShellExecute = true });
                Render();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Couldn't open the themes folder: " + ex.Message, "MonoWheel");
            }
        }

        // ---------- Battery ----------

        [StructLayout(LayoutKind.Sequential)]
        private struct PowerStatus
        {
            public byte AcLine, Flag, Percent, Saver;
            public int LifeTime, FullLifeTime;
        }

        [DllImport("kernel32.dll")]
        private static extern bool GetSystemPowerStatus(out PowerStatus status);

        private void UpdateBattery()
        {
            // Hidden on PCs without a battery
            BatteryText.Text = GetSystemPowerStatus(out var status) && status.Percent <= 100 && (status.Flag & 128) == 0
                ? $"{status.Percent}%" : "";
        }
    }
}
