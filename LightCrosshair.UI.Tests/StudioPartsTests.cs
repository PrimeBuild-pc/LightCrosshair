using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using LightCrosshair.Contracts;
using LightCrosshair.UI.Controls;
using LightCrosshair.UI.Core;
using LightCrosshair.UI.Localization;
using LightCrosshair.UI.Services;
using LightCrosshair.UI.ViewModels;
using Xunit;

namespace LightCrosshair.UI.Tests;

public class StudioPartsTests
{
    [Fact]
    public void QuickPartsAddAndRemoveOrdinaryLayersWithUndo()
    {
        var studio = Studio(new CrosshairLayer { Kind = LayerKind.Arms, Length = 10, Thickness = 3, Gap = 4, Color = "#00FF00" });
        Assert.False(studio.CenterDot);
        studio.CenterDot = true;
        studio.CenterRing = true;
        Assert.True(studio.CenterDot);
        Assert.Equal(3, studio.Rows.Count);
        var dot = studio.Rows.Single(row => row.Layer.Kind == LayerKind.Dot).Layer;
        var ring = studio.Rows.Single(row => row.Layer.Kind == LayerKind.Ring).Layer;
        Assert.Equal("#00FF00", dot.Color);
        Assert.True(ring.Length > 2 * (10 + 4));
        // Odd like the arms' thickness, so everything shares the same center pixel.
        Assert.Equal((1d, 1d), (dot.Length % 2, ring.Length % 2));

        studio.UndoCommand.Execute(null);
        Assert.False(studio.CenterRing);
        Assert.True(studio.CenterDot);
        studio.CenterDot = false;
        Assert.Equal(LayerKind.Arms, Assert.Single(studio.Rows).Layer.Kind);
        studio.UndoCommand.Execute(null);
        Assert.True(studio.CenterDot);
    }

    [Fact]
    public void QuickPartsIgnoreMovedLayersReuseHiddenOnesAndRespectTheLimit()
    {
        var studio = Studio(new CrosshairLayer { Kind = LayerKind.Dot, OffsetX = 5 }, new CrosshairLayer { Kind = LayerKind.Dot, Visible = false });
        Assert.False(studio.CenterDot);
        studio.CenterDot = true;
        Assert.Equal(2, studio.Rows.Count);
        studio.CenterDot = false;
        Assert.Equal(5, Assert.Single(studio.Rows).Layer.OffsetX);

        while (studio.CanAddLayer) studio.AddLayerCommand.Execute("Chevron");
        studio.CenterRing = true;
        Assert.False(studio.CenterRing);
        Assert.Equal(Loc.Instance["Studio_MaxLayers"], studio.Error);
        Assert.True(studio.ShowGap && studio.ShowThickness);

        var only = Studio(new CrosshairLayer { Kind = LayerKind.Dot });
        only.CenterDot = false;
        Assert.Empty(only.Rows);
        only.CenterDot = true;
        Assert.Single(only.Rows);
    }

    [Fact]
    public void DeletingTheOnlyLayerLeavesAUsableEmptyDesign()
    {
        var studio = Studio(new CrosshairLayer { Kind = LayerKind.Arms, Length = 9 });
        studio.DeleteLayerCommand.Execute(studio.Rows[0]);
        Assert.Empty(studio.Rows);
        Assert.Null(studio.Selected);
        Assert.False(studio.HasLayer);

        studio.UndoCommand.Execute(null);
        Assert.Equal(9, Assert.Single(studio.Rows).Layer.Length);
        Assert.Same(studio.Rows[0], studio.Selected);

        studio.DeleteLayerCommand.Execute(null);
        studio.CenterDot = true;
        Assert.Equal(LayerKind.Dot, Assert.Single(studio.Rows).Layer.Kind);
        Assert.Same(studio.Rows[0], studio.Selected);
    }

    [Theory]
    [InlineData("#000000")] [InlineData("#FFFFFF")] [InlineData("#808080")] [InlineData("#FF0000")] [InlineData("#00FF00")]
    [InlineData("#0000FF")] [InlineData("#12AB9F")] [InlineData("#FE01FD")] [InlineData("#7F3A02")]
    public void PickerColorsRoundTrip(string hex)
    {
        var (hue, saturation, brightness) = ColorPicker.FromHex(hex);
        Assert.Equal(hex, ColorPicker.ToHex(hue, saturation, brightness));
    }

    [Fact]
    public void PickerKeepsTheHueOfGraysAndTheFieldOpensItWithNames() => UiSta.Run(() =>
    {
        var picker = new ColorPicker();
        var sliders = picker.Children.OfType<NumberSlider>().ToArray();
        string? picked = null;
        picker.Picked += hex => picked = hex;
        picker.Show("#0000FF");
        Assert.Null(picked);
        sliders[1].Value = 0;
        Assert.Equal("#FFFFFF", picked);
        picker.Show("#FFFFFF");
        sliders[1].Value = 100;
        Assert.Equal("#0000FF", picked);

        var field = new ColorField { Caption = "Outline", Value = "#FF0000" };
        var window = new Window { Content = field, ShowInTaskbar = false, Width = 400, Height = 200 };
        window.Show();
        try
        {
            var swatch = field.Children.OfType<StackPanel>().First().Children.OfType<Button>().Single();
            Assert.Equal("Outline, " + Loc.Instance["Studio_PickColor"], AutomationProperties.GetName(swatch));
            swatch.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            var popup = field.Children.OfType<Popup>().Single();
            var opened = (ColorPicker)((Border)popup.Child).Child;
            opened.Children.OfType<NumberSlider>().First().Value = 120;
            Assert.Equal("#00FF00", field.Value);
            popup.IsOpen = false;
        }
        finally { window.Close(); }
    });

    private static StudioViewModel Studio(params CrosshairLayer[] layers)
    {
        var core = new FakeCoreClient(new InlineMarshaler());
        core.ConnectAsync().GetAwaiter().GetResult();
        var studio = new StudioViewModel(core, new FakeUi());
        studio.Load(new CrosshairDesign { Name = "Test", Layers = [.. layers] });
        return studio;
    }
}
