using ModPlayer.Models;

namespace ModPlayer.Tui.Logic;

/// <summary>
///     Zjistí, jestli přehrávač soubor umí přehrát: zkusí ho načíst stejně jako při přehrávání. Samotné rozpoznání
///     formátu nestačí, UNIC Tracker 1 rozpozná loader MOD a pak na něm spadne. Výsledek se pamatuje podle cesty.
/// </summary>
internal sealed class SongSupport
{
    private readonly Func<string, Song> loadSong;
    private readonly Dictionary<string, bool> results = new(StringComparer.OrdinalIgnoreCase);

    public SongSupport(Func<string, Song> loadSong)
    {
        this.loadSong = loadSong;
    }

    public bool IsSupported(string path)
    {
        if (results.TryGetValue(path, out var supported))
        {
            return supported;
        }

        try
        {
            loadSong(path);
            supported = true;
        }
        catch (Exception)
        {
            // Hranice UI: cokoli, co loader odmítne nebo na čem spadne, je pro výběr „nepodporováno“.
            supported = false;
        }

        results[path] = supported;
        return supported;
    }
}
