using LightCrosshair.Contracts;

namespace LightCrosshair.Core;

/// <summary>Working values of one adjust-mode session. Nothing is stored until <see cref="Commit"/>.</summary>
internal sealed class AdjustSession(string crosshairId, string? gameId, int offsetX, int offsetY, double scale, double opacity)
{
    public string CrosshairId { get; } = crosshairId;
    public string? GameId { get; } = gameId;
    public int OffsetX { get; private set; } = offsetX;
    public int OffsetY { get; private set; } = offsetY;
    public double Scale { get; private set; } = scale;
    public double Opacity { get; private set; } = opacity;
    private bool _moved, _resized, _faded;
    public bool Changed => _moved || _resized || _faded;

    /// <summary>Arrows move 1 px (10 with Shift), Home re-centers, PageUp/PageDown size, Insert/Delete opacity.</summary>
    public void Press(Keys key, bool shift)
    {
        int step = shift ? 10 : 1;
        switch (key)
        {
            case Keys.Left: Move(OffsetX - step, OffsetY); break;
            case Keys.Right: Move(OffsetX + step, OffsetY); break;
            case Keys.Up: Move(OffsetX, OffsetY - step); break;
            case Keys.Down: Move(OffsetX, OffsetY + step); break;
            case Keys.Home: Move(0, 0); break;
            case Keys.PageUp: Resize(.05); break;
            case Keys.PageDown: Resize(-.05); break;
            case Keys.Insert: Fade(.05); break;
            case Keys.Delete: Fade(-.05); break;
        }
    }
    private void Move(int x, int y)
    { OffsetX = Math.Clamp(x, -16384, 16384); OffsetY = Math.Clamp(y, -16384, 16384); _moved = true; }
    private void Resize(double step) { Scale = Math.Clamp(Math.Round(Scale + step, 2), .25, 4); _resized = true; }
    private void Fade(double step) { Opacity = Math.Clamp(Math.Round(Opacity + step, 2), .1, 1); _faded = true; }

    /// <summary>Writes only what was touched: the position goes to the game profile when one was active, else to the global settings.</summary>
    public void Commit(StoreDocument store)
    {
        if (_moved)
        {
            if (GameId is null) { store.Settings.OffsetX = OffsetX; store.Settings.OffsetY = OffsetY; }
            else if (store.GameProfiles.FirstOrDefault(g => g.Id == GameId) is { } game) { game.OffsetX = OffsetX; game.OffsetY = OffsetY; }
        }
        if ((_resized || _faded) && store.Crosshairs.FirstOrDefault(d => d.Id == CrosshairId) is { } design)
        {
            if (_resized) design.Scale = Scale;
            if (_faded) design.Opacity = Opacity;
            design.UpdatedAt = DateTimeOffset.UtcNow;
        }
    }
}
