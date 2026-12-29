# Changelog

## 2.2.0

### Changed

- **No more administrator prompt** to install or update: LightCrosshair now installs for your Windows account, in `%LOCALAPPDATA%\Programs\LightCrosshair`. Updating from 2.1.0 or older asks for it one last time, to remove the copy installed for the whole PC; settings are kept, and you are asked to exit the app first. `/ALLUSERS` still installs for the whole PC.

### Added

- Update notifications for the GitHub downloads: a newer version is announced once and can be installed from the tray menu or Settings (x64 installer). Turn off **Check for updates** to stop the check. The Store version is updated by Microsoft Store.
- [Game compatibility](docs/COMPATIBILITY.md) page, linked from Settings → About.
- A one-time notification per game when Windows reports exclusive fullscreen, suggesting a borderless window.
- Studio hint when an odd diameter, side or stroke cannot sit exactly on the screen center.
- **Adjust crosshair** hotkey (unbound by default): move the crosshair with the arrows, resize it with PgUp/PgDn and change its opacity with Ins/Del while you are in the game. Size and opacity are saved with the design and travel in share codes.
- Per-game crosshair position, set on the Games page or with the Adjust crosshair hotkey.
- **Center on the game window** for windowed games: the crosshair follows the game window.
- A shortcut for each crosshair (Hotkeys page, or **Assign shortcut** in the Library).
- **Crosshairs** submenu in the tray menu, with your favorites.
- **Alternate crosshair**: up to four keys or buttons, for all apps or per game, show another crosshair while held, on/off or until you switch again (aim, lean, weapons). The game still receives them.
- **Hide until you aim**: up to four keys (inventory, map) hide the crosshair until the aim key or the show/hide shortcut.
- Import JPG, BMP, WEBP and SVG images as well as PNG, or drop one or more files onto Studio. Larger raster images are reduced to 512 px.
- 40 image presets from Kenney's CC0 Crosshair Pack, with their own **Images** tag in the Library: 84 presets in total.
- **Glow** for each Studio layer, with its own color and a radius up to 16 px. It is drawn once, not animated, and travels in share codes.
- Command line for Stream Deck and AutoHotkey: `--toggle`, `--show`, `--hide`, `--next`, `--previous`, `--crosshair "Name"`.
- **Paste share code** imports [CS2 and Valorant crosshair codes](docs/GAME_CODES.md) as a draft and lists what differs from the game.
- A [code gallery](docs/gallery/README.md) with the 44 presets, linked from the Library.
- **Motion sickness dots** (Settings, off by default): still points near the screen edges, three per side or one per corner.
- **Follow the mouse cursor** per game (off by default), for games with a free cursor.

### Fixed

- The crosshair is put back on top again shortly after a window switch, for games that raise themselves late.
- Exact centering: even strokes, diameters and sides were one pixel off the middle of screens with an even width and height. **Existing crosshairs can move by one pixel**; if you had compensated with an offset, set it back.
- The version the app reports to its settings window now comes from the program itself.
- The downloads and installer now include the license and third-party notices.

## v2.1.0 — 2026-12-28

### Added

