using Terminal.Gui.Drawing;
using Attribute = Terminal.Gui.Drawing.Attribute;

namespace ModPlayer.Tui.Views;

/// <summary>
///     Barvy obrazovek: tmavé pozadí jako v trackerech, 16 základních barev, které umí každý terminál.
/// </summary>
internal static class Palette
{
    private static readonly Color Black = new(ColorName16.Black);
    private static readonly Color Blue = new(ColorName16.Blue);

    public static readonly Attribute Background = Create(ColorName16.Gray, Black);
    public static readonly Attribute Label = Create(ColorName16.Gray, Black);
    public static readonly Attribute Value = Create(ColorName16.White, Black);
    public static readonly Attribute Title = Create(ColorName16.BrightYellow, Black);
    public static readonly Attribute Dim = Create(ColorName16.DarkGray, Black);
    public static readonly Attribute Note = Create(ColorName16.BrightCyan, Black);
    public static readonly Attribute Instrument = Create(ColorName16.Yellow, Black);
    public static readonly Attribute Effect = Create(ColorName16.Green, Black);
    public static readonly Attribute CurrentRow = Create(ColorName16.White, Blue);
    public static readonly Attribute Progress = Create(ColorName16.BrightBlue, Black);
    public static readonly Attribute Scope = Create(ColorName16.BrightGreen, Black);
    public static readonly Attribute MeterLow = Create(ColorName16.Green, Black);
    public static readonly Attribute MeterMid = Create(ColorName16.BrightYellow, Black);
    public static readonly Attribute MeterHigh = Create(ColorName16.BrightRed, Black);
    public static readonly Attribute Warning = Create(ColorName16.BrightRed, Black);
    public static readonly Attribute Junction = Create(ColorName16.White, new Color(ColorName16.Red));
    public static readonly Attribute Help = Create(ColorName16.Black, new Color(ColorName16.Gray));
    public static readonly Attribute Selected = Create(ColorName16.Black, new Color(ColorName16.BrightCyan));

    private static Attribute Create(ColorName16 foreground, Color background)
    {
        return new Attribute(new Color(foreground), background);
    }
}
