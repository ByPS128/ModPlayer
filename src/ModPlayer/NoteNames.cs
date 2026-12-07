namespace ModPlayer;

/// <summary>
///     Názvy not podle periody Amigy tak, jak je ukazuje ProTracker: 856 = C-1, 428 = C-2, 214 = C-3.
/// </summary>
public static class NoteNames
{
    /// <summary>
    ///     Text pro buňku bez noty.
    /// </summary>
    public const string NoNote = "---";

    // Tabulka period má 16 bloků po 84 periodách (7 oktáv) pro finetune -8 až 7; finetune 0 je devátý blok.
    private const int PeriodsPerFineTune = 84;
    private const int FineTuneZeroBlock = 8;

    private static readonly string[] NamesInOctave = { "C-", "C#", "D-", "D#", "E-", "F-", "F#", "G-", "G#", "A-", "A#", "B-" };

    private static readonly Dictionary<int, string> NamesByPeriod = CreateNamesByPeriod();

    /// <summary>
    ///     Název noty pro periodu, např. „C-2“. Periodu jiného finetune pozná jako stejnou notu, periodu mimo tabulku
    ///     jako nejbližší notu. Pro periodu 0 a menší vrátí <see cref="NoNote" />.
    /// </summary>
    public static string FromPeriod(int period)
    {
        if (period <= 0)
        {
            return NoNote;
        }

        return NamesByPeriod.TryGetValue(period, out var name)
            ? name
            : NearestName(period);
    }

    /// <summary>
    ///     Periody všech finetune. Stejnou periodu mívá víc bloků (453 je B-1 s finetune 0 i C-2 s finetune -8),
    ///     přednost má proto finetune bližší nule.
    /// </summary>
    private static Dictionary<int, string> CreateNamesByPeriod()
    {
        var names = new Dictionary<int, string>();
        var blocksByDistanceFromZero = Enumerable.Range(0, 16).OrderBy(block => Math.Abs(block - FineTuneZeroBlock));
        foreach (var block in blocksByDistanceFromZero)
        {
            for (var note = 0; note < PeriodsPerFineTune; note++)
            {
                names.TryAdd(SongConstants.ProTrackerPeriods[block * PeriodsPerFineTune + note], NameOfNote(note));
            }
        }

        return names;
    }

    /// <summary>
    ///     Nejbližší nota s finetune 0; vzdálenost v poměru period, tedy v půltónech, ne v absolutní hodnotě.
    /// </summary>
    private static string NearestName(int period)
    {
        var bestNote = 0;
        var bestDistance = double.MaxValue;
        for (var note = 0; note < PeriodsPerFineTune; note++)
        {
            var distance = Math.Abs(Math.Log((double) period / SongConstants.ProTrackerPeriods[FineTuneZeroBlock * PeriodsPerFineTune + note]));
            if (distance < bestDistance)
            {
                bestDistance = distance;
                bestNote = note;
            }
        }

        return NameOfNote(bestNote);
    }

    /// <summary>
    ///     Název noty podle pořadí v bloku: první oktáva bloku (3424 a níž) je pod rozsahem ProTrackeru a ukazuje se
    ///     s oktávou „-“, druhá je oktáva 0 (1712 = C-0), třetí oktáva 1 (856 = C-1).
    /// </summary>
    private static string NameOfNote(int noteInBlock)
    {
        var octave = noteInBlock / 12 - 1;
        var octaveText = octave < 0
            ? "-"
            : octave.ToString();
        return NamesInOctave[noteInBlock % 12] + octaveText;
    }
}
