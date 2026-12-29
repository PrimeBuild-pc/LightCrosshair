# Settings guide — LightCrosshair 2.0

Open settings from the tray or with Alt+L. By default closing this window leaves the Core and overlay running (Settings → Behavior → **When I close the window** can make it exit everything). **Exit LightCrosshair** on the Settings page stops both processes and restores display colors. Confirmations and errors appear inside the window; Tab moves between their buttons, Enter chooses, Esc cancels.

## Visibility and saving

**Show crosshair** in the sidebar is the global visibility switch. Layer visibility is independent: a design with every layer hidden draws nothing even when the global switch is on. Hold bindings and configured-game rules can also affect whether the overlay is shown.

Studio and game-profile edits have explicit **Save** actions. Settings and global hotkey changes save automatically; errors are shown in the UI. Using a saved crosshair or cycling saves the selection into the active configured game profile. With no configured game active, it replaces the default crosshair.

## Studio

Choose a design name, edit its layers and use **Save** or **Save as new**. Undo/redo is available through the buttons and Ctrl+Z/Ctrl+Y. Leaving Studio with unsaved edits offers Save, Discard or Cancel.

The layer list supports adding, selecting, hiding, duplicating, deleting and reordering up to eight layers. Drag a layer, use the move buttons, or press Ctrl+Up/Ctrl+Down while the list is focused. Draw order matters when layers overlap.

**Center dot** and **Ring** above the list add or remove those parts in one click. They are ordinary layers: a new one takes the color of the selected layer and a size that fits the arms, and can then be edited like any other. Turning a switch off removes every visible layer of that kind at the center; Undo brings them back.

### Layer controls

| Control | Effect |
|---|---|
| Kind | Arms, Dot, Ring, Box, Chevron (a "^" pointing up) or PNG Image |
| Length / diameter | Size in physical pixels, 1–256; arm length for Arms, leg extent for Chevron, diameter/side for other vector shapes |
| Thickness | Stroke width for Arms, Ring, Box and Chevron, 1–64 px |
| Gap | Empty center for Arms; distance of the Chevron tip below the center; open sections of a Box create corner brackets, 0–128 px |
| Arms | Enable Top, Right, Bottom and Left independently; rotation can produce an X |
| Color | Vector fill/stroke color in hexadecimal RGB; images retain their PNG colors. Click the color square to pick hue, saturation and brightness visually; Esc closes the picker. The 12 swatches are high-contrast crosshair colors (neon green, neon yellow, cyan, fuchsia, red, electric blue, chartreuse, hot pink, neon orange, electric purple, white, black) |
| Fill | Optional independent interior color for Ring and Box |
| Opacity | Whole layer opacity, 0–100%, including its outline and fill |
| Offset X / Y | Layer position relative to the crosshair center; editor range −128 to +128 px |
| Rotation | Layer rotation; editor range −180° to +180°. 180° turns a Chevron upside down |
| Outline | Enable an outline, choose its color and thickness, 1–8 px |
| Image scale / Import image | Scale an image from 0.1× to 4×, or choose its source file |
| Glow | A soft halo around the layer: radius 0–16 px (0 = off) and its own color, the layer color until you pick one. Drawn once, not animated; it follows the layer opacity |
| Smooth edges | Rounds and antialiases arm ends and outline corners, and antialiases rings, dots and rotated shapes. Off: crisp, square integer-pixel geometry |

The controls shown depend on the selected kind. Every shape is drawn symmetric around its center: an odd width or size centers on the center pixel, an even one on the corner between the four center pixels, and arms keep the same gap on every side. Imported designs are validated by Core; the table describes the editor's controls.

On a screen with an even width and height, "center" is the middle of the screen itself, so an odd stroke, diameter or side ends up half a pixel to the right and down. Studio shows **Use an even value to center exactly on screen** under the value concerned.

### Preview

Zoom at Fit, 1×, 2× or 4× (one crosshair pixel is exactly 1, 2 or 4 screen pixels at any window size and screen scale; a zoom larger than the preview opens centered on the crosshair) and choose dark, mid, light, checkerboard or a custom background. Background and zoom are preview aids; they do not change the in-game background or crosshair size. Preview uses the same renderer as the overlay.

