using LightCrosshair.Contracts;

namespace LightCrosshair.Core;

internal static class CrosshairCycling
{
    internal static string? Apply(StoreDocument store, string activeId, string? gameId, bool forward)
    {
        var favorites = store.Crosshairs.Where(d => d.Favorite).ToList();
        var choices = (favorites.Count >= 2 ? favorites : store.Crosshairs).OrderByDescending(d => d.UpdatedAt).ToList();
        if (choices.Count == 0) return null;
        int current = choices.FindIndex(d => d.Id == activeId);
        int index = current < 0 ? (forward ? 0 : choices.Count - 1) : (current + (forward ? 1 : -1) + choices.Count) % choices.Count;
        return Select(store, gameId, choices[index].Id);
    }

    /// <summary>The tray's "Crosshairs" list: the favorites (every crosshair without any), plus the one in use.</summary>
    internal static List<CrosshairDesign> MenuChoices(StoreDocument store, string activeId, int max = 20)
    {
        var favorites = store.Crosshairs.Where(d => d.Favorite).ToList();
        var choices = (favorites.Count > 0 ? favorites : store.Crosshairs).OrderByDescending(d => d.UpdatedAt).Take(max).ToList();
        if (choices.All(d => d.Id != activeId) && store.Crosshairs.FirstOrDefault(d => d.Id == activeId) is { } active) choices.Insert(0, active);
        return choices;
    }

    /// <summary>Makes a crosshair the current one: the game profile's in that game, the default elsewhere.</summary>
    internal static string? Select(StoreDocument store, string? gameId, string selected)
    {
        if (store.Crosshairs.All(d => d.Id != selected)) return null;
        var game = store.GameProfiles.FirstOrDefault(g => g.Id == gameId && g.Enabled);
        if (game is not null) game.CrosshairId = selected;
        else store.Settings.DefaultCrosshairId = selected;
        return selected;
    }
}
