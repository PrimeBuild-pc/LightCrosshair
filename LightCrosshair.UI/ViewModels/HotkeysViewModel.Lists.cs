using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LightCrosshair.UI.Core;
using LightCrosshair.UI.Localization;
using LightCrosshair.UI.Services;

namespace LightCrosshair.UI.ViewModels;

public enum ListKind { CrosshairKey, AlternateRule, HideKey }

/// <summary>A crosshair or a game to pick in a row.</summary>
public sealed record Choice(string Id, string Name)
{
    public override string ToString() => Name;
}

/// <summary>One shortcut of a list. A row without its key or crosshair is a draft: it stays here and is not saved.</summary>
public sealed partial class ShortcutRow : ObservableObject
{
    public required ListKind Kind { get; init; }
    /// <summary>Unique on the page, also for drafts.</summary>
    public required string Id { get; init; }
    public bool HasCrosshair => Kind != ListKind.HideKey;
    public bool IsRule => Kind == ListKind.AlternateRule;
    /// <summary>The name Core uses for this entry in its errors.</summary>
    public string CoreAction { get; set; } = "";
    public bool Complete => Binding.Key.Length > 0 && (!HasCrosshair || CrosshairId.Length > 0);
    [ObservableProperty] private InputBinding _binding = new();
    [ObservableProperty] private string _crosshairId = "";
    [ObservableProperty] private AlternateMode _mode;
    /// <summary>Empty = all apps.</summary>
    [ObservableProperty] private string _gameId = "";
    [ObservableProperty] private string _warning = "";
    [ObservableProperty] private string _failure = "";

    /// <summary>Re-reads every value, so a refused dropdown choice goes back.</summary>
    public void Refresh() => OnPropertyChanged(string.Empty);
}

public sealed partial class HotkeysViewModel
{
    private const int MaxPerScope = 4;
    private int _rowCount;

    public ObservableCollection<ShortcutRow> CrosshairKeys { get; } = [];
    public ObservableCollection<ShortcutRow> AlternateRules { get; } = [];
    public ObservableCollection<ShortcutRow> HideKeys { get; } = [];
    [ObservableProperty] private IReadOnlyList<Choice> _crosshairChoices = [];
    [ObservableProperty] private IReadOnlyList<Choice> _scopeChoices = [];
    public bool CanAddHideKey => HideKeys.Count < MaxPerScope;
    private IEnumerable<ShortcutRow> ListRows => CrosshairKeys.Concat(AlternateRules).Concat(HideKeys);

    private void ApplyLists(Snapshot snapshot)
    {
        var settings = snapshot.Store.Settings;
        RefreshChoices(snapshot.Store);
        Sync(CrosshairKeys, ListKind.CrosshairKey, settings.CrosshairKeys.Select(k =>
            (k.Binding, k.CrosshairId, default(AlternateMode), "", "CrosshairKey:" + k.CrosshairId)).ToList());
        Sync(AlternateRules, ListKind.AlternateRule, settings.AlternateRules.Select((r, i) =>
            (r.Binding, r.CrosshairId, r.Mode, r.GameProfileId ?? "", "AlternateRule:" + i)).ToList());
        Sync(HideKeys, ListKind.HideKey, settings.HideKeys.Select((b, i) => (b, "", default(AlternateMode), "", "HideKey:" + i)).ToList());
        OnPropertyChanged(nameof(CanAddHideKey));
    }

    // Rows are updated in place: rebuilding them would drop a capture or a dropdown in progress.
    private void Sync(ObservableCollection<ShortcutRow> rows, ListKind kind,
        List<(InputBinding Binding, string Crosshair, AlternateMode Mode, string Game, string CoreAction)> saved)
    {
        var drafts = rows.Where(row => !row.Complete).ToList();
        var filled = rows.Where(row => row.Complete).ToList();
        for (var i = 0; i < saved.Count; i++)
        {
            var row = i < filled.Count ? filled[i] : NewRow(kind);
            row.Binding = HotkeyRules.Copy(saved[i].Binding);
            row.CrosshairId = saved[i].Crosshair;
            row.Mode = saved[i].Mode;
            row.GameId = saved[i].Game;
            row.CoreAction = saved[i].CoreAction;
            var at = rows.IndexOf(row);
            if (at < 0) rows.Insert(i, row);
            else if (at != i) rows.Move(at, i);
        }
        while (rows.Count > saved.Count) rows.RemoveAt(rows.Count - 1);
        foreach (var draft in drafts.Where(d => !d.HasCrosshair || d.CrosshairId.Length == 0 || CrosshairChoices.Any(c => c.Id == d.CrosshairId)))
        {
            draft.CoreAction = "";
            rows.Add(draft);
        }
    }

    private ShortcutRow NewRow(ListKind kind) => new() { Kind = kind, Id = kind + ":row" + ++_rowCount };

