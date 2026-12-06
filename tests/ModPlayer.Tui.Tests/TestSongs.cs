using ModPlayer.Models;

namespace ModPlayer.Tui.Tests;

/// <summary>
///     Skladby pro testy UI složené v paměti: jeden prázdný pattern hraný na všech pozicích.
/// </summary>
internal static class TestSongs
{
    public static Song Create(int orders = 3, int tracks = 4)
    {
        var rows = Enumerable.Range(0, 64)
            .Select(_ => new RowData { Note = Enumerable.Range(0, tracks).Select(_ => new NoteData { Period = -1, PeriodIndex = -1 }).ToArray() })
            .ToArray();

        return new Song
        {
            Mark = "M.K.",
            Name = "test song",
            SourceFormat = "Test",
            NumberOfTracks = tracks,
            RowsPerPattern = 64,
            InstrumentsCount = 32,
            OrdersCount = 128,
            TrackData = Array.Empty<TrackData>(),
            Channels = Enumerable.Range(0, tracks).Select(_ => new ChannelData()).ToArray(),
            Instruments = Enumerable.Range(0, 32).Select(_ => new Instrument { Name = string.Empty, Data = Array.Empty<byte>() }).ToArray(),
            Length = orders,
            PatternsCount = 1,
            Orders = new int[128],
            Patterns = new[] { new Pattern { Row = rows } }
        };
    }

    /// <summary>
    ///     Skladba s pořadím patternů podle <paramref name="orders" />; každý pattern je samostatný a prázdný.
    /// </summary>
    public static Song WithOrders(params int[] orders)
    {
        var song = Create(orders.Length);
        song.Patterns = Enumerable.Range(0, orders.Max() + 1).Select(_ => EmptyPattern(song.NumberOfTracks)).ToArray();
        song.PatternsCount = song.Patterns.Length;
        orders.CopyTo(song.Orders, 0);
        return song;
    }

    /// <summary>
    ///     Zapíše efekt do buňky patternu (parametr jako v MOD souboru, X a Y se dopočítají).
    /// </summary>
    public static Song WithEffect(this Song song, int pattern, int row, int track, int effect, int parameter)
    {
        var note = song.Patterns[pattern].Row[row].Note[track];
        note.Effect = effect;
        note.EffectParameters = parameter;
        note.EffectParameterX = parameter >> 4;
        note.EffectParameterY = parameter & 0x0F;
        return song;
    }

    private static Pattern EmptyPattern(int tracks)
    {
        return new Pattern
        {
            Row = Enumerable.Range(0, 64)
                .Select(_ => new RowData { Note = Enumerable.Range(0, tracks).Select(_ => new NoteData { Period = -1, PeriodIndex = -1 }).ToArray() })
                .ToArray()
        };
    }
}
