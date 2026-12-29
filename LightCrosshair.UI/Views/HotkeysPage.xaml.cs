using System.Windows.Controls;
using LightCrosshair.UI.ViewModels;

namespace LightCrosshair.UI.Views;

public partial class HotkeysPage : UserControl
{
    public HotkeysPage() => InitializeComponent();

    private void OnCrosshairChanged(object sender, SelectionChangedEventArgs e)
    {
        if (Picked(sender) is { } pick && pick.Value is string id && id != pick.Row.CrosshairId) _ = pick.Model.ChangeRowAsync(pick.Row, crosshairId: id);
    }

    private void OnRuleModeChanged(object sender, SelectionChangedEventArgs e)
    {
        if (Picked(sender) is { } pick && pick.Value is AlternateMode mode && mode != pick.Row.Mode) _ = pick.Model.ChangeRowAsync(pick.Row, mode: mode);
    }

    private void OnScopeChanged(object sender, SelectionChangedEventArgs e)
    {
        if (Picked(sender) is { } pick && pick.Value is string id && id != pick.Row.GameId) _ = pick.Model.ChangeRowAsync(pick.Row, gameId: id);
    }

    // Only the user's own choice counts, not the selection WPF restores while loading.
    private (HotkeysViewModel Model, ShortcutRow Row, object? Value)? Picked(object sender) =>
        sender is ComboBox box && (box.IsDropDownOpen || box.IsKeyboardFocusWithin) &&
        box.DataContext is ShortcutRow row && DataContext is HotkeysViewModel model ? (model, row, box.SelectedValue) : null;

    private void OnModeChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is not ComboBox box || (!box.IsDropDownOpen && !box.IsKeyboardFocusWithin)) return;
        if (box.DataContext is not HotkeyRow row || box.SelectedValue is not BindingMode mode) return;
        if (row.Binding.Mode == mode) return;
        if (DataContext is HotkeysViewModel viewModel)
            viewModel.SetModeCommand.Execute(new ModeChange { Action = row.Action, Mode = mode });
    }
}