**Live in game** sends the current editable design to the overlay, temporarily overriding global visibility. It does not save the design. Turning it off, disconnecting settings or leaving it without an update for ten minutes ends the temporary preview. Use Save to retain edits.

### Images

**Import image** takes PNG, JPG, BMP, WEBP and SVG files; you can also drop one or more files onto Studio, and each becomes an image layer. The app stores a PNG copy and never edits the original.

- A PNG within 2 MiB and 512 pixels on either side is copied as it is. Larger raster images are reduced to 512 pixels on the longest side.
- SVG is turned into a PNG 128 pixels on its longest side; files it links to are not loaded.
- JPG and BMP have no transparency, so their background is part of the crosshair. Use PNG or SVG for a transparent one.
- WEBP needs the Windows WebP codec (Microsoft's *WebP Image Extensions*). The app says so when it is missing.
- Animated images are not supported; GIF is not accepted.

## Library and sharing

Card thumbnails show each crosshair at its real in-game size, pixel for pixel (very large designs are reduced to fit). **My crosshairs** contains saved designs; **Presets** is a gallery of 84 bundled designs: 44 drawn shapes, which you can edit layer by layer, and 40 images from Kenney's CC0 Crosshair Pack (tag **Images**), which you can scale, rotate and fade but not recolor, and which have no share code. Search by name and use tag filters to narrow the lists. Click a preset to **Use** it: accept or change the suggested name and press Enter to save and activate your copy; Esc cancels. The bundled original stays unchanged. If a copy of that preset already exists, you can reuse it.

Click a saved crosshair to use it in the current context; cards show **In use · game name** and **Default** assignments. **Set as default for all apps** deliberately changes the default even while a game is active. The pencil, Edit in the menu, or a double-click opens that crosshair in Studio (asking first if Studio has unsaved changes). The saved-card menu offers Use, Set as default for all apps, Edit, Duplicate, Favorite, Export and Delete. A crosshair used as the default or assigned to a game cannot be deleted until its assignments are changed.

Next/previous hotkeys cycle favorites only when at least two exist. With zero or one favorite, they cycle all saved crosshairs. The order matches Library (most recently updated first); gallery presets are included only after a copy is saved. Cycling persists into the active enabled game profile or, outside a configured game, the default. Leaving a game restores the default selection without losing that game's saved choice.

- Copy/paste an `LC2:` share code for a vector design. Image layers cannot be included in share codes.
- **Paste share code** also imports [CS2 and Valorant crosshair codes](GAME_CODES.md) as an unsaved draft.
- **Code gallery** opens the [gallery of share codes](gallery/README.md) in your browser.
- Export `.lcx.json` files to include PNG images with the selected designs; import them from Library.
- Imported or duplicated designs get new identifiers. Import does not replace the original designs.

## Games

Use **Add game** to choose a running windowed process or browse to an `.exe`. A profile matches the executable file name, not a particular window title or full path. One profile is allowed per executable name.

Select a profile to edit its name, colors and other options, then **Save profile**. The crosshair choice and the two binding overrides save immediately. The list's enable switch controls whether its foreground overrides are used. Deleting a profile removes its game association, leaving its saved crosshair in Library.

| Control | Behavior |
|---|---|
| Crosshair | Saved design to use while the configured executable is in the foreground |
| Visibility shortcut | **Use global** (the global shortcut is shown below), **Off in this game**, or **Custom**: one binding field; it toggles the crosshair. Saves immediately |
| Hide while aiming | **Use global**, **Off in this game**, or **Custom**: one binding field plus Hold to hide / Press to hide / show / Hold to show. Saves immediately |
| FPS overlay | Follow the global setting, force On or force Off |
| Use display colors | Apply saved values while this game is active; switching off retains the values |
| Gamma / Contrast / Brightness | Display adjustments, 50–150; 100 is neutral |
| Vibrance | Color saturation, 0–100; 0 is grayscale on the Windows path, 50 is neutral. See [Display colors](#display-colors) |
| NVIDIA Digital Vibrance | Optional driver adjustment, 0–100, when supported |
| NVIDIA FPS cap | Optional per-app driver cap; slider range 30–480 FPS |
| Use the global position | On by default. Off: this game gets its own Offset X / Y |
| Center on the game window | For windowed and borderless games: the offset is measured from the center of the game window's client area, not from the monitor, and the crosshair follows the window when it moves or is resized, also onto another monitor. Hidden or minimized windows fall back to the monitor |
| Follow the mouse cursor | The crosshair moves with the cursor while this game is in front; the offset is measured from the cursor, and Center on the game window does not move it. It moves at most once per monitor refresh. Shooters lock the cursor to the center, so they don't need it. Adjust mode works around the screen center |

Display colors affect the display, not just the crosshair. Leaving a game restores default crosshair rules and global display colors when enabled, otherwise the original display colors; working in LightCrosshair settings preserves the current game context. Driver-specific controls depend on the available hardware and display mode. NVIDIA features are **not yet verified on NVIDIA hardware**.

AMD uses driver brightness and contrast, driver saturation when every display supports it, and a per-display GDI gamma ramp. Gamma 100 preserves the existing calibration. Unsupported driver requests are reported inline and logged with the vendor's reason. Success clears an apply error; a failed restoration keeps its recovery journal for retry. NVIDIA features remain hardware-dependent.

Moving a color slider previews the value live, without flashing the old colors in between. Preview requests are limited to 20 per second and always send the final value. In Games the released value stays on screen until you **Save profile**, pick another profile, leave the page, close the window or disconnect; Save then applies the saved colors at once in the current context (the game, if it is the last foreground app), no game restart needed. Settings saves automatically on release. Colors are re-applied whenever the foreground app changes, so a game that resets the display on focus gets them back.

A driver cap is written when the profile is saved and persists in the driver's application profile. Turning off the profile's foreground enable switch does not clear that cap: switch off the cap and Save, or delete the managed profile, to remove it. Old driver caps that were never managed by 2.0 are left untouched.

If Windows reports that a known or configured game runs in Direct3D exclusive fullscreen, a notification suggests a borderless window. It appears once per game, after you leave it. See [Game compatibility](COMPATIBILITY.md).

Known-game suggestions offer **Create**, **Not now** and **Never for this game**. Not now suppresses the current suggestion; Never persists the dismissal. No game list or process information is uploaded.

## Hotkeys

| Default | Action |
|---|---|
| Alt+X | Toggle crosshair visibility |
| Alt+C | Next favorite when at least two exist; otherwise next saved crosshair |
| Alt+V | Previous favorite when at least two exist; otherwise previous saved crosshair |
| Alt+L | Open or close settings |
| Alt+F | Show or hide the FPS overlay (same setting as the sidebar switch; a game's FPS override still wins) |
| Not set | [Zoom](#zoom) |
| Not set | [Dark Boost](#dark-boost) |
| Not set | [Adjust crosshair](#adjust-crosshair) |

Every binding is one field. Click it and press a key, a key with Alt/Ctrl/Shift/Win, or a mouse button (Middle, Right, Mouse4, Mouse5, wheel); Esc cancels. Or open the field's ▾ menu (Alt+Down) and pick a mouse button; the current modifiers stay. **Clear** removes a binding.

**Hide while aiming** is a separate action, off (unbound) initially, with Hold to hide / Press to hide / show / Hold to show modes. For example, select Right click and Hold to hide to hide while aiming; if your game uses toggle aim, choose Press to hide / show: one press hides the crosshair, the next brings it back. Aiming also works while other modifiers are held (sprinting with Shift, crouching with Ctrl); other toggles need their exact chord. **Show or hide crosshair** is always a toggle. Mouse buttons are read from raw input, the same stream games read, so a game's own raw-input mode does not hide them. The visibility toggle keeps Alt+X. A game can inherit, disable or replace the global hold binding. **Zoom** and **Dark Boost** can be on while held (default) or switched on and off with a press; they accept the same keys and mouse buttons, not the wheel, and also work while other modifiers are held. Losing focus or switching windows turns both off. Other actions and all wheel bindings use Toggle. Releasing a hold, losing focus, switching windows or starting binding capture restores the underlying visibility state; the temporary hold is never saved. Core actions are paused during binding capture and resume when it ends. Input still reaches other applications; a bound mouse button keeps its normal game behavior.

Conflicts and Core registration failures appear under the affected action. Choose another binding if Windows or another application already owns it.

### Crosshair shortcuts

Under **Crosshair shortcuts** (or **Assign shortcut** in a Library card's menu) give a saved crosshair its own key or button. One press switches to it and, like next and previous, saves the choice in the active game profile, or in the default when no configured game is active. One shortcut per crosshair. A keyboard shortcut set this way belongs to LightCrosshair: the game does not receive it.

The tray menu has a **Crosshairs** submenu with your favorites (all saved crosshairs when you have none), with a tick on the one in use.

### Alternate crosshair

A rule shows another crosshair when you press a key or button: to aim, to lean (a rotated copy) or for each weapon. The game still receives the key. Up to four rules for all apps and four per game; a game with rules of its own ignores the ones for all apps.

| Mode | Effect |
|---|---|
| While held | The other crosshair is shown only while the key is down |
| Press on/off | One press shows it, the next goes back |
| Switch to it | One press shows it and it stays, until another switch key, a crosshair change or a game change (for weapons 1, 2, 3) |

A held key wins over a pressed one, which wins over a switched one. Nothing is saved: the crosshair of the game or the default comes back when you change window or game. A rule may use the same button as Hide while aiming, Zoom or Dark Boost. A crosshair used by a rule cannot be deleted.

### Hide until you aim

Up to four keys (for example Tab, M, I) that hide the crosshair while you read the map or the inventory. It comes back when you press the Hide while aiming key, the Show or hide shortcut, or when you change game. The game still receives the keys.

### Adjust crosshair

Bind **Adjust crosshair** to place the crosshair without leaving the game. While it is on, a small label under the crosshair shows the values, and these keys belong to LightCrosshair:

| Key | Effect |
|---|---|
| Arrows | Move 1 px (Shift: 10 px) |
| Home | Back to the center |
| Page Up / Page Down | Size, 25–400% |
| Insert / Delete | Opacity, 10–100% |
| Esc, or the Adjust hotkey again | Finish |

It also finishes after 30 seconds without a key, and when you switch game. Values are saved when it finishes: the position in the active game profile, or globally when no configured game is active; size and opacity in the design itself. A key already used by another binding or application is not taken over.

## Settings

### Display

Choose the overlay monitor by model name, for example **DELL S2721DGF · Display1**. The model comes from Windows display configuration; an adapter description is used when the model is unavailable. The primary monitor is the default and fallback when the selected display is unavailable. **Offset X / Y** moves the whole crosshair from that monitor's center in physical pixels; the editor exposes −200 to +200 px. Positive X moves right and positive Y moves down. The position diagram and numeric fields describe the same offset.

### Display colors

Enable **Adjust display colors** in Settings to apply gamma, contrast, brightness and vibrance on the desktop and in apps. Controls and ranges match Games. Optional NVIDIA Digital Vibrance is enabled only when the GPU reports support. An active game's enabled, configured colors override globals. With neither enabled, original display values are restored. Global settings save automatically; the released value is saved and stays applied unless an enabled game profile has priority. These changes affect the whole display, including other apps.

**Vibrance** changes color saturation; grays stay gray. AMD drivers that offer saturation on every connected display do it themselves. Otherwise LightCrosshair uses the Windows full-screen color effect, which works on any GPU:

- It covers all displays. Windows removes it when LightCrosshair closes or crashes.
- While it is on, Windows composes the screen, so a borderless game can lose its direct path to the display. One test at 360 Hz with V-Sync measured about 5 ms more latency without a crosshair on screen, and no difference with the crosshair visible, because Windows was already composing. At 50 the effect is not used at all.
- It is not applied while HDR is active, or when another app is already changing screen colors through the same Windows effect. The app then reports that color adjustments are not supported, and restores the original colors.
- If NVIDIA Digital Vibrance is set to anything other than 50, the driver handles saturation and Vibrance is not added on top.
- Old exclusive fullscreen games are not verified.

**Starting points** fill the sliders with Vivid, Soft or Dark scenes values, and you can adjust them from there. They are not saved by name. **Reset** puts the sliders back to neutral. **Hold to compare with the original** shows the screen without any adjustment until you release it. In Games they replace all color values of the profile, including NVIDIA Digital Vibrance, which goes back to unset.

### Zoom

Set its key in Hotkeys. The level goes from 1.5x to 4x (default 2x); **Smooth image** softens the pixels and is off by default. Zoom uses the Windows Magnification API, without drivers, injection or screen capture.

- It enlarges the whole desktop around the center of the monitor the crosshair is on. The crosshair is enlarged with everything else, and the point at the center of the monitor stays in place. If you moved the crosshair with an offset, the offset grows too. Other monitors show an enlarged part of the desktop as well.
- Mouse input does not change, so aiming feels as it does without zoom, only larger. On the desktop, clicks land where things are without zoom, not where you see them.
- Releasing the key, switching windows, changing game or closing LightCrosshair returns to 1x. If LightCrosshair crashes, Windows removes the zoom.
- It is not applied while HDR is active, or while Windows Magnifier or another app is already magnifying the screen. The app then says so.
- Old exclusive fullscreen games are not verified. Smoothing relies on a Windows function Microsoft does not document; where it is missing, zoom works without it.

### Dark Boost

Set its key in Hotkeys. **Strength** goes from 10 to 100 (default 50). It lowers the gamma value of the display colors in use, which brightens dark areas and keeps black and white. The lowest gamma value is 50, so with an already low gamma there is less left to lift.

**Tint** can be neutral, green, amber or cyan. A color tint shows the picture in that single color and replaces Vibrance while it is on; it uses the Windows full-screen color effect, with the same HDR and other-app limits described above. If the tint cannot be applied, the brightening is not applied either.

Turning it off, or anything that ends Zoom, returns to the colors that were in use. The original colors are recovered after a crash in the same way as other display colors.

Some games' rules forbid zoom or brightening dark scenes. Check your game's rules before using either.

### Behavior

| Setting | Effect |
|---|---|
| Show only in configured games | Hide the crosshair elsewhere; the global Show crosshair switch still applies |
| Hide during screen recording | Check for recorder processes only while enabled; an open recorder can hide the crosshair even when it is not recording |
| Start with Windows | Start the Core for the current user at sign-in |
| Suggest known games | Offer local profile suggestions for recognized foreground executables |
| When I close the window | **Keep running in the tray** (default: the window hides, crosshair and FPS overlay stay) or **Exit LightCrosshair** (× quits settings and Core, restoring display colors). Tray → Exit always quits both |

The crosshair window is put back on top whenever another window comes to the foreground, and again 250 ms and 1 s later. **Game compatibility** under About opens the [compatibility page](COMPATIBILITY.md).

### Motion sickness dots

Off by default. Still reference points near the edges of the crosshair's monitor (or of the game window, when that game centers on it) can ease motion sickness. Choose three dots on each side or one in each corner, their size (4–32 px) and opacity (10–100%). Each dot is its own click-through window, drawn once. The show/hide shortcut does not affect them; **Show only in configured games** and **Hide during screen recording** do. Like the crosshair, they cannot appear over exclusive fullscreen.

### Language, updates and exit

Choose Automatic or one of 20 languages: English, Vietnamese, Traditional Chinese, Simplified Chinese, Russian, French, German, Hebrew, Korean, Spanish, Japanese, Polish, Portuguese (Brazil), Turkish, Arabic, Indonesian, Italian, Persian, Hungarian or Ukrainian. Automatic follows the Windows language and falls back to English. The UI and Core tray text update without a restart.

With **Check for updates** on (the default), Core asks GitHub for the latest release 60 seconds after it starts and then every 24 hours; failures are silent. A newer version raises one notification, adds **Update to X.Y.Z** to the tray menu and shows a notice at the top of Settings. **Check now** runs the same check immediately. **Update now** downloads the installer, verifies its SHA-256 and runs it; portable and ARM64 copies get **Open download page**, and Chocolatey installations the upgrade command. The Store version has none of this. See [Network connections](HOW-IT-WORKS.md#network-connections).

About shows the version, website/source links and license information. **Exit LightCrosshair** asks for confirmation, closes settings and stops Core, restoring display colors.

## Command line

With LightCrosshair running, a second call of `LightCrosshair.exe` sends it one command and exits:

| Argument | Effect |
|---|---|
| `--toggle`, `--show`, `--hide` | Show or hide the crosshair |
| `--next`, `--previous` | Cycle crosshairs, like the hotkeys |
| `--crosshair "Name"` | Use the saved crosshair with that name (letter case is ignored) |

The exit code is 0 when done, 1 when the command was refused (unknown crosshair name, incomplete command) and 2 when LightCrosshair is not running. A command never starts the app, and only your own Windows user can send one. Nothing is printed.

- **Stream Deck:** add a **System → Open** action with `"C:\Users\<you>\AppData\Local\Programs\LightCrosshair\LightCrosshair.exe" --toggle` (use your folder for a portable copy).
- **AutoHotkey v2:** `F8::RunWait '"C:\Users\<you>\AppData\Local\Programs\LightCrosshair\LightCrosshair.exe" --crosshair "Sniper"'`

The Microsoft Store version installs in a protected folder that these tools usually cannot call by path; use its hotkeys instead.

## FPS overlay

Open **FPS overlay** in the sidebar (between Hotkeys and Settings). Use **Show FPS overlay** under Show crosshair, or the page's enable switch, to change the global setting, or override it per game. Capture starts/stops with the effective setting. It shows FPS with optional frametime and 1% low values for the foreground process, keeping separate swapchains independent. After two seconds without frames, “–” appears with a localized reason, such as no recent frames or unavailable capture permissions. Failed capture sessions retry while enabled. These are external ETW present-event measurements, not a frame-generation detector; no RTSS or game hook is required.

| Control | Effect |
|---|---|
| Monitor | Use the crosshair's monitor, or choose another display |
| Offset X / Y | Position from that monitor's top-left corner; editor range 0–2000 px |
| Scale | Text/overlay scale, 0.5×–3× |
| Frametime / 1% low | Show or hide the additional values |
| Frametime graph | Off by default. Show about two seconds of peak frametimes under the numbers as a continuous scrolling line, drawn 0.2 s behind real time, at most 20 redraws/s. With the graph off, unchanged numbers cause no redraw; with the overlay off, capture and its timer stop. |
| Text color / Background color | Hexadecimal RGB colors |
| Use a different color for the graph | Off: the graph uses the text color. On: choose a graph color |
| Background opacity | Background transparency, 0–100% |

## Storage and recovery

The default data folder is `%AppData%\LightCrosshair\v2`. It contains `store.json`, imported `images`, `backups`, rolling `logs\core.log`, and the UI's `ui-placement.json`. Back up the whole folder to retain images with your designs. Core is the only writer of the main store.

Store backups are made at most once per hour when changes occur; the newest ten are retained. A corrupt store is renamed and the newest valid backup is loaded. If loading cannot recover, Core stays running with temporary defaults, shows a notification and logs the failure; it leaves the store marker unwritten so the next launch can retry. Changes in that temporary session are not durable.

The display-color recovery journal is cleared only after original values are restored. If restoration fails, restart Core to retry; keep the journal rather than deleting it.

V1 Hold bindings migrate to Hide while aiming while retaining Alt+X for Toggle. V1 global colors migrate when no target process was configured.

Migration imports supported v1 data without writing the old files, preserving source copies under `backups/migration`. The active v1 master visibility switch becomes the global v2 switch; it does not hide the individual migrated layers. See [Installation](../README.md#installation).
