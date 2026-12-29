# Game compatibility

LightCrosshair draws the crosshair in a separate, transparent, always-on-top window and Windows places it above the game. Nothing is injected into the game. See [How it works](HOW-IT-WORKS.md).

This page lists only what has been tried. It says nothing about whether a game's rules allow an overlay: for that, see [Anti-cheat and game rules](HOW-IT-WORKS.md#anti-cheat-and-game-rules).

## Display modes

| Display mode | Crosshair | What was tried |
|---|---|---|
| Borderless window | Expected to show | A hardware DirectX 12 borderless test program, with the crosshair on screen (2.0 test rounds, see [performance data](perf/README.md)) |
| Windowed | Expected to show | Ordinary desktop windows. No game has been recorded yet |
| Exclusive fullscreen | May be hidden | Not tested. If the crosshair does not show, switch the game to a borderless window |

## Games

No game has been tested and recorded yet. A game is added here only after someone has tried it, with the date, the display mode and the result.

## Staying on top

LightCrosshair puts its window back on top each time another window comes to the foreground, and again 250 ms and 1 s later, for games that raise themselves while starting or switching. A window that keeps raising itself later, without any change of foreground window, can still cover the crosshair.

## Exclusive fullscreen notice

When Windows reports that the foreground program is a known or configured game running in Direct3D exclusive fullscreen, LightCrosshair shows one notification for that game, after you leave it (Windows holds notifications back while a game is exclusive). It relies on what Windows reports, so it can be wrong or stay silent. It has not been verified with a real exclusive fullscreen game.

## Exact centering

The crosshair is centered on the middle of the chosen monitor. On a monitor with an even width and height, such as 1920 × 1080 or 2560 × 1440, the middle falls between pixels: shapes with an even stroke, diameter or side sit exactly on it, while odd ones are half a pixel to the right and down. A game may draw its own center differently.
