# How LightCrosshair works

What LightCrosshair changes on your PC, what it does not do, when it goes online and how to undo it. This page describes the 2.x source code in this repository. If you find a mistake, please open an issue.

## The overlay

The crosshair is a separate, transparent, always-on-top window. Mouse clicks pass through it and it never takes keyboard focus. LightCrosshair draws its own image into that window and Windows places it above the game. Nothing is drawn inside the game.

## What it changes on your PC

| What | When | When it is undone |
| --- | --- | --- |
| Settings, crosshairs, backups and logs in `%APPDATA%\LightCrosshair\v2` | While you use the app | When you remove the saved data |
| Startup entry: a `Run` value for your Windows account, or a Windows startup task in the Store version | Only if you turn on **Start with Windows** | When you turn it off |
| Display colors, for the whole display | Only if you enable them, globally or for a game | See [Display colors](#display-colors) |
| NVIDIA driver profile of a game (FPS cap) | Only if you save a game with a driver FPS cap | Stays after exit. See [NVIDIA FPS cap](#nvidia-fps-cap) |

The app runs without administrator rights. The installer needs them because it installs for the whole PC. LightCrosshair does not install a driver or a Windows service.

### Display colors

LightCrosshair can set the Windows gamma ramp and, where supported, AMD driver color controls and NVIDIA Digital Vibrance. The Vibrance slider uses the driver's saturation control on AMD when available; otherwise it is approximated by changing the contrast of the gamma ramp.

Before the first change, the original values are saved to a recovery file on disk. They are put back when:

- you turn the colors off, or leave a game whose colors were active and no global colors are set;
- you exit LightCrosshair normally;
- LightCrosshair starts again after a crash or forced close. **Until that next start, the changed colors can stay on screen.**

If a restore fails, the recovery file is kept and the app tries again at the next start.

### NVIDIA FPS cap

The cap is written to the game's profile in the NVIDIA driver, which is created if it does not exist. The driver keeps it after LightCrosshair closes or crashes. Removing the cap or the game in LightCrosshair sets the driver limiter to off. It does not bring back a cap you had set before, and it does not delete the driver profile.

## What it reads

- **The active app.** To pick the right crosshair, it asks Windows for the name of the program in the foreground.
- **Running apps.** When you add a game, it lists programs with a window, with their name, title and file path. To get the path, .NET opens each program with query and memory-read access and reads its list of loaded modules. This includes a game if one is running.
- **Keys and mouse buttons.** Most hotkeys use the standard Windows hotkey function. While you record a shortcut, or if you use a hold shortcut with a keyboard key, it uses a system-wide keyboard hook. The hook runs in LightCrosshair, not in the game. Keys are compared with your shortcut and passed on. They are not saved or sent. Mouse shortcuts use Windows raw input.
- **Frame timing.** Only while the FPS overlay is on, it reads frame events that Windows provides (ETW).
- **Recorder programs.** Only while hiding during recording is on, it checks whether known recorder programs are running.

## What it does not do

The source code contains nothing that:

- injects code or loads a library into a game;
- reads game data such as player positions or health from memory, or writes to a game's memory;
- captures the screen or analyzes the game image;
- sends mouse or keyboard input, aims or shoots;
- modifies game files;
- sends telemetry or needs an account.

## Network connections

| When | Where |
| --- | --- |
| You click **Check now** in Settings | `api.github.com`, to read the latest release number. As with any web request, GitHub sees your IP address. The request also contains the app version |
| That check finds a newer version | Your browser opens the releases page on `github.com` |
| You click the website or source code link | Your browser opens `primebuild.website` or `github.com` |

The app makes no other connection and never downloads or installs updates. There is nothing to turn off: if you do not click these, it does not go online. The automatic update check setting is saved but does not start a check today. The Store version has no **Check now**; Microsoft Store updates it.

## Undo everything

1. Remove any NVIDIA FPS cap you set in LightCrosshair.
2. Follow [Uninstall and remove saved data](UNINSTALL.md).

## Verify a download

The files on GitHub are not code-signed, so Windows SmartScreen may show a warning. Download only from the [releases page](https://github.com/PrimeBuild-pc/LightCrosshair/releases/latest) and compare the file's SHA-256 with the table in the release notes:

```powershell
Get-FileHash .\LightCrosshair-Setup-2.0.2.exe -Algorithm SHA256
```

The ZIP files also have a `.sha256` file next to them. With [GitHub CLI](https://cli.github.com/) you can check a file against the signed record GitHub keeps for the release:

```powershell
gh release verify-asset v2.0.2 .\LightCrosshair-Setup-2.0.2.exe --repo PrimeBuild-pc/LightCrosshair
```

Replace the version and file name with yours. These checks show that the file is the one published here. They do not say whether a game allows it.

## Anti-cheat and game rules

**We cannot promise that LightCrosshair is safe or allowed in any game.** Each publisher decides, and rules can change. No publisher or anti-cheat company has approved it. Read the rules of your game, and of any tournament you enter, before using it.

These are the official pages we could read, checked on 22 December 2026. None of them mentions LightCrosshair.

| Game | What the publisher says | Crosshair overlays |
| --- | --- | --- |
| Counter-Strike 2 | [Trusted mode](https://help.steampowered.com/en/faqs/view/09A0-4879-4353-EF95) blocks software that injects into the game, and injecting can lead to a VAC ban | Not mentioned: unknown |
| VALORANT, League of Legends, TFT | Riot announced that it [blocks unknown apps from accessing game memory](https://support.riotgames.com/en-us/riot/performance/game-memory-access-removed-for-third-party-apps) from 6 October 2026, and says this change alone does not cause bans | Not mentioned: unknown |
| PUBG: BATTLEGROUNDS | Programs that are not provided or permitted [are penalized](https://pubg.com/en/news/10338), including ones that alter the interface without authorization. The [rules of conduct](https://pubg.com/en/clause/rules_of_conduct) allow permanent bans | Not named, but the rule is broad: do not assume they are allowed |
| Any other game | We have not confirmed an official source | Unknown |

**Display colors can matter too.** Strong brightness, gamma or vibrance changes can make things easier to see, and some organizers treat such tools as an unfair advantage. For example, the [2026 PUBG Global Series rulebook](https://wstatic-prod-boc.krafton.com/common/default/20260313/tt9LILaK/2026%20PUBG%20Global%20Series_Tournament_Rules%280312%29.pdf) (section 11.17) bans VibranceGUI, SweetFX and Nvidia Profile Inspector on tournament equipment. If in doubt, leave display colors off.
