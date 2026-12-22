namespace LightCrosshair.UI.Services;

// Starting points only: a look fills the sliders and is not stored by name.
public static class ColorLooks
{
    public static DisplayColorSettings For(string look) => look switch
    {
        "Vivid" => new() { Contrast = 105, Vibrance = 65 },
        "Soft" => new() { Gamma = 95, Contrast = 92 },
        "Dark" => new() { Gamma = 80 },
        _ => new(),
    };
}
