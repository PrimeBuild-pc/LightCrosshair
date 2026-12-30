<div align="center">

<img src="docs/images/icon.png" alt="LightCrosshair icon" width="128" height="128">

<h1>LightCrosshair</h1>

<p><strong>A lightweight crosshair overlay for Windows</strong><br>
Layered crosshair editor · per-game profiles · about 15 MB of memory and no measurable CPU while you play</p>

  <p>
    <a href="https://github.com/PrimeBuild-pc/LightCrosshair/releases/latest/download/LightCrosshair-Installer.exe"><img src="docs/images/download.svg" alt="Download LightCrosshair for Windows (latest installer)" width="300" height="60"></a><br>
    <sub><a href="https://github.com/PrimeBuild-pc/LightCrosshair/releases/latest">Portable builds (x64, ARM64), release notes and SHA-256 checksums</a></sub>
  </p>
<p>
  <a href="https://github.com/PrimeBuild-pc/LightCrosshair/releases/latest"><img alt="Latest release" src="https://img.shields.io/github/v/release/PrimeBuild-pc/LightCrosshair?label=release&style=flat-square&labelColor=0e0f11&color=1d2024"></a>
  <a href="https://github.com/PrimeBuild-pc/LightCrosshair/releases"><img alt="Total downloads" src="https://img.shields.io/github/downloads/PrimeBuild-pc/LightCrosshair/total?label=downloads&style=flat-square&labelColor=0e0f11&color=1d2024"></a>
  <a href="https://github.com/PrimeBuild-pc/LightCrosshair/actions/workflows/build-and-test.yml"><img alt="Build status" src="https://img.shields.io/github/actions/workflow/status/PrimeBuild-pc/LightCrosshair/build-and-test.yml?branch=main&label=build&logo=githubactions&style=flat-square&labelColor=0e0f11&logoColor=3ddc97"></a>
  <a href="LICENSE.md"><img alt="License" src="https://img.shields.io/github/license/PrimeBuild-pc/LightCrosshair?style=flat-square&labelColor=0e0f11&color=1d2024"></a>
  <a href="https://github.com/PrimeBuild-pc/LightCrosshair/stargazers"><img alt="GitHub stars" src="https://img.shields.io/github/stars/PrimeBuild-pc/LightCrosshair?logo=github&style=flat-square&labelColor=0e0f11&color=1d2024&logoColor=3ddc97"></a>
  <a href="https://discord.gg/FCKQz3yXA4"><img alt="Join the Prime Build Discord" src="https://img.shields.io/badge/dynamic/json?url=https%3A%2F%2Fdiscord.com%2Fapi%2Fv10%2Finvites%2FFCKQz3yXA4%3Fwith_counts%3Dtrue&amp;query=%24.approximate_presence_count&amp;suffix=%20online&amp;label=Discord&amp;logo=discord&amp;style=flat-square&amp;labelColor=0e0f11&amp;color=1d2024&amp;logoColor=3ddc97"></a>
</p>

<p>
  <img alt=".NET 10" src="https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&style=flat-square&labelColor=0e0f11&color=1d2024&logoColor=3ddc97">
  <img alt="C# 14" src="https://img.shields.io/badge/C%23-14-239120?style=flat-square&labelColor=0e0f11&color=1d2024">
  <img alt="WPF settings app" src="https://img.shields.io/badge/UI-WPF%20%C2%B7%20MVVM-5C2D91?style=flat-square&labelColor=0e0f11&color=1d2024">
  <img alt="WinForms overlay" src="https://img.shields.io/badge/overlay-WinForms%20%C2%B7%20GDI%2B-0078D4?style=flat-square&labelColor=0e0f11&color=1d2024">
  <img alt="Windows 10 and 11" src="https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4?style=flat-square&labelColor=0e0f11&color=1d2024">
  <img alt="x64 and ARM64" src="https://img.shields.io/badge/arch-x64%20%7C%20ARM64-555?style=flat-square&labelColor=0e0f11&color=1d2024">
  <img alt="20 languages" src="https://img.shields.io/badge/languages-20-555?style=flat-square&labelColor=0e0f11&color=1d2024">
</p>

<p>
  <a href="https://apps.microsoft.com/detail/9MZ2872MWBJL?mode=direct"><img alt="Get it from Microsoft" src="https://get.microsoft.com/images/en-us%20light.svg" width="220"></a>
</p>

