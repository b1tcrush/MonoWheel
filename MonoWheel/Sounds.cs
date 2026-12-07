using System;
using System.Collections.Generic;
using System.IO;
using System.Media;

namespace MonoWheel
{
    // Soft click sounds made with code, plus the Settings menu
    public partial class MainWindow
    {
        private static string SoundChoiceFile => Path.Combine(DataFolder, "sounds.txt");

        private SoundPlayer? tickSound, clickSound;
        private bool soundsOn = true;
        private long lastTick;

        private void LoadSounds()
        {
            try
            {
                if (File.Exists(SoundChoiceFile)) soundsOn = File.ReadAllText(SoundChoiceFile).Trim() != "off";
            }
            catch (Exception)
            {
                // Keep sounds on
            }

            try
            {
                tickSound = MakeSound(1900, 0.012, 0.10);
                clickSound = MakeSound(950, 0.028, 0.16);
            }
            catch (Exception)
            {
                // The player works fine without sounds
                tickSound = clickSound = null;
            }
        }

        // A very short tone that fades out quickly
        private static SoundPlayer MakeSound(double pitch, double seconds, double loudness)
        {
            const int rate = 44100;
            int count = (int)(rate * seconds);
            var stream = new MemoryStream();
            var writer = new BinaryWriter(stream);

            // WAV header: mono, 16-bit
            writer.Write("RIFF"u8);
            writer.Write(36 + count * 2);
            writer.Write("WAVEfmt "u8);
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)1);
            writer.Write(rate);
            writer.Write(rate * 2);
            writer.Write((short)2);
            writer.Write((short)16);
            writer.Write("data"u8);
            writer.Write(count * 2);

            for (int i = 0; i < count; i++)
            {
                double time = (double)i / rate;
                double fadeIn = Math.Min(1, i / 40.0);
                double fadeOut = Math.Exp(-6.0 * i / count);
                double value = Math.Sin(2 * Math.PI * pitch * time) * fadeIn * fadeOut * loudness;
                writer.Write((short)(value * short.MaxValue));
            }

            writer.Flush();
            stream.Position = 0;
            var sound = new SoundPlayer(stream);
            sound.Load();
            return sound;
        }

        private void PlayTick()
        {
            // Fast scrolling shouldn't turn into a buzz
            if (!soundsOn || Environment.TickCount64 - lastTick < 35) return;
            lastTick = Environment.TickCount64;
            tickSound?.Play();
        }

        private void PlayClick()
        {
            if (soundsOn) clickSound?.Play();
        }

        private List<Item> BaseSettingsItems() => new()
        {
            new(soundsOn ? "Click Sounds: On" : "Click Sounds: Off", ToggleSounds),
            new("Themes", () => Open("Themes", ThemeItems))
        };

        private void ToggleSounds()
        {
            soundsOn = !soundsOn;
            try
            {
                Directory.CreateDirectory(DataFolder);
                File.WriteAllText(SoundChoiceFile, soundsOn ? "on" : "off");
            }
            catch (Exception)
            {
                // The choice still applies until the app closes
            }
            RememberSelection();
            Render();
        }
    }
}
