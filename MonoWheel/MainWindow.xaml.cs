using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

namespace MonoWheel
{
    public partial class MainWindow : Window
    {
        private enum Zone { Back, Next, Play, Previous }

        // Info burned into an audio file
        private record Song(string Path, string Title, string Artist, string Album, ImageSource? Cover);

        // A menu row; Song is set on rows that can be deleted
        private record Item(string Label, Action? Choose = null, Song? Song = null, Action? Hold = null);

        // One menu level; Build is re-run so the list is always up to date
        private class Page
        {
            public string Title = "";
            public Func<List<Item>> Build = () => new();
            public int Selected;
            public Action<string>? Done;   // set on a name-entry page (a text box instead of a list)
        }

        private static readonly string DataFolder = System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MonoWheel");
        private static readonly string LibraryFile = System.IO.Path.Combine(DataFolder, "library.json");

        private readonly MediaPlayer player = new();
        private readonly List<Song> songs = new();
        private readonly DispatcherTimer clock = new() { Interval = TimeSpan.FromMilliseconds(250) };
        private readonly DispatcherTimer hold = new();
        private readonly DispatcherTimer centerHold = new() { Interval = TimeSpan.FromMilliseconds(600) };

        // Saved songs that can't be found right now (for example, on an unplugged drive)
        private readonly List<string> missing = new();
        private bool canSave = true;

        private readonly List<Page> pages = new();
        private bool showingPlayer;
        private bool centerHeld;

        // The list being played, so Next and Previous follow it
        private List<Song> queue = new();
        private int current = -1;
        private bool isPlaying;

        // Wheel gesture state
        private bool pressed, dragged, held;
        private Zone zone;
        private Point start;
        private double lastAngle, turned;

        public MainWindow()
        {
            InitializeComponent();
            player.Volume = 0.5;
            player.MediaEnded += (s, e) => Skip(1);
            player.MediaFailed += (s, e) =>
            {
                isPlaying = false;
                SongText.Text = "Couldn't play this song";
            };
            clock.Tick += (s, e) => UpdateNowPlaying();
            clock.Start();
            hold.Tick += Hold_Tick;
            centerHold.Tick += CenterHold_Tick;
            LoadLibrary();
            LoadPlaylists();
            LoadTheme();
            LoadSounds();
            Push(new Page { Title = "MonoWheel", Build = HomeItems });
            StartUpdateCheck();
        }

        // ---------- Menus ----------

        private List<Item> HomeItems() => new()
        {
            new("Songs", () => Open("Songs", SongsItems)),
            new("Playlists", () => Open("Playlists", PlaylistItems)),
            new("Add Songs", ImportSongs),
            new("Now Playing", ShowPlayer),
            new("Settings", () => Open("Settings", SettingsItems))
        };

        private List<Item> SongsItems() => new()
        {
            new("Artists", () => Open("Artists", ArtistItems)),
            new("All", () => Open("All", () => SongItems(songs.ToList())))
        };

        private List<Item> ArtistItems() => OrEmpty(songs
            .Select(s => s.Artist).Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(a => a, StringComparer.OrdinalIgnoreCase)
            .Select(a => new Item(a, () => Open(a, () => AlbumItems(a))))
            .ToList());

        private List<Item> AlbumItems(string artist) => OrEmpty(songs
            .Where(s => Same(s.Artist, artist))
            .Select(AlbumName).Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(a => a, StringComparer.OrdinalIgnoreCase)
            .Select(album => new Item(album, () => Open(album, () => SongItems(
                songs.Where(s => Same(s.Artist, artist) && Same(AlbumName(s), album)).ToList()))))
            .ToList());

        private List<Item> SongItems(List<Song> list) => OrEmpty(list
            .Select((s, i) => new Item($"{s.Title} - {s.Artist}", () => Play(list, i), s, () => SongOptions(s, false, null)))
            .ToList());

        private static List<Item> OrEmpty(List<Item> items) =>
            items.Count > 0 ? items : new() { new("No songs yet") };

