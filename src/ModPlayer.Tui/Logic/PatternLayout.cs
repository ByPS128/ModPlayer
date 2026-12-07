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
///     Stav smyček E6x každého kanálu pro náhled: řádek, kam se smyčka vrací, a kolikrát ještě (-1 = neběží).
///     Náhled ho mění stejně jako přehrávač, proto je to kopie stavu ze snímku.
/// </summary>
internal sealed class LoopState
{
    public LoopState(int tracks)
    {
        Rows = new int[tracks];
        Counts = Enumerable.Repeat(-1, tracks).ToArray();
    }

    public LoopState(IReadOnlyList<ChannelSnapshot> channels)
    {
        Rows = channels.Select(channel => channel.LoopRow).ToArray();
        Counts = channels.Select(channel => channel.LoopCount).ToArray();
    }

    public int[] Rows { get; }

    public int[] Counts { get; }
}

/// <summary>
///     Které řádky ukázat kolem hraného řádku. Plynulý styl (rozhodnutí R38, podle Open Cubic Playeru) ukazuje nahoře
///     řádky, které opravdu hrály (historie z přehrávače, R41), a dole to, co zazní: začne pozicí, kterou spočítal
///     přehrávač, a dál odehraje skoky Bxx a Dxx, zpoždění patternu EEx a smyčky E6x i s počítáním (R39, R40).
/// </summary>
internal static class PatternLayout
{
    /// <summary>
    ///     Řádky shora dolů: <paramref name="linesAbove" /> nad hraným řádkem, hraný řádek a
    ///     <paramref name="linesBelow" /> pod ním. Null je prázdný řádek (mimo pattern v klasickém stylu, před
    ///     začátkem historie v plynulém). Bez snímku se kreslí začátek skladby.
    /// </summary>
    public static IReadOnlyList<PatternLine?> Build(
        Song song,
        PlaybackSnapshot? snapshot,
        int linesAbove,
        int linesBelow,
        PatternViewMode mode)
    {
        var order = snapshot?.Order ?? 0;
        var row = snapshot?.Row ?? 0;
        var positions = new (int Order, int Row)?[linesAbove + 1 + linesBelow];
        positions[linesAbove] = (order, row);
        if (mode == PatternViewMode.Classic)
        {
            for (var offset = -linesAbove; offset <= linesBelow; offset++)
            {
                var classicRow = row + offset;
                positions[linesAbove + offset] = classicRow >= 0 && classicRow < song.RowsPerPattern
                    ? (order, classicRow)
                    : null;
            }
        }
        else
        {
            var history = snapshot?.History ?? Array.Empty<PlayedRow>();
            for (var line = 0; line < linesAbove; line++)
            {
                var index = history.Count - (linesAbove - line);
                positions[line] = index >= 0
                    ? (history[index].Order, history[index].Row)
                    : null;
            }

            var loops = snapshot is null
                ? new LoopState(song.NumberOfTracks)
                : new LoopState(snapshot.Channels);
            var next = snapshot is null
                ? NextPosition(song, order, row, loops)
                : (snapshot.NextOrder, snapshot.NextRow);
            for (var line = linesAbove + 1; line < positions.Length; line++)
            {
                positions[line] = next;
                next = NextPosition(song, next.Item1, next.Item2, loops);
            }
        }

        var lines = new PatternLine?[positions.Length];
        for (var line = 0; line < positions.Length; line++)
        {
            if (positions[line] is not { } position)
            {
                continue;
            }

            // Značka patří řádku 00 každého patternu (jako v Open Cubic Playeru) a cíli skoku nebo smyčky, který
            // nenavazuje na řádek nad sebou; bez ní by nebylo vidět, kde přehrávání pokračuje.
            var isJumpTarget = line > 0
                               && positions[line - 1] is { } above
                               && (above.Order != position.Order || above.Row + 1 != position.Row);
            var isJunction = mode == PatternViewMode.Sticky && (position.Row == 0 || isJumpTarget);
            lines[line] = new PatternLine(
                position.Order,
                song.Orders[position.Order],
                position.Row,
                line == linesAbove,
                isJunction);
        }

        return lines;
    }

    /// <summary>
    ///     Pozice, která zazní po řádku (order, row), se smyčkami ve výchozím stavu (začátek 0, neběží).
    /// </summary>
    public static (int Order, int Row) NextPosition(Song song, int order, int row)
    {
        return NextPosition(song, order, row, new LoopState(song.NumberOfTracks));
    }

    /// <summary>
    ///     Pozice, která zazní po řádku (order, row): další řádek, návrat smyčky E6x, nebo cíl skoku Bxx a Dxx podle
    ///     ProTrackeru (Bxx dá order, Dxx řádek, obojí na jednom řádku se sečte). Se zpožděním patternu EEx na řádku
    ///     skoku se cílový řádek přeskočí. Za posledním orderem pokračuje první. Stav smyček se mění jako v přehrávači
    ///     (<c>ModPlay.UpdateRow</c>, case <c>0x0E/0x6</c>).
    /// </summary>
    public static (int Order, int Row) NextPosition(Song song, int order, int row, LoopState loops)
    {
        int? jumpOrder = null;
        int? breakRow = null;
        int? loopRow = null;
        var patternDelay = false;
        var notes = song.Patterns[song.Orders[order]].Row[row].Note;
        for (var track = 0; track < notes.Length; track++)
        {
            var note = notes[track];
            switch (note.Effect)
            {
                case 0x0B:
                    jumpOrder = note.EffectParameters;
                    break;
                case 0x0D:
                    var target = note.EffectParameterX * 10 + note.EffectParameterY;
                    breakRow = target < song.RowsPerPattern
                        ? target
                        : 0;
                    break;
                case 0x0E when note.EffectParameterX == 0x0E && note.EffectParameterY > 0:
                    patternDelay = true;
                    break;
                case 0x0E when note.EffectParameterX == 0x06 && track < loops.Rows.Length:
                    loopRow = UpdateLoop(loops, track, row, note.EffectParameterY) ?? loopRow;
                    break;
            }
        }

        // Návrat smyčky má přednost před skokem na stejném řádku (zjednodušení; přehrávač to řeší po kanálech).
        if (loopRow is { } loopTarget)
        {
            return (order, loopTarget);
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
        return patternDelay
            ? Advance(song, nextOrder, nextRow)
            : (nextOrder, nextRow);
    }

    /// <summary>
    ///     E6x na kanálu: E60 si zapamatuje začátek (jen když smyčka neběží), E6y nastaví počet a dokud nedojde,
    ///     vrací se na začátek. Vrátí řádek návratu, nebo null.
    /// </summary>
    private static int? UpdateLoop(LoopState loops, int track, int row, int count)
    {
        if (count == 0)
        {
            if (loops.Counts[track] < 0)
            {
                loops.Rows[track] = row;
            }

            return null;
        }

        if (loops.Rows[track] < 0)
        {
            return null;
        }

        if (loops.Counts[track] < 0)
        {
            loops.Counts[track] = count;
        }

        if (loops.Counts[track] > 0)
        {
            loops.Counts[track]--;
            return loops.Rows[track];
        }

        loops.Counts[track] = -1;
        return null;
    }

    private static (int Order, int Row) Advance(Song song, int order, int row)
    {
        if (row + 1 < song.RowsPerPattern)
        {
            return (order, row + 1);
        }

        return (order + 1 < song.Length ? order + 1 : 0, 0);
    }
}
