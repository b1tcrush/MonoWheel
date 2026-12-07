using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;

namespace MonoWheel
{
    // What gets saved for one playlist: a name and the file paths of its songs, in order
    internal sealed class PlaylistData
    {
        public string Name { get; set; } = "";
        public List<string> Songs { get; set; } = new();
    }

    // Playlists: your own ordered lists of songs from the library
    public partial class MainWindow
    {
        private const int MaxNameLength = 30;

        private static string PlaylistsFile => System.IO.Path.Combine(DataFolder, "playlists.json");

        private readonly List<PlaylistData> playlists = new();
        private bool canSavePlaylists = true;

        // ---------- Saving ----------

        private void LoadPlaylists()
        {
            try
            {
                if (!File.Exists(PlaylistsFile)) return;
                var saved = JsonSerializer.Deserialize<List<PlaylistData>>(File.ReadAllText(PlaylistsFile)) ?? new();
                foreach (var playlist in saved)
                {
                    if (string.IsNullOrWhiteSpace(playlist.Name)) continue;
                    playlist.Songs ??= new();
                    playlists.Add(playlist);
                }
            }
            catch (Exception)
            {
                // Don't overwrite playlists that couldn't be read
                canSavePlaylists = false;
            }
        }

        private void SavePlaylists()
        {
            if (!canSavePlaylists) return;
            try
            {
                Directory.CreateDirectory(DataFolder);
                File.WriteAllText(PlaylistsFile, JsonSerializer.Serialize(playlists));
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Couldn't save your playlists: " + ex.Message, "MonoWheel");
            }
        }

        // ---------- Menus ----------

        private List<Item> PlaylistItems()
        {
            var items = new List<Item>
            {
                new("New Playlist", () => EnterName("New Playlist", DefaultPlaylistName(), name =>
                {
                    NewPlaylist(name);
                    Render();
                }))
            };
            items.AddRange(playlists.Select(p => new Item(
                p.Name,
                () => Open(p.Name, () => PlaylistSongItems(p)),
                Hold: () => PlaylistOptions(p))));
            return items;
        }

        private List<Item> PlaylistSongItems(PlaylistData playlist)
        {
            // Songs whose files can't be found right now are skipped, but stay saved
            var list = playlist.Songs
                .Select(path => songs.FirstOrDefault(s => Same(s.Path, path)))
                .OfType<Song>()
                .ToList();
            if (list.Count == 0) return new() { new("Empty - add from Songs") };
            return list
                .Select((s, i) => new Item($"{s.Title} - {s.Artist}", () => Play(list, i), s,
                    () => SongOptions(s, false, playlist)))
                .ToList();
        }

        // Hold center on a song, or click center while it plays
        private void SongOptions(Song song, bool fromPlayer, PlaylistData? from)
        {
            Open("Song Options", () =>
            {
                var items = new List<Item> { new("Add to Playlist", () => AddToPlaylistPage(song, fromPlayer)) };
                if (from != null)
                {
                    items.Add(new("Remove from Playlist", () =>
                    {
                        RemoveFromPlaylist(from, song);
                        GoBack();
                    }));
                }
                items.Add(new("Delete from Library", () => ConfirmDelete(song, fromPlayer)));
                return items;
            });
        }

        private void AddToPlaylistPage(Song song, bool fromPlayer)
        {
            // Back out of this page and the options page, to where the person started
            void Finish()
            {
                GoBack();
                GoBack();
                if (fromPlayer) ShowPlayer();
            }

            Open("Add to Playlist", () =>
            {
                var items = new List<Item>
                {
                    new("New Playlist...", () => EnterName("New Playlist", DefaultPlaylistName(), name =>
                    {
                        AddToPlaylist(NewPlaylist(name), song);
                        Finish();
                    }))
                };
                items.AddRange(playlists.Select(p => new Item(p.Name, () =>
                {
                    AddToPlaylist(p, song);
                    Finish();
                })));
                return items;
            });
        }

        private void PlaylistOptions(PlaylistData playlist)
        {
            Open(playlist.Name, () => new List<Item>
            {
                new("Rename", () => EnterName("Rename Playlist", playlist.Name, name =>
                {
                    playlist.Name = name;
                    SavePlaylists();
                    GoBack();
                })),
                new("Delete Playlist", () => ConfirmDeletePlaylist(playlist))
            });
        }

        private void ConfirmDeletePlaylist(PlaylistData playlist)
        {
            // Back out of this page and the options page, to the playlist list
            Open("Delete this playlist?", () => new List<Item>
            {
                new("No, keep it", () =>
                {
                    GoBack();
                    GoBack();
                }),
                new("Yes, delete", () =>
                {
                    // The songs themselves are not touched
                    playlists.Remove(playlist);
                    SavePlaylists();
                    GoBack();
                    GoBack();
                })
            });
        }

        // ---------- Changing playlists ----------

        private string DefaultPlaylistName()
        {
            int number = playlists.Count + 1;
            while (playlists.Any(p => Same(p.Name, $"Playlist {number}"))) number++;
            return $"Playlist {number}";
        }

        private PlaylistData NewPlaylist(string name)
        {
            var playlist = new PlaylistData { Name = name };
            playlists.Add(playlist);
            SavePlaylists();
            return playlist;
        }

        private void AddToPlaylist(PlaylistData playlist, Song song)
        {
            if (playlist.Songs.Any(path => Same(path, song.Path))) return;
            playlist.Songs.Add(song.Path);
            SavePlaylists();
        }

        private void RemoveFromPlaylist(PlaylistData playlist, Song song)
        {
            playlist.Songs.RemoveAll(path => Same(path, song.Path));
            SavePlaylists();
        }

        // A song deleted from the library leaves every playlist too
        private void RemoveFromPlaylists(Song song)
        {
            bool changed = false;
            foreach (var playlist in playlists)
                changed |= playlist.Songs.RemoveAll(path => Same(path, song.Path)) > 0;
            if (changed) SavePlaylists();
        }

        // ---------- Typing a name ----------

        // Shows a text box on the iPod's screen. Type with the keyboard, then press Enter or the
        // center button to save. Esc or the Back button cancels.
        private void EnterName(string heading, string initial, Action<string> done)
        {
            NameBox.Text = initial.Length > MaxNameLength ? initial[..MaxNameLength] : initial;
            Push(new Page { Title = heading, Done = done });
        }

        private void CommitName()
        {
            var page = pages[^1];
            if (page.Done == null) return;
            string name = NameBox.Text.Trim();
            if (name.Length == 0) return;

            var done = page.Done;
            GoBack();
            done(name);
        }

        private void NameBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                CommitName();
                e.Handled = true;
            }
            else if (e.Key == Key.Escape)
            {
                GoBack();
                e.Handled = true;
            }
        }
    }
}