        private static string AlbumName(Song s) => string.IsNullOrWhiteSpace(s.Album) ? "Singles" : s.Album;

        private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

        private void Open(string title, Func<List<Item>> build) => Push(new Page { Title = title, Build = build });

        private void Push(Page page)
        {
            RememberSelection();
            pages.Add(page);
            showingPlayer = false;
            Render();
        }

        private void RememberSelection()
        {
            if (!showingPlayer && pages.Count > 0) pages[^1].Selected = Math.Max(Menu.SelectedIndex, 0);
        }

        private void ShowPlayer()
        {
            RememberSelection();
            showingPlayer = true;
            Render();
        }

        private void GoBack()
        {
            if (showingPlayer) showingPlayer = false;
            else if (pages.Count > 1) pages.RemoveAt(pages.Count - 1);
            Render();
        }

        private void Render()
        {
            var page = pages[^1];
            bool entry = !showingPlayer && page.Done != null;
            Menu.Visibility = showingPlayer || entry ? Visibility.Collapsed : Visibility.Visible;
            NameEntry.Visibility = entry ? Visibility.Visible : Visibility.Collapsed;
            NowPlaying.Visibility = showingPlayer ? Visibility.Visible : Visibility.Collapsed;
            TitleText.Text = showingPlayer ? "Now Playing" : page.Title;

            if (showingPlayer)
            {
                UpdateNowPlaying();
                return;
            }
            if (entry)
            {
                Dispatcher.BeginInvoke(() =>
                {
                    NameBox.Focus();
                    NameBox.SelectAll();
                }, DispatcherPriority.Input);
                return;
            }
            var items = page.Build();
            Menu.ItemsSource = items.Select(i => i.Label).ToList();
            Menu.SelectedIndex = Math.Clamp(page.Selected, 0, Math.Max(items.Count - 1, 0));
            Menu.UpdateLayout();
            if (Menu.SelectedItem != null) Menu.ScrollIntoView(Menu.SelectedItem);
        }

        private Item? SelectedItem()
        {
            var items = pages[^1].Build();
            int index = Menu.SelectedIndex;
            return index >= 0 && index < items.Count ? items[index] : null;
        }

        // ---------- Center button: click to select, hold for options ----------

        private void Center_Down(object sender, MouseButtonEventArgs e)
        {
            centerHeld = false;
            centerHold.Start();
        }

        private void Center_Up(object sender, MouseButtonEventArgs e) => centerHold.Stop();

        private void Center_Lost(object sender, MouseEventArgs e) => centerHold.Stop();

        private void CenterHold_Tick(object? sender, EventArgs e)
        {
            centerHold.Stop();
            if (showingPlayer) return;
            var action = SelectedItem()?.Hold;
            if (action == null) return;
            centerHeld = true;
            PlayClick();
            action();
        }

        private void Select_Click(object sender, RoutedEventArgs e)
        {
            // Releasing after a hold shouldn't also count as a click
            if (centerHeld)
            {
                centerHeld = false;
                return;
            }
            PlayClick();
            if (!showingPlayer && pages[^1].Done != null) CommitName();
            else if (!showingPlayer) SelectedItem()?.Choose?.Invoke();
            else if (current >= 0) SongOptions(queue[current], true, null);
        }

        // ---------- Deleting ----------

        private void ConfirmDelete(Song song, bool fromPlayer)
        {
            Open("Delete this song?", () => new List<Item>
            {
                new("No, keep it", () =>
                {
                    GoBack();
                    GoBack();
                    if (fromPlayer) ShowPlayer();
                }),
                new("Yes, delete", () =>
                {
                    Delete(song);
                    GoBack();
                    GoBack();
                })
            });
        }

        // Removes the song from MonoWheel only; the file on your PC is not touched
        private void Delete(Song song)
        {
            songs.RemoveAll(s => s.Path == song.Path);
            RemoveFromPlaylists(song);
            SaveLibrary();

            int index = queue.FindIndex(s => s.Path == song.Path);
            if (index < 0) return;
            queue.RemoveAt(index);
            if (index < current) current--;
            else if (index == current)
            {
                player.Close();
                isPlaying = false;
                current = -1;
                SongText.Text = "Nothing playing";
                ArtistText.Text = "";
                AlbumText.Text = "";
                CoverArt.Source = null;
            }
        }

