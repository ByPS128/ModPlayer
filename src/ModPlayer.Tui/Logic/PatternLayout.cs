using ModPlayer.Models;

namespace ModPlayer.Tui.Logic;

/// <summary>
///     Styl pattern view: jen hraný pattern, nebo plynulé navázání předchozího a dalšího orderu.
/// </summary>
internal enum PatternViewMode
{
    Classic,
    Sticky
}

/// <summary>
///     Jeden řádek pattern view.
/// </summary>
/// <param name="Order">Pozice v pořadí patternů.</param>
/// <param name="Pattern">Číslo patternu na té pozici.</param>
/// <param name="Row">Řádek patternu.</param>
/// <param name="IsCurrent">Právě hraný řádek.</param>
/// <param name="IsJunction">Řádek 00 patternu nebo cíl skoku v plynulém stylu; číslo řádku se kreslí červeně.</param>
internal readonly record struct PatternLine(int Order, int Pattern, int Row, bool IsCurrent, bool IsJunction);

/// <summary>
///     Které řádky ukázat kolem hraného řádku. Plynulý styl (rozhodnutí R38, podle Open Cubic Playeru) za koncem
///     patternu pokračuje tím, co opravdu zazní: sleduje skoky Bxx a Dxx i pravidlo se zpožděním patternu EEx
///     (R39). Smyčky E6x nepředvídá. Nad hraným řádkem ukazuje předchozí řádky v pořadí (kudy přehrávání opravdu
///     přišlo, náhled neví).
/// </summary>
internal static class PatternLayout
{
    /// <summary>
    ///     Řádky shora dolů: <paramref name="linesAbove" /> nad hraným řádkem, hraný řádek a
    ///     <paramref name="linesBelow" /> pod ním. Null je prázdný řádek (mimo pattern v klasickém stylu, nad
    ///     začátkem skladby v plynulém).
    /// </summary>
    public static IReadOnlyList<PatternLine?> Build(Song song, int order, int row, int linesAbove, int linesBelow, PatternViewMode mode)
    {
        var positions = new (int Order, int Row)?[linesAbove + 1 + linesBelow];
        positions[linesAbove] = (order, row);
        if (mode == PatternViewMode.Classic)
        {
            for (var offset = -linesAbove; offset <= linesBelow; offset++)
            {
                var classicRow = row + offset;
                positions[linesAbove + offset] = classicRow >= 0 && classicRow < song.RowsPerPattern ? (order, classicRow) : null;
            }
        }
        else
        {
            var current = ((int Order, int Row)?) (order, row);
            for (var line = linesAbove - 1; line >= 0; line--)
            {
                current = current is { } position ? PreviousPosition(song, position.Order, position.Row) : null;
                positions[line] = current;
            }

            var next = (order, row);
            for (var line = linesAbove + 1; line < positions.Length; line++)
            {
                next = NextPosition(song, next.order, next.row);
                positions[line] = next;
            }
        }

        var lines = new PatternLine?[positions.Length];
        for (var line = 0; line < positions.Length; line++)
        {
            if (positions[line] is not { } position)
            {
                continue;
            }

            // Značka patří řádku 00 každého patternu (jako v Open Cubic Playeru) a cíli skoku, který nenavazuje na
            // řádek nad sebou; bez ní by v náhledu nebylo vidět, kde skok pokračuje.
            var isJumpTarget = line > 0
                               && positions[line - 1] is { } above
                               && (above.Order != position.Order || above.Row + 1 != position.Row);
            var isJunction = mode == PatternViewMode.Sticky && (position.Row == 0 || isJumpTarget);
            lines[line] = new PatternLine(position.Order, song.Orders[position.Order], position.Row, line == linesAbove, isJunction);
        }

        return lines;
    }

    /// <summary>
    ///     Pozice, která zazní po řádku (order, row): další řádek, nebo cíl skoku Bxx a Dxx podle ProTrackeru (Bxx dá
    ///     order, Dxx řádek, obojí na jednom řádku se sečte). Se zpožděním patternu EEx na řádku skoku se cílový řádek
    ///     přeskočí. Za posledním orderem pokračuje první.
    /// </summary>
    public static (int Order, int Row) NextPosition(Song song, int order, int row)
    {
        int? jumpOrder = null;
        int? breakRow = null;
        var patternDelay = false;
        foreach (var note in song.Patterns[song.Orders[order]].Row[row].Note)
        {
            switch (note.Effect)
            {
                case 0x0B:
                    jumpOrder = note.EffectParameters;
                    break;
                case 0x0D:
                    var target = note.EffectParameterX * 10 + note.EffectParameterY;
                    breakRow = target < song.RowsPerPattern ? target : 0;
                    break;
                case 0x0E when note.EffectParameterX == 0x0E && note.EffectParameterY > 0:
                    patternDelay = true;
                    break;
            }
        }

        if (jumpOrder is null && breakRow is null)
        {
            return Advance(song, order, row);
        }

        var nextOrder = jumpOrder ?? order + 1;
        if (nextOrder >= song.Length)
        {
            nextOrder = 0;
        }

        var nextRow = breakRow ?? 0;
        return patternDelay ? Advance(song, nextOrder, nextRow) : (nextOrder, nextRow);
    }

    private static (int Order, int Row) Advance(Song song, int order, int row)
    {
        if (row + 1 < song.RowsPerPattern)
        {
            return (order, row + 1);
        }

        return (order + 1 < song.Length ? order + 1 : 0, 0);
    }

    private static (int Order, int Row)? PreviousPosition(Song song, int order, int row)
    {
        if (row > 0)
        {
            return (order, row - 1);
        }

        return order > 0 ? (order - 1, song.RowsPerPattern - 1) : null;
    }
}
