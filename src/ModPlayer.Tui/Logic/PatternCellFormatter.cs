using ModPlayer.Models;

namespace ModPlayer.Tui.Logic;

/// <summary>
///     Text buňky patternu ve tvaru „C-2 01 C40“: nota, nástroj (šestnáctkově jako v ProTrackeru) a efekt
///     s parametrem. Prázdné části jsou tečky, nota bez periody pomlčky.
/// </summary>
internal static class PatternCellFormatter
{
    public const int CellWidth = 10;

    public static string Format(NoteData note)
    {
        var instrument = note.InstrumentNumber > 0
            ? note.InstrumentNumber.ToString("X2")
            : "..";
        var effect = note.Effect == 0 && note.EffectParameters == 0
            ? "..."
            : $"{note.Effect:X1}{note.EffectParameters:X2}";
        return $"{NoteNames.FromPeriod(note.Period)} {instrument} {effect}";
    }
}
