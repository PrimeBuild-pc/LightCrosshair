# LightCrosshair 2.0 — Core ⇄ UI contract

The C# types in [`LightCrosshair.Contracts/`](../../LightCrosshair.Contracts) are the contract. This file adds the behavior the types can't express. If code and this file disagree, raise a contract change request (§8) instead of guessing.

## 1. Processes
- **Core** = `LightCrosshair.exe` (project `LightCrosshair/`). Single instance per user session (named mutex `Local\LightCrosshair.Core`). Pipe server.
- **UI** = `LightCrosshair.UI.exe` (project `LightCrosshair.UI/`), in the same folder as Core. Single instance (mutex `Local\LightCrosshair.UI`). Pipe client.
- Core starts the UI with optional args `--page <studio|library|games|hotkeys|settings>` and `--suggest <process.exe>`.
- If the UI is already running when Core wants to open it, Core sends `focusRequested` (with a `NavigateRequest` when a page is needed) instead of starting a second one.
- OpenSettings hotkey while the UI is connected → Core sends `closeRequested`.
- UI started without Core: it starts `LightCrosshair.exe` from its own folder and retries connecting for up to 5 s, then shows a localized error with a Retry button.

## 2. Transport
- Named pipe `ContractInfo.PipeName(sessionId)` where `sessionId` = `Process.GetCurrentProcess().SessionId`. Server created with `PipeOptions.CurrentUserOnly | PipeOptions.Asynchronous`. One UI client at a time; a second connection is refused.
- Framing: one `IpcEnvelope` per line, compact JSON via `ContractJson.Options`, UTF-8, `\n` terminator. Lines over 8 MB are a protocol error (drop the connection).
- Handshake: the first request must be `hello`. On `ProtocolVersion` mismatch Core answers `protocol_mismatch` and closes; the UI tells the user to reinstall.
- Requests may be pipelined; each gets exactly one `res` with the same `Id`. Events (`evt`) have `Id = 0` and can arrive at any time, including between a request and its response.
- Core must never block its UI/overlay thread on the pipe. The UI must never block its dispatcher on the pipe.
- On disconnect Core ends any active preview. The UI reconnects automatically (backoff 0.25 → 2 s) and refreshes with `getSnapshot`.

**Command pipe.** The command line has its own pipe, the Core pipe name plus `.cmd`, so it works while the UI is connected. Server `CurrentUserOnly`, one client at a time: one UTF-8 line in (`toggle`, `show`, `hide`, `next`, `previous` or `crosshair <name>`, at most 1024 bytes, 2 s to send it), one line back (`ok`, `not_found` or `error`).

## 3. Methods
Request → response payloads are documented on each constant in `IpcMethods` (Ipc.cs). Additional rules:
- **Validation is Core's job.** Save methods clamp numeric ranges documented in Model.cs, trim names (max 48 chars, empty → localized default chosen by the UI before sending), enforce `MaxLayers`, unique lower-case `ProcessName`, existing `CrosshairId`, existing `ImageFile`, valid `#RRGGBB` colors. Unfixable input → `validation` error.
- After every successful mutation Core persists, then emits `snapshotChanged` with the full snapshot. The UI treats snapshots as the only truth and does not apply optimistic updates to the stored lists (it may keep unsaved edits in its own editor state).
- `preview` is transient: never persisted, ends on `preview {design:null}`, on disconnect, or after 10 minutes without a new preview request. While a preview is active the overlay shows it even if the crosshair is hidden.
- `render` must take < 5 ms for a 128 px canvas. The UI throttles `preview` and `render` to ≤ 30 per second while dragging and always sends the final value.
- `setInputCapture {active:true}` suspends every Core hotkey and input-hook action until `{active:false}`, disconnect, or 60 s without a renewed `true`. The UI sends `true` when a binding field enters capture and `false` on capture end, cancel, page change and window deactivation.
- `checkForUpdates` and `installUpdate` (no payload, `null` result) start the work and return at once; progress arrives in `RuntimeState.Update`. Only Core contacts GitHub. `installUpdate` does nothing unless `Update.Action` is `install`.
- Errors: `bad_request` (malformed payload), `not_found`, `validation`, `unsupported` (e.g. NVIDIA feature on a non-NVIDIA PC, image in a share code), `internal` (logged by Core). The UI maps codes to localized messages and never shows `Message` to users.

