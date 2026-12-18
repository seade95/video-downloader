# Video Downloader

A friendly, open-source video/music downloader built on top of [yt-dlp](https://github.com/yt-dlp/yt-dlp).

One download engine, four ways to use it:

| Piece | Platform | What it is |
|---|---|---|
| **Desktop app** | Windows | Green-themed C# WinForms GUI (`src/`) |
| **Web UI** | Any device with a browser | Page served on port 8080 by the app or the Node server (`web/`) |
| **Phone / tablet** | Any device on your Wi-Fi | Open `http://<PC-IP>:8080` - download and fetch finished files |
| **Chrome extension** | Chrome / Edge | Standalone downloader: detects media on any page and downloads it (`extension/`) |

![Video Downloader](docs/screenshot.png) |

## Features

- **Quality up to 4K** - Best, 2160p, 1440p, 1080p, 720p, 480p, 360p or MP3 audio only, in MP4 or MKV
- **Smooth playback everywhere** - prefers H.264/AAC (hardware-decoded by every player), automatically falls back one resolution if H.264 is unavailable, and faststart-flags the MP4 for instant seeking
- **No duplicate clutter** - the resolution is part of the filename: the same video at the same quality is skipped, a different quality or MP3 downloads as a new file
- **Batch downloads** - paste many URLs, drop a `.txt` file, or paste Chrome DevTools "Copy as cURL" commands
- **Login-required sites** - cookies are auto-detected from installed browsers (Chrome, Edge, Firefox, Brave, Opera, Vivaldi) and retried browser-by-browser on failure
- **Resilient** - network retries, resumed partial downloads, and an embedded-video fallback for pages without direct media links
- **Extra goodies** - subtitle/thumbnail/metadata embedding, playlist support, speed boost, and a free-text field for any extra yt-dlp arguments

## Requirements

- **yt-dlp** ([download](https://github.com/yt-dlp/yt-dlp/releases)) - required
- **ffmpeg** ([download](https://ffmpeg.org/download.html)) - required for merging high-quality video+audio and MP3
- **Windows 10/11** for the desktop app (.NET Framework 4.x is preinstalled)
- **Node.js 16+** only if you want the web UI server on macOS/Linux/Android(Termux)

## Quick start (Windows desktop app)

```powershell
# put yt-dlp.exe (and optionally a ffmpeg folder) next to the built exe, or install both to PATH
powershell -File src\build.ps1
dist\VideoDownloader.exe
```

The app also starts the web UI on `http://localhost:8080` - click **Web** or open it on your phone via the LAN address shown on the page.

## Web UI on any other device

On macOS / Linux / Android (Termux):

```bash
# make sure yt-dlp is installed and on PATH
node server/server.js
```

Then open `http://localhost:8080` locally, or `http://<lan-ip>:8080` from your phone.
Environment variables: `PORT`, `DOWNLOAD_DIR`, `YTDLP` (path to the yt-dlp binary).

## Chrome extension

1. Open `chrome://extensions`
2. Enable **Developer mode**
3. **Load unpacked** -> select the `extension/` folder

The extension works standalone - no app required: it watches media requests on every page (webRequest), lists detected files in the popup, downloads direct media (mp4, mp3, m4a...) via the browser, and merges HLS (m3u8) playlists - picking the highest-bandwidth variant - into a single file. Encrypted streams and YouTube-style pages still need the desktop app, which the extension uses as an optional fallback when it is running.

Pure logic lives in `extension/engine.js` and is unit-tested: `node extension/engine.test.js`

## Notes

- Downloads land in `Videos\VideoDownloader` (or `Downloads/Videos` when the system drive is nearly full); change the folder in the app.
- The web UI listens on your local network so your phone can reach it. It has no authentication - use it on trusted networks only.
- Unsigned executables may trigger a SmartScreen warning on Windows: *More info -> Run anyway*.

## License

MIT - see [LICENSE](LICENSE).

Third-party tools are not bundled: yt-dlp is Unlicense, ffmpeg is LGPL/GPL depending on the build you install.