        // ---------- Library ----------

        private void LoadLibrary()
        {
            try
            {
                if (!System.IO.File.Exists(LibraryFile)) return;
                var paths = JsonSerializer.Deserialize<List<string>>(System.IO.File.ReadAllText(LibraryFile)) ?? new();
                foreach (var path in paths)
                {
                    if (System.IO.File.Exists(path)) songs.Add(ReadSong(path));
                    else missing.Add(path);
                }
            }
            catch (Exception)
            {
                // Don't overwrite a library that couldn't be read
                canSave = false;
            }
        }

        private void SaveLibrary()
        {
            if (!canSave) return;
            try
            {
                System.IO.Directory.CreateDirectory(DataFolder);
                var paths = songs.Select(s => s.Path).Concat(missing).Distinct().ToList();
                System.IO.File.WriteAllText(LibraryFile, JsonSerializer.Serialize(paths));
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Couldn't save your song list: " + ex.Message, "MonoWheel");
            }
        }

        private void ImportSongs()
        {
            var dialog = new OpenFileDialog
            {
                Multiselect = true,
                Filter = "Music files|*.mp3;*.wav;*.m4a;*.wma;*.aac"
            };
            if (dialog.ShowDialog(this) != true) return;
            var added = dialog.FileNames.Where(f => songs.All(s => s.Path != f)).Select(ReadSong).ToList();
            songs.AddRange(added);
            SaveLibrary();
            Open("All", () => SongItems(songs.ToList()));
        }

        private static Song ReadSong(string path)
        {
            string title = System.IO.Path.GetFileNameWithoutExtension(path);
            string artist = "Unknown Artist";
            string album = "";
            ImageSource? cover = null;

            try
            {
                using var file = TagLib.File.Create(path);
                var tag = file.Tag;
                if (!string.IsNullOrWhiteSpace(tag.Title)) title = tag.Title;
                var names = tag.Performers.Length > 0 ? tag.Performers : tag.AlbumArtists;
                if (names.Length > 0) artist = string.Join(", ", names);
                album = tag.Album ?? "";
                if (tag.Pictures.Length > 0) cover = LoadImage(tag.Pictures[0].Data.Data);
            }
            catch (Exception)
            {
                // Unreadable tags: keep the file name and whatever was read
            }

            return new Song(path, title, artist, album, cover);
        }

        private static ImageSource LoadImage(byte[] data)
        {
            using var stream = new System.IO.MemoryStream(data);
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.DecodePixelWidth = 200;
            image.StreamSource = stream;
            image.EndInit();
            image.Freeze();
            return image;
        }

        // ---------- Playback ----------

        private void Play(List<Song> list, int index)
        {
            queue = list.ToList();
            StartSong(index);
            ShowPlayer();
        }

        private void StartSong(int index)
        {
            current = index;
            var song = queue[index];
            player.Open(new Uri(song.Path));
            player.Play();
            isPlaying = true;
            SongText.Text = song.Title;
            ArtistText.Text = song.Artist;
            AlbumText.Text = song.Album;
            CoverArt.Source = song.Cover;
        }

        private void Skip(int step)
        {
            if (queue.Count == 0) return;
            int from = current < 0 ? 0 : current + step;
            StartSong((from + queue.Count) % queue.Count);
        }

        private void TogglePlay()
        {
            if (current < 0)
            {
                if (songs.Count > 0) Play(songs, 0);
                return;
            }
            if (isPlaying) player.Pause(); else player.Play();
            isPlaying = !isPlaying;
        }

