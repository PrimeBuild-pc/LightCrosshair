using LightCrosshair.Contracts;

namespace LightCrosshair.Core;

/// <summary>
/// What the watched keys changed for now: another crosshair, or none until the player aims again. Never saved.
/// A held rule wins over a pressed one, which wins over a set one.
/// </summary>
internal sealed class CrosshairSwitching
{
    private readonly List<(int Id, string Crosshair)> _held = [];
    private string? _toggled, _set;
    public bool Hidden { get; private set; }
    public string? Crosshair => _held.Count > 0 ? _held[^1].Crosshair : _toggled ?? _set;

    public void Press(AlternateMode mode, string crosshairId)
    {
        if (mode == AlternateMode.Toggle) _toggled = _toggled == crosshairId ? null : crosshairId;
        else if (mode == AlternateMode.Set) { _set = crosshairId; _toggled = null; }
    }

    /// <summary>The latest key to be held wins; releasing it goes back to the one still down.</summary>
    public void Hold(int id, string crosshairId, bool held)
    {
        int index = _held.FindIndex(h => h.Id == id);
        if (held && index < 0) _held.Add((id, crosshairId));
        else if (!held && index >= 0) _held.RemoveAt(index);
    }

    public void Hide() => Hidden = true;
    /// <returns>True when the crosshair was hidden by a key.</returns>
    public bool Restore()
    {
        bool hidden = Hidden;
        Hidden = false;
        return hidden;
    }
    public void ReleaseHolds() => _held.Clear();
    public void Clear() { _held.Clear(); _toggled = _set = null; Hidden = false; }
}
