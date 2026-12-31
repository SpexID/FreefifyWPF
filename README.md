# Freefify for Windows

A local music player for Windows with floating lyrics. Play music from your own folder, with synced lyrics, romanization and an adjustable lyrics overlay.

[![Latest Release](https://img.shields.io/github/v/release/SpexID/FreefifyWPF)](https://github.com/SpexID/FreefifyWPF/releases/latest)
![Windows](https://img.shields.io/badge/Windows-10%2F11-blue)
![.NET](https://img.shields.io/badge/.NET-8-purple)

---

## 📥 Download

[**⬇️ Download the latest Freefify.exe**](https://github.com/SpexID/FreefifyWPF/releases/latest/download/Freefify.exe)

Or see all versions on the [Releases page](https://github.com/SpexID/FreefifyWPF/releases).

> ⚠️ For **Windows 10 / 11 (64-bit)**. No .NET installation needed.

---

## ✨ Features

- Play music from a local folder, with search by title and artist
- Floating lyrics overlay on top of other apps, plus an in-app lyric panel
- Adjustable overlay position, size, font size and opacity
- Automatic lyric search and download
- Lyric manager (search manually, paste, save, delete)
- Synced and plain lyrics
- Romanization for Japanese, Korean and Chinese lyrics
- Song queue
- Shuffle, Linear and Loop modes
- Clickable and draggable progress bar
- Dark theme
- Lightweight (about 30–75 MB of RAM and 205 MB of storage)

---

## 📱 Compatibility

| Detail | App |
|---|---|
| **OS** | Windows 10 / 11 (64-bit) |
| **Framework** | .NET 8 (included in the `.exe`) |
| **Audio formats** | MP3, FLAC, M4A, WAV |

---

## ⌨️ Shortcut

| Keys | Action |
|---|---|
| `Ctrl + Alt + L` | Show or hide the lyrics overlay |

---

## 🐛 Notes

- Lyrics are downloaded from LRCLIB, so an internet connection is needed.
- Romanization may not be 100% accurate.
- Please only play music you have the rights to, and use the app responsibly.

---

## 📦 Installation

1. Download `Freefify.exe` from the [Releases page](https://github.com/SpexID/FreefifyWPF/releases/latest)
2. Run the file
3. If SmartScreen appears, click **More info → Run anyway**
4. Click the folder icon and choose your music folder

---

## 🛠️ Build It Yourself

Requires Windows and the .NET 8 SDK or newer.

```powershell
git clone https://github.com/SpexID/FreefifyWPF.git
cd FreefifyWPF
dotnet publish Freefify.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeAllContentForSelfExtract=true -p:DebugType=none -o publish
```