<p>
  <a href="https://github.com/PrimeBuild-pc/LightCrosshair/releases/latest"><img alt="Download on GitHub Releases" src="https://img.shields.io/badge/GitHub-Releases-181717?logo=github&style=flat-square&labelColor=0e0f11&color=1d2024&logoColor=3ddc97"></a>
  <a href="https://github.com/microsoft/winget-pkgs/tree/master/manifests/p/PrimeBuild/LightCrosshair"><img alt="WinGet" src="https://img.shields.io/winget/v/PrimeBuild.LightCrosshair?label=winget&style=flat-square&labelColor=0e0f11&color=1d2024"></a>
  <a href="https://community.chocolatey.org/packages/lightcrosshair"><img alt="Chocolatey version" src="https://img.shields.io/chocolatey/v/lightcrosshair?logo=chocolatey&label=chocolatey&style=flat-square&labelColor=0e0f11&color=1d2024&logoColor=3ddc97"></a>
  <a href="https://community.chocolatey.org/packages/lightcrosshair"><img alt="Chocolatey downloads" src="https://img.shields.io/chocolatey/dt/lightcrosshair?logo=chocolatey&label=choco%20downloads&style=flat-square&labelColor=0e0f11&color=1d2024&logoColor=3ddc97"></a>
</p>

<p>
  <a href="https://github.com/PrimeBuild-pc/LightCrosshair/releases/latest"><b>Download</b></a> ·
  <a href="#features">Features</a> ·
  <a href="#performance">Performance</a> ·
  <a href="docs/SETTINGS.md">Settings guide</a> ·
  <a href="docs/HOW-IT-WORKS.md">How it works</a> ·
  <a href="CHANGELOG.md">Changelog</a>
</p>

</div>

---

LightCrosshair draws a custom crosshair on top of your games. You design it in a layered editor, keep your designs in a local library and assign a different crosshair to each game; the right one appears automatically when that game is in the foreground.

The overlay runs in a tiny resident process that is separate from the settings window. With settings closed it uses about 15 MB of memory, no measurable CPU and redraws nothing while the crosshair is static. Your data stays on your PC: no account, no telemetry, no game injection. Outside the Microsoft Store version, the only automatic connection is an update check on GitHub, which you can turn off.

## Screenshots

| Studio | Library | Games |
|---|---|---|
| <a href="docs/images/ui-studio.png"><img src="docs/images/ui-studio.png" width="250" alt="Studio: layered crosshair editing and preview"></a> | <a href="docs/images/ui-library.png"><img src="docs/images/ui-library.png" width="250" alt="Library: saved crosshairs and presets"></a> | <a href="docs/images/ui-games.png"><img src="docs/images/ui-games.png" width="250" alt="Games: executable-based profile settings"></a> |

| Hotkeys | FPS overlay | Settings |
|---|---|---|
| <a href="docs/images/ui-hotkeys.png"><img src="docs/images/ui-hotkeys.png" width="250" alt="Hotkeys: show/hide and hide-while-aiming bindings"></a> | <a href="docs/images/ui-fps.png"><img src="docs/images/ui-fps.png" width="250" alt="FPS overlay: numbers and optional frametime graph"></a> | <a href="docs/images/ui-settings.png"><img src="docs/images/ui-settings.png" width="250" alt="Settings: display, behavior and global display colors"></a> |

## Features

### Crosshair Studio

- Up to eight layers: arms, dots, rings, boxes, corner brackets, chevrons and images (PNG, JPG, BMP, WEBP or SVG, also dropped onto Studio), each with position, rotation, opacity, outline and optional glow. Rings and boxes can have a separate fill.
- One renderer for the overlay, the editor and the Library thumbnails, so what you see while editing is exactly what appears in game, pixel for pixel, at any window size and screen scale. Every shape is drawn symmetric around its center.
- One-click center dot and ring, and a visual color picker next to the hex field.
- Live in-game preview, undo/redo and layer reordering.

### Library and sharing

- 84 presets to start from: 44 drawn shapes and 40 CC0 images by Kenney. Pick one, name your copy and use it right away.
- Favorites, search and tag filters. Next/previous hotkeys cycle through your favorites, or through all saved crosshairs when you have fewer than two favorites.
- `LC2:` share codes for vector designs and `.lcx.json` import/export with embedded images.
- Import [CS2 and Valorant crosshair codes](docs/GAME_CODES.md), and browse the [code gallery](docs/gallery/README.md).

### Game profiles

- A crosshair, display colors, FPS overlay and shortcut overrides for each game, switched automatically when the game is in the foreground.
- Its own crosshair position, centering on the game window for windowed games, or following the mouse cursor in games with a free cursor.
- Optional suggestions when a recognized game starts.

### In game

