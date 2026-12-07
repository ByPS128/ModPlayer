namespace ModPlayer.Tui.Logic;

/// <summary>
///     Kanál podle znaku klávesy. Česká klávesnice dává v horní řadě bez Shiftu „+ěščřžýáíé“ místo číslic, proto
///     platí obojí.
/// </summary>
internal static class PlayerKeys
{
    private const string DigitRow = "1234567890";
    private const string CzechDigitRow = "+ěščřžýáíé";

    /// <summary>
    ///     Číslo klávesy v horní řadě: 1 až 9 pro kanál, 0 pro „všechny kanály“, null pro jiný znak.
    /// </summary>
    public static int? DigitOf(char character)
    {
        var index = DigitRow.IndexOf(character);
        if (index < 0)
        {
            index = CzechDigitRow.IndexOf(char.ToLowerInvariant(character));
        }

        return index < 0
            ? null
            : (index + 1) % 10;
    }
}
