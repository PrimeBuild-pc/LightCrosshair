using LightCrosshair.Contracts;
using LightCrosshair.UI.Core;
using LightCrosshair.UI.Services;
using LightCrosshair.UI.ViewModels;
using Xunit;

namespace LightCrosshair.UI.Tests;

public sealed class SwitchingShortcutTests
{
    private static async Task<(FakeCoreClient Core, HotkeysViewModel Page)> OpenAsync()
    {
        var core = new FakeCoreClient(new InlineMarshaler());
        await core.ConnectAsync();
        var page = new HotkeysViewModel(core, new FakeUi());
        core.SnapshotChanged += (_, snapshot) => page.Apply(snapshot);
        page.Apply(core.Snapshot!);
        return (core, page);
    }

    private static Task Commit(HotkeysViewModel page, ShortcutRow row, string key) =>
        page.CommitShortcutCommand.ExecuteAsync(new HotkeyCommit { Action = "", Row = row, Binding = new() { Key = key } });

    [Fact]
    public async Task AShortcutIsSavedOnlyOnceItHasBothKeyAndCrosshair()
    {
        var (core, page) = await OpenAsync();
        string id = core.Snapshot!.Store.Crosshairs[0].Id;
        page.AddCrosshairKey(id);
        page.AddCrosshairKey(id);
        var row = Assert.Single(page.CrosshairKeys);
        Assert.Empty(core.Snapshot.Store.Settings.CrosshairKeys);
        await Commit(page, row, "Mouse4");
        Assert.Equal(id, Assert.Single(core.Snapshot.Store.Settings.CrosshairKeys).CrosshairId);
        Assert.Same(row, Assert.Single(page.CrosshairKeys));
        await page.RemoveRowCommand.ExecuteAsync(row);
        Assert.Empty(core.Snapshot.Store.Settings.CrosshairKeys);
    }

    [Fact]
    public async Task ListShortcutsAreCheckedForConflicts()
    {
        var (core, page) = await OpenAsync();
        string id = core.Snapshot!.Store.Crosshairs[0].Id;
        await page.CommitCommand.ExecuteAsync(new HotkeyCommit { Action = "Zoom", Binding = new() { Key = "Mouse5", Mode = BindingMode.HoldToShow } });

        // A rule may share the zoom button, a hide key may not.
        page.AddRowCommand.Execute(ListKind.AlternateRule);
        var rule = page.AlternateRules[0];
        await page.ChangeRowAsync(rule, crosshairId: id);
        await Commit(page, rule, "Mouse5");
        Assert.Equal("", rule.Warning);
        Assert.Single(core.Snapshot.Store.Settings.AlternateRules);
        page.AddRowCommand.Execute(ListKind.HideKey);
        await Commit(page, page.HideKeys[0], "Mouse5");
        Assert.NotEqual("", page.HideKeys[0].Warning);
        Assert.Empty(core.Snapshot.Store.Settings.HideKeys);

        // The same key again clashes for all apps, but not in a game with rules of its own.
        page.AddRowCommand.Execute(ListKind.AlternateRule);
        var second = page.AlternateRules[1];
        await page.ChangeRowAsync(second, crosshairId: id);
        await Commit(page, second, "Mouse5");
        Assert.NotEqual("", second.Warning);
        await page.ChangeRowAsync(second, gameId: core.Snapshot.Store.GameProfiles[0].Id);
        await Commit(page, second, "Mouse5");
        Assert.Equal("", second.Warning);
        Assert.Equal(2, core.Snapshot.Store.Settings.AlternateRules.Count);

        // A plain shortcut cannot take a rule's key either.
        var next = page.Rows.Single(row => row.Action == "NextCrosshair");
        await page.CommitCommand.ExecuteAsync(new HotkeyCommit { Action = next.Action, Binding = new() { Key = "Mouse5" } });
        Assert.NotEqual("", next.Warning);
    }

    [Fact]
    public async Task HideKeysStopAtFour()
    {
        var (_, page) = await OpenAsync();
        for (var i = 0; i < 6; i++) page.AddRowCommand.Execute(ListKind.HideKey);
        Assert.Equal(4, page.HideKeys.Count);
        Assert.False(page.CanAddHideKey);
    }
}
