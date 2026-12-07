using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace MonoWheel
{
    // Update checking: asks GitHub whether a newer release exists. Nothing is downloaded or
    // installed, and nothing about you or your music is sent.
    public partial class MainWindow
    {
        private const string LatestReleaseApi = "https://api.github.com/repos/b1tcrush/MonoWheel/releases/latest";
        private const string ReleasesPage = "https://github.com/b1tcrush/MonoWheel/releases/latest";

        private static string UpdateChoiceFile => Path.Combine(DataFolder, "updates.txt");

        private static readonly HttpClient web = CreateClient();

        private bool updatesOn = true;
        private bool checking;
        private string? updateTag;          // set when a newer release exists
        private string updateStatus = "";   // shown under Check Now

        private static HttpClient CreateClient()
        {
            var client = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("MonoWheel");
            client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
            return client;
        }

        private static Version CurrentVersion()
        {
            var version = typeof(MainWindow).Assembly.GetName().Version ?? new Version(1, 0, 0);
            return Simple(version);
        }

        // 1.1 and 1.1.0.0 should count as the same version
        private static Version Simple(Version v) => new(v.Major, v.Minor, Math.Max(v.Build, 0));

        private void StartUpdateCheck()
        {
            try
            {
                if (File.Exists(UpdateChoiceFile)) updatesOn = File.ReadAllText(UpdateChoiceFile).Trim() != "off";
            }
            catch (Exception)
            {
                // Keep checking on
            }
            if (updatesOn) _ = CheckForUpdates(false);
        }

        // manual = the person asked, so say what happened; otherwise stay quiet unless there's news
        private async Task CheckForUpdates(bool manual)
        {
            if (checking) return;
            checking = true;
            updateStatus = manual ? "Checking..." : "";
            RefreshSettings();

            try
            {
                using var response = await web.GetAsync(LatestReleaseApi);
                response.EnsureSuccessStatusCode();
                using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
                string tag = json.RootElement.GetProperty("tag_name").GetString() ?? "";

                if (Version.TryParse(tag.TrimStart('v', 'V'), out var latest) && Simple(latest) > CurrentVersion())
                {
                    updateTag = tag;
                    updateStatus = "";
                }
                else
                {
                    updateTag = null;
                    updateStatus = manual ? "You're up to date" : "";
                }
            }
            catch (Exception)
            {
                // Offline, rate limited, or GitHub is down: the app works the same
                updateStatus = manual ? "Couldn't check right now" : "";
            }
            finally
            {
                checking = false;
                RefreshSettings();
            }
        }

        // Redraws Settings if it's on screen, so news shows up without leaving the page
        private void RefreshSettings()
        {
            if (showingPlayer || pages.Count == 0 || pages[^1].Title != "Settings") return;
            RememberSelection();
            Render();
        }

        private List<Item> SettingsItems()
        {
            var items = new List<Item>();
            if (updateTag != null) items.Add(new($"Update available: {updateTag}", OpenReleasesPage));

            items.AddRange(BaseSettingsItems());
            items.Add(new(updatesOn ? "Auto Check: On" : "Auto Check: Off", ToggleUpdates));
            items.Add(new("Check Now", () => _ = CheckForUpdates(true)));
            if (updateStatus != "") items.Add(new(updateStatus));
            items.Add(new($"MonoWheel v{CurrentVersion()}"));
            return items;
        }

        private void ToggleUpdates()
        {
            updatesOn = !updatesOn;
            try
            {
                Directory.CreateDirectory(DataFolder);
                File.WriteAllText(UpdateChoiceFile, updatesOn ? "on" : "off");
            }
            catch (Exception)
            {
                // The choice still applies until the app closes
            }
            RememberSelection();
            Render();
        }

        // Opens the releases page in the browser; the person downloads the new version themselves
        private void OpenReleasesPage()
        {
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(ReleasesPage)
                {
                    UseShellExecute = true
                });
            }
            catch (Exception)
            {
                // No browser available
            }
        }
    }
}