        private void UpdateNowPlaying()
        {
            var position = player.Position;
            var length = player.NaturalDuration.HasTimeSpan ? player.NaturalDuration.TimeSpan : TimeSpan.Zero;
            Progress.Value = length > TimeSpan.Zero ? position / length : 0;
            TimeText.Text = $"{(int)position.TotalMinutes}:{position.Seconds:00} / {(int)length.TotalMinutes}:{length.Seconds:00}";
            VolumeText.Text = $"Volume {Math.Round(player.Volume * 100)}%  |  Center: options";
        }

        // ---------- Click wheel ----------

        // Angle of the mouse around the wheel's center: 0 = right, 90 = bottom
        private double AngleOf(Point p) =>
            Math.Atan2(p.Y - Wheel.ActualHeight / 2, p.X - Wheel.ActualWidth / 2) * 180 / Math.PI;

        private void Wheel_Down(object sender, MouseButtonEventArgs e)
        {
            start = e.GetPosition(Wheel);
            lastAngle = AngleOf(start);
            turned = 0;
            pressed = true;
            dragged = held = false;
            zone = lastAngle switch
            {
                >= -45 and < 45 => Zone.Next,
                >= 45 and < 135 => Zone.Play,
                >= -135 and < -45 => Zone.Back,
                _ => Zone.Previous
            };
            Wheel.CaptureMouse();
            hold.Interval = TimeSpan.FromMilliseconds(600);
            hold.Start();
        }

        private void Wheel_Move(object sender, MouseEventArgs e)
        {
            if (!pressed || held) return;
            var point = e.GetPosition(Wheel);
            if (!dragged)
            {
                if ((point - start).Length < 8) return;
                dragged = true;
                hold.Stop();
            }

            double angle = AngleOf(point);
            double change = angle - lastAngle;
            if (change > 180) change -= 360;
            if (change < -180) change += 360;
            lastAngle = angle;
            turned += change;

            // One step for every 20 degrees; clockwise moves down
            while (Math.Abs(turned) >= 20)
            {
                int step = Math.Sign(turned);
                turned -= step * 20;
                Scroll(step);
            }
        }

        private void Scroll(int step)
        {
            if (showingPlayer)
            {
                double before = player.Volume;
                player.Volume = Math.Clamp(player.Volume + step * 0.05, 0, 1);
                if (player.Volume != before) PlayTick();
                UpdateNowPlaying();
                return;
            }
            if (Menu.Items.Count == 0 || pages[^1].Done != null) return;
            int previous = Menu.SelectedIndex;
            Menu.SelectedIndex = Math.Clamp(Menu.SelectedIndex + step, 0, Menu.Items.Count - 1);
            if (Menu.SelectedIndex != previous) PlayTick();
            Menu.ScrollIntoView(Menu.SelectedItem);
        }

        private void Hold_Tick(object? sender, EventArgs e)
        {
            held = true;
            hold.Interval = TimeSpan.FromMilliseconds(200);
            if (zone == Zone.Next) player.Position += TimeSpan.FromSeconds(3);
            else if (zone == Zone.Previous)
            {
                var back = player.Position - TimeSpan.FromSeconds(3);
                player.Position = back > TimeSpan.Zero ? back : TimeSpan.Zero;
            }
            else if (zone == Zone.Play)
            {
                player.Stop();
                isPlaying = false;
                hold.Stop();
            }
            else hold.Stop();
        }

        private void Wheel_Up(object sender, MouseButtonEventArgs e)
        {
            if (!pressed) return;
            bool click = !dragged && !held;
            Wheel.ReleaseMouseCapture();
            if (!click) return;
            PlayClick();

            if (zone == Zone.Back) GoBack();
            else if (zone == Zone.Next) Skip(1);
            else if (zone == Zone.Play) TogglePlay();
            else if (current >= 0)
            {
                if (player.Position.TotalSeconds <= 5) Skip(-1);
                else player.Position = TimeSpan.Zero;
            }
        }

        private void Wheel_Lost(object sender, MouseEventArgs e)
        {
            pressed = false;
            hold.Stop();
        }

        // ---------- Custom Title Bar ----------

        private void Window_DragMove(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left) DragMove();
        }

        private void Minimize_Click(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState.Minimized;
        }

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