## 4. Storage (Core only)
```
%AppData%\LightCrosshair\v2\store.json          StoreDocument, ContractJson.IndentedOptions
%AppData%\LightCrosshair\v2\images\<guid>.png    imported PNGs (validated)
%AppData%\LightCrosshair\v2\backups\store-<yyyyMMdd-HHmmss>.json
%AppData%\LightCrosshair\v2\logs\core.log
```
- Atomic writes (temp file + `File.Replace`), debounced 300 ms.
- Backup: copy of the previous store.json at most once per hour when a change happens, and before migration; keep the newest 10.
- Corrupt store.json → move it to `store.corrupt-<timestamp>.json`, load the newest valid backup, else defaults; report it once through the log and a tray notification.
- First start invariants: at least one crosshair exists and `Settings.DefaultCrosshairId` points to one.

## 5. Migration from v1.x (Core)
Runs once when `v2\store.json` doesn't exist. Reads `%AppData%\LightCrosshair\profiles.json`, `crosshair_settings.json`, `prefs.json`, `current_state.json` with the existing v1 loaders. **Never modifies or deletes v1 files.**
- Each v1 profile → one `CrosshairDesign` with equivalent layers (shape, size, thickness, edge thickness, gap, inner shape for composites, colors, outline, fill, antialias). The renderer output for a migrated design should match v1 as closely as the old geometry allows; cover each `CrosshairShape` and `CompositeShapeType` with a test.
- v1 profile with `DisplayTargetProcessName` → also a `GameProfile` for that process, using that design, with `DisplayColors` when `HasDisplayColorProfile`, and its `VisibilityBinding` as the override.
- v1 active profile → `DefaultCrosshairId`. Global hotkeys, visibility binding, monitor, offsets, recording option, FPS overlay basics → `AppSettings`.
- v1 NVIDIA FPS cap for an app → `NvidiaFpsCap` on the matching game profile if one exists; otherwise left in the driver untouched.
- Dropped silently: per-profile direct-select hotkey (2.2 has `CrosshairKeys`, not filled by migration), Detailed FPS mode, graph and diagnostics flags, Frame Cap Assistant values.

## 6. Share code
`"LC2:" + base64url_no_padding(rawDeflate(utf8(json)))` where `json` is the `CrosshairDesign` serialized with `ContractJson.Options` after setting `Id = ""`, `Favorite = false`, `SourcePresetId = null`, `UpdatedAt = default`. Max `MaxShareCodeLength` characters. Designs containing an `Image` layer → `unsupported`. Decoding validates like `saveCrosshair` and assigns a new `Id`. Whitespace around a pasted code is ignored.

