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
}
