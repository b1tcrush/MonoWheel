# 🎵 MonoWheel

**A retro click-wheel music player for Windows.**
Your music, your themes, and **no payments, ever.**

## ✨ Features
- 🔘 **Click wheel:** drag around the ring to scroll
- 🎧 **Your own music:** shows titles, artists, albums and cover art from your files
- 📃 **Playlists:** make your own, name them on the screen, add songs from the options menu
- 🎨 **Themes:** use the built-in looks or make your own
- 🔊 **Click sounds:** soft, and easy to turn off
- 🔔 **Update notice:** tells you when a new version is out (you can turn it off)

## 📥 Install
1. Go to the **Releases** page and download the latest zip.
2. Extract it.
3. Run `MonoWheel.exe` (64-bit Windows).

MonoWheel isn't code signed yet, so Windows may show an "unknown publisher" warning.
Only download it from this project's Releases page.

## 🚀 Getting started
Choose **Add Songs**, pick your music files, then open **Songs** and play.
To make a playlist, open **Playlists > New Playlist**, type a name, then hold the center button on a song and pick **Add to Playlist**.

## 🕹️ Controls
| Control | Press | Hold |
|---|---|---|
| Top | Back | |
| Right | Next song | Fast forward |
| Left | Restart song (previous song in the first 5 seconds) | Rewind |
| Bottom | Play / pause | Stop |
| Center | Select (on Now Playing: song options) | Options for the highlighted song or playlist |
| Ring | Drag to scroll (on Now Playing: volume) | |

Song options: **Add to Playlist**, **Remove from Playlist** and **Delete from Library**.
Deleting removes a song from MonoWheel only. **Your file stays on your PC.**

## 🎨 Custom themes
1. Go to **Settings > Themes > Open Themes Folder**.
2. Copy the `Example` folder and rename it.
3. Edit `theme.json`, and optionally add `wallpaper.png`.
4. To share it, zip the files inside the folder. Others use **Import Theme (.zip)**.

Only share art and fonts you have permission to share.
Press **Ctrl+R** any time to return to the starter theme.

## 🛠️ Build from source
Open `MonoWheel.sln` in Visual Studio 2022 with the **.NET desktop development** workload and press **F5**.

## 🔔 Updates and privacy
MonoWheel asks GitHub whether a newer release exists when it starts. That is the only thing it contacts, and it sends nothing about you or your music.
It never downloads or installs anything by itself. Turn it off in **Settings > Auto Check**, or press **Check Now** any time.

## 🗺️ Coming later
- Shuffle

## 📸 Screenshots

<div align="center">
  <table>
    <tr>
      <td align="center"><img src="screenshots/hazy-blush.png" alt="Hazy Blush theme" width="240"></td>
      <td align="center"><img src="screenshots/silver-cross.png" alt="Silver Cross theme" width="240"></td>
    </tr>
    <tr>
      <td align="center"><b>Hazy Blush</b></td>
      <td align="center"><b>Silver Cross</b></td>
    </tr>
  </table>
</div>

## 📜 License
MonoWheel is open source under the **GNU GPL v3.0** (see `LICENSE`).
You're free to use, change and share it. If you share it or a modified version, you must keep it
under the GPL, provide the source code, keep the copyright notices, and mark your changes.

Copyright (C) 2026 b1tcrush, creator of MonoWheel.

## 🙏 Credits
- Created by b1tcrush
- Song tags are read with [TagLibSharp](https://github.com/mono/taglib-sharp) (LGPL-2.1)

MonoWheel is an independent project and is not affiliated with Apple.
