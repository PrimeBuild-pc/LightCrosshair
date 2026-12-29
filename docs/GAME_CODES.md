# Importing CS2 and Valorant crosshair codes

**Paste share code** (Library or Studio) also accepts a CS2 share code (`CS…`, or the older `CSGO-…`) and a Valorant profile code (`0;P;…`). The result opens in Studio as an unsaved draft, with a list of what differs from the game. Nothing is saved until you save it, and pasting a code never contacts the game or the network.

The import copies a static crosshair. Movement and firing error, recoil follow, ADS and sniper crosshairs are not reproduced.

Neither game publishes how its values turn into pixels, so the conversion is **best effort and not yet verified in game**. Compare the result with the game before relying on it.

## CS2

The decoder is ported from [csgo-sharecode](https://github.com/akiver/csgo-sharecode) (MIT, see [third-party notices](THIRD_PARTY_NOTICES.md)) and tested with its sample codes.

- Sizes in current codes are pixels at the screen height stored in the code; they are scaled to the height of your primary monitor.
- Codes in the first CS:GO format store 480-line units. They are converted with `(gap + 4)` and `screen height / 480`.
- Ring and square styles become a Ring or Box layer. A negative gap is raised to 0.

## Valorant

There is no official description of the format. The keys follow community projects: [valorant-crosshair-lab](https://github.com/sssst4n/valorant-crosshair-lab), [val-crosshair-cli](https://github.com/Svonja06/val-crosshair-cli) and [valorant-crosshair](https://github.com/sciencejiho/valorant-crosshair).

- Only the primary crosshair is converted: color, outlines, center dot, inner and outer lines.
- Values are read as pixels, without scaling for resolution.
- Unknown keys are listed in the notes and ignored.

## Reporting a wrong conversion

Set the game to your monitor's native resolution, take a screenshot of its crosshair and one of the imported design, and open an issue with both, the code and the resolution.