- New Studio shape: **Chevron**, a "^" with adjustable length, thickness and gap; rotate it 180° to invert it.
- 14 more presets, 44 in total: chevrons, diamond and halo dots, stub cross, single arm, corner, side bars, inverted T, half X, X in ring, ring with T and target. New Library tags: Chevron and Unusual.
- Visual color picker: click the color next to any hex field to choose hue, saturation and brightness with the mouse or the keyboard. In Studio the preview follows while you drag, and one Undo reverts the whole drag.
- **Center dot** and **Ring** switches in Studio add or remove those parts in one click, matched to the current design.
- 14 more languages, 20 in total: Tiếng Việt, 繁體中文, Français, Deutsch, עברית, 한국어, Polski, Português (Brasil), Türkçe, العربية, Bahasa Indonesia, فارسی, Magyar and Українська. "Automatic" picks them from the Windows language.
- Right-to-left layout for Arabic, Hebrew and Persian. The crosshair on screen is never mirrored.
- The cleanup dialog and the tray menu are translated too.
- **Zoom**: a key or mouse button, held or pressed on/off, enlarges the screen 1.5x to 4x around the center of the crosshair's monitor. Off and unbound by default. See [Zoom](docs/SETTINGS.md#zoom).
- **Dark Boost**: a key or mouse button lifts dark areas, optionally with a green, amber or cyan picture. It works on top of the display colors in use and returns to them when off. Off and unbound by default. See [Dark Boost](docs/SETTINGS.md#dark-boost).
- Display colors: three starting points (Vivid, Soft, Dark scenes), a reset, and a button to hold to compare with the original, in Settings and Games.
- **Remove LightCrosshair data and exit** in the tray menu (also `--cleanup`) and an explicit choice during uninstall delete saved crosshairs, settings and logs. Uninstall keeps them by default. See [Uninstall](docs/UNINSTALL.md).

### Fixed

- **Vibrance** now changes real color saturation on any GPU. Before, without driver support it was only an extra contrast curve. 0 is grayscale, 50 is neutral and grays stay gray. Saved values keep working but look different, because the extra contrast is gone. See [Display colors](docs/SETTINGS.md#display-colors) for limits and latency.
- Studio: deleting the only layer of a crosshair no longer causes an error.

### Changed

- The license changed from MIT to GPL-3.0-only. Versions released under MIT remain available under those terms.
- Display color restoration is read back from the driver and reported when it cannot be verified.

## v2.0.2 — 2026-12-07

### Fixed

- NVIDIA: Digital Vibrance and the FPS cap are offered only when the driver actually exposes them, checked at startup by a real driver probe instead of assumed from the GPU vendor. While the check runs, or when a feature is unsupported, Games and Settings say why (#44).
- NVIDIA FPS cap: on recent drivers (tested on 616.64) the cap is written through the frame rate limiter the driver lists, so it works again. The isolated NVIDIA helper no longer crashes during the capability check.
- Chocolatey package icon now loads.

### Changed

- Hardened the GitHub CI and package-manager publishing workflows.

## v2.0.1 — 2026-11-18

### Changed

- **Show or hide crosshair** is a plain toggle again (default Alt+X) and accepts any key, mouse button or combination. Hold modes moved to the separate action below.
- **While held** is now **Hide while aiming**: still off until you assign a button (usually right click), with a new **Press to hide / show** mode for games that use toggle aim: one press hides the crosshair, the next brings it back. It also works while sprinting or crouching and resets when you switch windows. The same modes are available per game in Games.
- Picking a mouse button from the ▾ menu assigns the plain button instead of keeping the previous modifiers (Alt+X no longer turns into Alt+Right click).
- The tray menu uses the app's dark design.

### Fixed

- The global show/hide shortcut could not be set to a chord that a game profile uses for its own show/hide shortcut (for example Alt+X), although the two are never active at the same time.
- Hotkey warnings and errors were drawn over the row's controls instead of below them.

## v2.0.0 — 2026-11-17

### Added

- Crosshair Studio with up to eight editable Arms, Dot, Ring, Box or PNG Image layers, fills for rings/boxes, outlines, opacity, rotation and position controls.
- Shared editor/overlay rendering, live in-game preview, undo/redo and layer reordering.
- A local library with 30 original presets, favorites, search and tag filters.
- Direct gallery preset use with a named saved copy, and saved-card selection for the active game or default.
- Monitor model names with an adapter-description fallback, and explicit mouse-button/wheel choices beside keyboard capture.
- `LC2:` vector share codes and `.lcx.json` import/export with embedded images.
- Executable-based game profiles for crosshairs, display colors, visibility bindings and FPS overlay overrides, with local game suggestions.
- Independent While held visibility binding, with per-game inherit/off/own policies and click pass-through.
- A dedicated FPS overlay page and sidebar switch, plus an optional bounded two-second frametime graph (off by default, at most 20 redraws/s).
- Global display colors and live slider previews in Settings and Games; game colors take precedence over globals.
- Show/hide FPS overlay hotkey (Alt+F; left unbound when a migrated 1.9 binding already uses it) and an optional separate frametime graph color.
- Settings → Behavior → When I close the window: keep running in the tray (default) or exit LightCrosshair.
- A v2 data store with atomic saves, automatic backups, corrupt-file recovery and a display-color recovery journal.

### Changed

- Move settings into a separate WPF app; the resident WinForms Core remains running when settings closes.
- Target .NET 10 Desktop Runtime, with x64 and ARM64 ZIP packages and an x64 installer.
- Render the overlay with per-pixel alpha, updating only when its appearance or placement changes.
- Keep keyboard/mouse visibility bindings and modifiers, with capture suspension and visible registration/conflict errors.
- Keep AMD color support, NVIDIA Digital Vibrance and per-app FPS caps, with global and game color settings; preserve disabled saved color values.
- Keep the optional FPS overlay focused on FPS, frametime, 1% low and the optional frametime graph; capture runs only while enabled.
- Provide Studio, Library, Games, Hotkeys, FPS overlay and Settings in English, Italian, Spanish, Simplified Chinese, Russian and Japanese.
- Bound transient rendering allocations so repeated Library sessions reach a stable Core memory footprint.
- Cycle favorites when at least two exist, otherwise all saved crosshairs in Library order; persist the selection into the active game profile or default.
- Decode DXGI/D3D9 present events without requiring registered ETW payload decoders, include MPO presents, track swapchains independently and retry failed capture sessions. Show a localized reason after two seconds without frames and stop native sessions when disabled.
- Launch settings below normal CPU priority with low I/O priority during games/fullscreen foreground windows; queue IPC thumbnails on one below-normal worker and discard obsolete queued work.
- Focus a parked connected settings process instead of closing it or launching a replacement.
- Each binding is one control: a capture field with a ▾ menu of mouse buttons, on every hotkey row and in Games. Game overrides are Use global / Off in this game / Custom and save immediately.
- Read mouse bindings from raw input instead of a low-level mouse hook, and let a hold match while extra modifiers are held (sprint/crouch while aiming).
- Switch display colors in place: slider previews no longer flash the previous colors, the released value stays, saved colors apply immediately while the game runs, and colors are re-applied on every foreground change.
- Draw the frametime graph as a continuous line: present events are flushed every 50 ms instead of arriving in one-second batches.
- Draw every crosshair shape exactly symmetric (even-width arms were one pixel closer on the right/bottom; small dots, rings and antialiased edges were lopsided). Smooth edges now rounds arm ends and outline corners.
- The Library pencil opens that crosshair in Studio; color swatches are high-contrast crosshair colors; the zoomed Studio preview opens centered.
- Show the Studio preview and Library thumbnails pixel for pixel at any window size and screen scale; the settings window always opens normal-size.
- Confirmations and errors use the in-app dialog (keyboard accessible, localized); no Windows message boxes remain.
- Apply and recover AMD gamma through named display contexts, preserving each monitor's original ramp alongside ADL values. Report driver failures inline and keep the recovery journal until restoration succeeds.

### Removed

- Frame Cap Assistant, Detailed FPS mode, diagnostic graphs and frame-pacing analysis.
- RTSS fallback, frame-generation heuristics and G-Sync/FreeSync/color-management status panels.
- Per-profile direct-select hotkeys and the in-process settings window.

### Upgrade notes

- Exit 1.x before launching 2.0. Supported v1 profiles, active working state, preferences, hotkeys and process associations migrate automatically; original v1 files are never modified.
- V1 visibility bindings in Hold mode migrate to While held while Alt+X remains the visibility toggle. Global v1 display colors migrate when no target process was configured.
- An active v1 crosshair switched off migrates to global visibility off, keeping all editable layers visible. Disabled saved display-color values remain available.
- New data lives in `%AppData%\LightCrosshair\v2`; back up the entire folder to keep imported PNG images with the store.
- Pre-existing v1 NVIDIA driver caps are left untouched. Caps explicitly saved through 2.0 are managed on save/delete.
- NVIDIA Digital Vibrance and FPS caps are not yet verified on NVIDIA hardware. See the README for platform and overlay limitations.

## v1.9.0 — 2026-11-11

- Added crosshair visibility bindings for Middle click, Mouse4/XButton1, Mouse5/XButton2, Wheel Up, Wheel Down, and Right click.
- Added Ctrl, Alt, Shift, and Win combinations for keyboard and mouse bindings.
- Added Toggle, Hold to hide, and Hold to show; wheel bindings only support Toggle.
- Added press-to-capture settings, shortcut conflict detection, and profile persistence.
- Preserved existing keyboard settings and profiles through backward-compatible migration.
- Added read-only input hooks on a dedicated thread, lost-release recovery, automatic hook recovery, and shutdown cleanup.

Input is always passed to other applications. No input is injected or modified. Users should check their game's anti-cheat rules.