## 7. Game detection rules (Core)
- Foreground process name is resolved once per foreground change (`GetWindowThreadProcessId` + `QueryFullProcessImageName`), lower-cased file name.
- Matching enabled `GameProfile` → apply its crosshair, display colors (if set), FPS overlay override, visibility binding override. Leaving it → restore defaults and original display colors.
- Foreground = LightCrosshair.UI.exe → keep the current state (don't flicker while editing).
- No profile and `ShowOnlyInConfiguredGames` → crosshair hidden; otherwise default crosshair.
- Known-games list (embedded JSON, ~50 entries: process name + display name). Unknown-to-profiles known game in foreground, `SuggestKnownGames` on, not dismissed, not suggested yet in this session → `PendingSuggestion` + one tray notification; clicking it opens the UI with `--page games --suggest <process>`.
- **Presets are a gallery.** Crosshair ids always refer to `Store.Crosshairs`. Using a preset = the UI saves a copy (`saveCrosshair` with a new Id, `SourcePresetId` set, the name the user confirmed) and then makes it active (`saveSettings` default, or `saveGameProfile` when chosen from a game). If a crosshair with that `SourcePresetId` already exists, the UI offers to use the existing one instead of creating a duplicate.
- Next/Previous crosshair hotkeys cycle: favorites when there are at least 2, otherwise all user crosshairs (Library order). The choice **is persisted** where it was made: in a configured game → that `GameProfile.CrosshairId`; elsewhere → `Settings.DefaultCrosshairId`. A `snapshotChanged` follows.
- **"Use" in the UI targets the current context**, exactly like cycling: when `RuntimeState.ActiveGameProfileId` is set (the last game that was foreground before the UI), Use writes that `GameProfile.CrosshairId`; otherwise `Settings.DefaultCrosshairId`. The card menu also offers "Set as default for all apps".
- **Hide while aiming** (`HotkeySettings.HoldVisibility`, override `GameProfile.HoldVisibility`, off by default) is independent of ToggleVisibility, which is a plain toggle: while held it hides (HoldToHide) or shows (HoldToShow) the crosshair, then restores the previous state; in Toggle mode (games with toggle aim) one press hides and the next restores. Never persisted, reset on focus change. Input is observed only, the click still reaches the game.
- **Hold input source**: mouse bindings (buttons and wheel) are read from raw input (`RIDEV_INPUTSINK`), the same stream games read, so a game's own raw-input registration or another app's low-level hook cannot hide them. Keyboard holds keep the low-level keyboard hook. A hold binding matches when its own modifiers are held, even if others are too (sprint/crouch while aiming); toggles still need the exact chord.
- **Game binding overrides** (`VisibilityBinding`, `HoldVisibility`) are three choices in the UI: Use global (null), Off in this game (empty `Key`), Custom. The UI saves them immediately, like the Hotkeys page.
- **FPS overlay hotkey** (`HotkeySettings.ToggleFpsOverlay`, default Alt+F, toggle only) flips `Settings.FpsOverlay.Enabled` and persists it; a game's `FpsOverlay` override still wins in that game. Conflicts and registration errors are reported like the other actions (`Action = "ToggleFpsOverlay"`). Migration from 1.9 leaves it unbound when Alt+F is already used by another binding.
- **Zoom and Dark Boost hotkeys** (`HotkeySettings.Zoom`, `HotkeySettings.DarkBoost`, unbound by default, `Action = "Zoom"` / `"DarkBoost"`): `HoldToHide` means on while held, `Toggle` on/off per press; `HoldToShow` is normalized to `HoldToHide`, the wheel is rejected. Same input source, modifier rule and focus reset as Hide while aiming; the state is never persisted. No per-game override.
- **Adjust crosshair** (`HotkeySettings.AdjustCrosshair`, unbound by default, `Action = "AdjustCrosshair"`, toggle only): Core-only mode. While on, Core registers arrows (Shift = 10 px), Home, PgUp/PgDn, Ins/Del and Esc; it ends on the same hotkey, Esc, 30 s idle, input capture or a game/crosshair change, then stores the changes once and publishes `snapshotChanged`: position to the active `GameProfile.OffsetX/OffsetY`, else `Settings.OffsetX/OffsetY`; `CrosshairDesign.Scale`/`Opacity` to the design. A UI with unsaved edits keeps those stored values.
- **Switching** (`AppSettings.CrosshairKeys`, `AlternateRules`, `HideKeys`, all empty by default; additive, same `ProtocolVersion`). A crosshair key is consumed (`RegisterHotKey`) and saves like next/previous; errors use `Action = "CrosshairKey:{crosshairId}"`. Rules and hide keys are only watched (raw input, low-level keyboard hook) and never consumed; errors use `"AlternateRule:{index}"` and `"HideKey:{index}"`. A game with rules of its own replaces the global ones. Their effect lives in Core memory and is dropped on a game, window or crosshair change. Core drops entries without key or with an unknown crosshair, keeps one key per crosshair, refuses more than 4 rules per scope, 4 hide keys or a held wheel rule, and `deleteCrosshair` refuses a design used by a rule.
- `CrosshairDesign.Scale` (0.25–4) and `Opacity` (0.1–1) are render-time multipliers; layers are not rewritten. Both are part of share codes.
- `GameProfile.OffsetX/OffsetY` (null = global, ±16384). `GameProfile.CenterOnWindow`: the origin is the center of the game window's client area, tracked with a WinEvent hook on that process only; off-screen or minimized = monitor center.
- `GameProfile.FollowCursor` (false): the origin is the mouse cursor. A global out-of-context WinEvent hook on the cursor object exists only while such a game is in context and the crosshair is shown; moves are limited to the monitor refresh rate and never redraw.
- `AppSettings.MotionDots` (`Enabled` false, `Layout` `Sides`/`Corners`, `Size` 4–32, `Opacity` 10–100): fixed dots, one click-through window each, on the game window when the profile centers on it, else the crosshair's monitor. Independent of crosshair visibility; games-only and recording rules apply. Both additive, same `ProtocolVersion`.
- **Zoom** (`AppSettings.Zoom`: `Level` 1.5–4, `Smooth`) uses `MagSetFullscreenTransform` around the center of the crosshair's monitor. The overlay is magnified with the desktop, and so are the other monitors. Mouse input is not transformed (that needs UIAccess). Zoom and the color effect share one Magnification session on one thread. An HDR display or another app's magnification refuses it: `RuntimeState.ZoomFailed` is true until the next successful zoom, plus one notification. Windows drops the transform when the process ends, so it has no journal.
- **Dark Boost** (`AppSettings.DarkBoost`: `Strength` 10–100, `Tint`) is applied to whatever colors the precedence below selects, through the same serialized session, journal and rollback: gamma − strength/2, not below 50. A tint other than `Neutral` replaces Vibrance and sets a configured NVIDIA Digital Vibrance to 50 while active.
- `CrosshairLayer.Glow` (radius 0–16, 0 = off, omitted from JSON) and `GlowColor` (null = layer color): additive, same `ProtocolVersion`. Older versions ignore them and draw the layer without glow.
- `importImage` still takes only PNG: the UI converts JPG, BMP, WEBP and SVG to a temporary PNG first.
- `FpsOverlaySettings.GraphColor`: frametime graph color; null = `TextColor`.
- `AppSettings.CloseButtonExits`: false (default) = the window close button parks the UI and overlays keep running; true = it sends `quit` and the UI exits. Tray → Exit and Settings → Exit always quit both.
- **Display colors precedence**: game profile colors (enabled) > global `Settings.DisplayColors` (enabled) > original colors. `previewDisplayColors` overrides all of them while active; with `Original = true` it shows the original colors, without Dark Boost, until the next preview request or a UI disconnect, and `Colors` stays the preview to go back to. Changing from one set of colors to another writes the new values directly over the captured original (no restore in between, so previews don't flicker); the original is restored only when no colors apply. The effective colors are re-applied on every foreground change, so a game that resets the ramp gets them back when it regains focus. The UI keeps a Games preview active after a slider is released until the profile is saved or discarded, so the released value stays on screen.
- `MonitorInfo.FriendlyName` is the monitor model from EDID via `QueryDisplayConfig` / `DISPLAYCONFIG_TARGET_DEVICE_NAME.monitorFriendlyDeviceName` (e.g. "DELL S2721DGF"); fallback to the adapter device string. The UI shows `"{FriendlyName} · Display {n}"`.
- Display-color failures set `RuntimeState.DisplayColorsError` (cleared on the next successful apply or when leaving the game) and are logged once with the vendor error; the UI shows them inline on the game profile.

## 8. Change rules
- `LightCrosshair.Contracts` changes only on branch `v2`, by Claude.
- Agents write requests in the "Contract change requests" section of their own `docs/v2/HANDOFF-<core|ui>.md`: title, why, proposed C# diff, workaround in use. Meanwhile they code against the current contract (adapter, `// CONTRACT-REQUEST: <title>` comment).
- Adding an optional property with a default is non-breaking. Renames, removals and semantic changes bump `ProtocolVersion`.
