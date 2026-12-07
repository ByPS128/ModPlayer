namespace ModPlayer.Tui.Logic;

/// <summary>
///     Úpravy textu pro terminál.
/// </summary>
internal static class DisplayText
{
    /// <summary>
    ///     Text ze skladby bez řídicích znaků: názvy v MOD souborech jsou doplněné nulovými bajty a mohou obsahovat
    ///     cokoli, co by terminál vykreslil jako příkaz.
    /// </summary>
    public static string Clean(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        return new string(text.Select(character => char.IsControl(character)
            ? ' '
            : character).ToArray()).Trim();
    }

    /// <summary>
    ///     Čas jako minuty:sekundy; minuty mohou přesáhnout 59 (skladby trvají i přes hodinu).
    /// </summary>
    public static string Time(TimeSpan? time)
    {
        return time is null
            ? "--:--"
            : $"{(int) time.Value.TotalMinutes:D2}:{time.Value.Seconds:D2}";
    }

    /// <summary>
    ///     Ukazatel úrovně: plné dílky podle podílu hodnoty z maxima (zaokrouhleno), zbytek tečky.
    /// </summary>
    public static string LevelBar(int value, int maximum, int width)
    {
        var filled = maximum <= 0
            ? 0
            : (int) Math.Round((double) Math.Clamp(value, 0, maximum) / maximum * width);
        return new string('■', filled) + new string('·', width - filled);
    }

    /// <summary>
    ///     Text oříznutý nebo doplněný mezerami na přesnou šířku.
    /// </summary>
    public static string Fit(string text, int width)
    {
        if (width <= 0)
        {
            return string.Empty;
        }

        return text.Length > width
            ? text[..width]
            : text.PadRight(width);
    }
}