    private void RefreshChoices(StoreDocument store)
    {
        var crosshairs = store.Crosshairs.OrderBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase).Select(d => new Choice(d.Id, d.Name)).ToList();
        if (!crosshairs.SequenceEqual(CrosshairChoices)) CrosshairChoices = crosshairs;
        var scopes = store.GameProfiles.Select(g => new Choice(g.Id, g.Name)).Prepend(new Choice("", Loc.Instance["Hotkeys_AllApps"])).ToList();
        if (!scopes.SequenceEqual(ScopeChoices)) ScopeChoices = scopes;
    }

    /// <summary>"Assign shortcut" in the Library: the crosshair's row, or a new one waiting for its key.</summary>
    public void AddCrosshairKey(string crosshairId)
    {
        if (CrosshairKeys.Any(row => row.CrosshairId == crosshairId)) return;
        var row = NewRow(ListKind.CrosshairKey);
        row.CrosshairId = crosshairId;
        CrosshairKeys.Add(row);
    }

    [RelayCommand]
    private void AddRow(ListKind kind)
    {
        var rows = RowsOf(kind);
        if (kind == ListKind.HideKey && !CanAddHideKey) return;
        rows.Add(NewRow(kind));
        OnPropertyChanged(nameof(CanAddHideKey));
    }

    [RelayCommand]
    private async Task RemoveRowAsync(ShortcutRow? row)
    {
        if (row == null) return;
        var saved = row.Complete;
        RowsOf(row.Kind).Remove(row);
        OnPropertyChanged(nameof(CanAddHideKey));
        if (saved) await SaveAsync().ConfigureAwait(true);
    }

    [RelayCommand]
    private async Task CommitShortcutAsync(HotkeyCommit? commit)
    {
        if (commit?.Row is not { } row) return;
        var binding = HotkeyRules.Copy(commit.Binding);
        binding.Mode = BindingMode.Toggle;
        if (row.IsRule && row.Mode == AlternateMode.Hold && HotkeyRules.IsWheel(binding.Key)) { Refuse(row, Loc.Instance["Hotkeys_HoldButtonsOnly"]); return; }
        var conflict = HotkeyRules.ConflictWith(row.Id, binding, _hotkeys, GameBindings().Concat(ListBindings(row, row.GameId)));
        if (conflict != null) { Refuse(row, Loc.Instance.Format("Hotkeys_Conflict", Label(conflict))); return; }
        // Only a crosshair shortcut is taken from the game, so only that one has to be free in Windows.
        if (row.Kind == ListKind.CrosshairKey && !HotkeyRules.IsMouse(binding.Key) && KeyCodes.TryVirtualKey(binding.Key, out var virtualKey) &&
            !HotkeyProbe.IsFree(_ui.WindowHandle, (int)binding.Modifiers, virtualKey))
        { Refuse(row, Loc.Instance["Hotkeys_Reserved"]); return; }
        row.Warning = "";
        row.Binding = binding;
        if (row.Complete) await SaveAsync().ConfigureAwait(true);
    }

    // A new instance makes the capture box show the old shortcut again.
    private static void Refuse(ShortcutRow row, string warning)
    {
        row.Warning = warning;
        row.Binding = HotkeyRules.Copy(row.Binding);
    }

    /// <summary>A dropdown of a row changed. Null leaves that value alone.</summary>
    public async Task ChangeRowAsync(ShortcutRow row, string? crosshairId = null, AlternateMode? mode = null, string? gameId = null)
    {
        row.Warning = "";
        if (crosshairId != null && row.Kind == ListKind.CrosshairKey && CrosshairKeys.Any(r => r != row && r.CrosshairId == crosshairId))
            row.Warning = Loc.Instance["Hotkeys_OneKey"];
        else if (mode == AlternateMode.Hold && HotkeyRules.IsWheel(row.Binding.Key))
            row.Warning = Loc.Instance["Hotkeys_HoldButtonsOnly"];
        else if (gameId != null && AlternateRules.Count(r => r != row && r.Complete && r.GameId == gameId) >= MaxPerScope)
            row.Warning = Loc.Instance.Format("Hotkeys_Limit", MaxPerScope);
        else if (gameId != null && HotkeyRules.ConflictWith(row.Id, row.Binding, _hotkeys, GameBindings().Concat(ListBindings(row, gameId))) is { } conflict)
            row.Warning = Loc.Instance.Format("Hotkeys_Conflict", Label(conflict));
        if (row.Warning.Length > 0)
        {
            // Put the dropdown back to the value that is kept.
            row.Refresh();
            return;
        }
        if (crosshairId != null) row.CrosshairId = crosshairId;
        if (mode != null) row.Mode = mode.Value;
        if (gameId != null) row.GameId = gameId;
        if (row.Complete) await SaveAsync().ConfigureAwait(true);
    }

    /// <summary>The list shortcuts that can be active together with <paramref name="self"/>.</summary>
    private IEnumerable<(string Action, InputBinding Binding)> ListBindings(ShortcutRow? self, string gameId = "") =>
        ListRows.Where(row => row != self && row.Binding.Key.Length > 0 && (self is not { IsRule: true } || !row.IsRule || row.GameId == gameId))
            .Select(row => (row.Id, row.Binding));

    private ObservableCollection<ShortcutRow> RowsOf(ListKind kind) => kind switch
    {
        ListKind.CrosshairKey => CrosshairKeys,
        ListKind.AlternateRule => AlternateRules,
        _ => HideKeys,
    };

    private void WriteLists(AppSettings settings)
    {
        settings.CrosshairKeys = CrosshairKeys.Where(r => r.Complete)
            .Select(r => new CrosshairKey { CrosshairId = r.CrosshairId, Binding = HotkeyRules.Copy(r.Binding) }).ToList();
        settings.AlternateRules = AlternateRules.Where(r => r.Complete)
            .Select(r => new AlternateRule { CrosshairId = r.CrosshairId, Binding = HotkeyRules.Copy(r.Binding), Mode = r.Mode, GameProfileId = r.GameId.Length == 0 ? null : r.GameId }).ToList();
        settings.HideKeys = HideKeys.Where(r => r.Complete).Select(r => HotkeyRules.Copy(r.Binding)).ToList();
    }
}