- **Adjust crosshair**: move, resize and fade the crosshair from the keyboard without leaving the game.
- **Alternate crosshair** on up to four keys or buttons, and a shortcut for any saved crosshair.
- **Hide until you aim** for inventory or map keys, and favorites in the tray menu.

### Hide while aiming

- Hide the crosshair while you hold the aim button (usually right click), or press once to hide and again to show for games with toggle aim. Works while sprinting or crouching.
- Mouse buttons are read from raw input, the same stream games use, and every click still reaches the game. Each game can use the global setting, turn it off or use its own button.

### Display colors

- Global and per-game gamma, contrast, brightness and vibrance, previewed live while you drag and applied immediately when saved, even with the game running.
- Optional Zoom and Dark Boost on a key or mouse button you choose, off by default. Some games' rules forbid them: check first.
- Original values are restored on exit and recovered after a crash. AMD color support; NVIDIA Digital Vibrance and per-app driver FPS caps on supported hardware.

### FPS overlay

- FPS, frametime, 1% low and an optional smooth frametime graph, toggled from the sidebar or with Alt+F.
- Capture runs only while the overlay is enabled; the graph redraws at most 20 times per second.

### And also

- Monitor selection by model name, position offsets, startup with Windows and automatic backups.
- Optional motion sickness dots near the screen edges, off by default.
- Update notifications for the GitHub downloads, with one-click update for the x64 installer.
- [Command line](docs/SETTINGS.md#command-line) for Stream Deck and AutoHotkey.
- English, Tiếng Việt, 繁體中文, 简体中文, Русский, Français, Deutsch, עברית, 한국어, Español, 日本語, Polski, Português (Brasil), Türkçe, العربية, Bahasa Indonesia, Italiano, فارسی, Magyar and Українська (right-to-left layout for Arabic, Hebrew and Persian).

## Installation

Get it from the [Microsoft Store](https://apps.microsoft.com/detail/9MZ2872MWBJL) (includes the .NET runtime, updates automatically), download the installer or the portable ZIP from the [latest release](https://github.com/PrimeBuild-pc/LightCrosshair/releases/latest), or use a package manager:

```powershell
winget install --id PrimeBuild.LightCrosshair --exact
choco install lightcrosshair
```

The installer puts LightCrosshair in your Windows account and does not ask for administrator rights (`/ALLUSERS` installs for the whole PC). Updating from 2.1.0 or older asks once, to remove the old copy.

LightCrosshair requires the [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) for your architecture (x64 or ARM64) and runs on Windows 11 or any [Windows version supported by .NET 10](https://learn.microsoft.com/en-us/dotnet/core/install/windows#supported-versions). Package-manager versions can lag behind the GitHub release while they are reviewed.

See [Uninstall and remove saved data](docs/UNINSTALL.md) for the tray cleanup option and the data each installation format leaves behind.

Start `LightCrosshair.exe`, then open settings from the tray icon or with Alt+L. With the portable ZIP, keep `LightCrosshair.exe` and `LightCrosshair.UI.exe` in the same folder. Closing the settings window keeps the crosshair running in the tray; **Exit LightCrosshair** in Settings stops everything and restores display colors.

Coming from 1.x? Your crosshairs, preferences, hotkeys and game associations are imported automatically on the first start, and the old files are left untouched. See the [settings and recovery guide](docs/SETTINGS.md) for details.

## Default hotkeys

| Binding | Action |
|---|---|
| Alt+X | Show or hide the crosshair |
| Alt+C | Next crosshair (favorites when at least two exist) |
| Alt+V | Previous crosshair (favorites when at least two exist) |
| Alt+L | Open or close settings |
| Alt+F | Show or hide the FPS overlay |
| *not set* | Hide while aiming: hold to hide, press to hide / show, or hold to show |

Every binding can be changed or cleared on the Hotkeys page: click the field and press a key, a mouse button or a combination, or pick a mouse button from its ▾ menu. Conflicts and registration failures are shown right there.

## Performance

LightCrosshair runs as two processes: a small resident Core that draws the overlay, and a settings app that only runs while you use it.

| Release package, Ryzen 7 5800X3D, Windows 11 | Result |
|---|---|
| Resident Core, private memory at idle | **15.4 MB** (1.9: 21.1 MB) |
| Resident Core, CPU at idle (60 × 1 s samples) | **0.00 %** of one core, below sampling resolution (1.9: 0.57 %) |
| Overlay redraws while the crosshair is static | **0** per second |
| Repeating timers with the FPS overlay off | **0** |
| Settings window closed (parked, then exits after 5 minutes) | about **5 MB** working set |
| Reopening the parked settings window | **16–29 ms** to the first frame |
| Settings window cold start | about **0.5 s** |
| Rendering a heavy four-layer crosshair | **3.5 ms** median |
| FPS overlay | runs only while enabled; the frametime graph redraws at most 20 times per second |
| Download (2.2.0, x64) | **7.6 MB** ZIP, **7.2 MB** installer |

![Idle private memory and CPU comparison between 1.9 and 2.0](docs/perf/idle-v19-vs-v20.svg)

Idle values are means of 60 one-second samples after a 10-second warmup, with a static crosshair, FPS off and settings closed, on the machine and Release builds shown in the chart.

![Core private memory over 50 Library sessions, before and after the allocation-budget fix](docs/perf/library-soak.svg)

The Library soak test opens and closes the real settings app 50 times, scrolls through the Library and waits for all 31 thumbnails each time, then samples the continuously running Core after the settings app exits.

The [cold and parked UI test](docs/perf/final-ui-open.csv) records one cold launch and 20 reopens during a hardware DX12 borderless probe; warm first frames range from 16.0 to 28.9 ms on this machine.

Charts and the table use decimal MB and CPU as a percentage of one logical core; a sampled zero is below measurement resolution. The shaded growth target applies after five sessions. The idle chart and the first four rows of the table come from the 2.0.0 release package; the other rows come from the final test rounds. [CSV data, build identities and methods](docs/perf/README.md) include the separate [20-session UI open/close run](docs/perf/ui-cycles.csv).

## Limitations and safety

- Use windowed or borderless mode. Exclusive fullscreen can hide desktop overlays. See [Game compatibility](docs/COMPATIBILITY.md).
- LightCrosshair does not inject into games, read game memory, capture the screen or install a kernel driver. Still, check the rules of each game and anti-cheat system: this does not guarantee that overlays are allowed. [How it works](docs/HOW-IT-WORKS.md) lists what the app changes, reads and connects to.
- NVIDIA Digital Vibrance and per-app FPS caps are **not yet verified on NVIDIA hardware**.
- Display-color support depends on the driver and display mode, and colors apply to the whole display. Failures are reported in the app and logged.
- The FPS overlay reads ETW present events and is not a frame-generation detector. When no frames arrive for two seconds it shows “–” with the reason; permissions or the game's presentation path can prevent capture.
- Recording detection looks for recorder processes, so the crosshair can be hidden while a recorder is open but not recording.

## Documentation

[Settings guide](docs/SETTINGS.md) · [How it works](docs/HOW-IT-WORKS.md) · [Game codes](docs/GAME_CODES.md) · [Changelog](CHANGELOG.md) · [Performance data](docs/perf/README.md) · [Third-party notices](docs/THIRD_PARTY_NOTICES.md)

To build from source, install the .NET 10 SDK and run `dotnet build -c Release` and `dotnet test -c Release`; `pwsh scripts/build-release.ps1` produces the x64 and ARM64 packages.

## Support

If LightCrosshair is useful to you, consider supporting the project.

<p>
  <a href="https://ko-fi.com/primebuild"><img alt="Support on Ko-fi" src="https://img.shields.io/badge/Support-Ko--fi-FF5E5B?logo=ko-fi&style=flat-square&labelColor=0e0f11&color=1d2024&logoColor=3ddc97"></a>
  <a href="https://paypal.me/PrimeBuildOfficial?country.x=IT&locale.x=it_IT"><img alt="Support with PayPal" src="https://img.shields.io/badge/Support-PayPal-0070BA?logo=paypal&style=flat-square&labelColor=0e0f11&color=1d2024&logoColor=3ddc97"></a>
  <a href="https://github.com/PrimeBuild-pc/LightCrosshair/issues/new"><img alt="Report a bug" src="https://img.shields.io/badge/Report-Bug-D73A4A?logo=github&style=flat-square&labelColor=0e0f11&color=1d2024&logoColor=3ddc97"></a>
  <a href="https://github.com/PrimeBuild-pc/LightCrosshair/issues/new"><img alt="Request a feature" src="https://img.shields.io/badge/Request-Feature-0075CA?logo=github&style=flat-square&labelColor=0e0f11&color=1d2024&logoColor=3ddc97"></a>
</p>

## License

Copyright (C) 2024-2026 PrimeBuild. Licensed under the [GNU General Public License v3.0](LICENSE.md) (GPL-3.0-only), provided without warranty. Versions released under the MIT License remain available under those terms. See [third-party notices](docs/THIRD_PARTY_NOTICES.md) for included components.

Names and logos are not covered by the license: see the [trademark policy](docs/legal/TRADEMARK.md).
