using ModPlayer.Models;

namespace ModPlayer.Tests.TestData;

/// <summary>
///     Skládá skladbu ve formátu ProTracker (64 řádků, 32 nástrojů, 128 pozic) přímo v paměti, bez souboru a loaderu.
///     Prázdné noty mají periodu i index periody -1 a data nástroje mají na konci bajt navíc, stejně jako u loaderů.
/// </summary>
internal sealed class SongBuilder
{
    private const int RowsPerPattern = 64;
    private const int InstrumentsCount = 32;
    private const int OrdersCount = 128;

    private readonly int numberOfTracks;
    private readonly Instrument[] instruments = new Instrument[InstrumentsCount];
    private readonly List<Pattern> patterns = new();
    private int[]? orders;

    public SongBuilder(int numberOfTracks = 4)
    {
        this.numberOfTracks = numberOfTracks;
        for (var i = 0; i < InstrumentsCount; i++)
        {
            instruments[i] = new Instrument { Name = string.Empty, Data = Array.Empty<byte>() };
        }
    }

    /// <summary>
    ///     Přidá nástroj. Vzorky jsou 8bitové se znaménkem jako v MOD souboru; smyčka s délkou 0 znamená bez smyčky.
    /// </summary>
    public SongBuilder WithInstrument(int number, byte[] data, int volume = 64, int loopStart = 0, int loopLength = 0)
    {
        instruments[number] = new Instrument
        {
            Name = $"instrument {number}",
            Length = data.Length,
            Volume = volume,
            LoopStart = loopStart,
            LoopLength = loopLength,
            LoopEnd = loopStart + loopLength,
            Data = data.Append(data[^1]).ToArray()
        };

        return this;
    }

    /// <summary>
    ///     Zapíše notu nebo efekt. Perioda 0 znamená „bez noty“, nástroj 0 „bez změny nástroje“.
    /// </summary>
    public SongBuilder WithNote(
        int row,
        int track,
        int period = 0,
        int instrument = 0,
        int effect = 0,
        int parameter = 0,
        int pattern = 0)
    {
        var note = GetPattern(pattern).Row[row].Note[track];
        if (period > 0)
        {
            note.Period = period;
            note.PeriodIndex = SongConstants.PeriodsIndex.TryGetValue(period, out var periodIndex)
                ? periodIndex
                : -1;
        }

        note.InstrumentNumber = instrument;
        note.Effect = effect;
        note.EffectParameters = parameter;
        note.EffectParameterX = parameter >> 4;
        note.EffectParameterY = parameter & 0x0F;

        return this;
    }

    /// <summary>
    ///     Nastaví pořadí patternů. Bez volání se hrají všechny patterny jednou za sebou.
    /// </summary>
    public SongBuilder WithOrders(params int[] orders)
    {
        this.orders = orders;
        return this;
    }

    public Song Build()
    {
        var orders = this.orders ?? Enumerable.Range(0, Math.Max(1, patterns.Count)).ToArray();
        foreach (var pattern in orders)
        {
            GetPattern(pattern);
        }

        var allOrders = new int[OrdersCount];
        orders.CopyTo(allOrders, 0);

        return new Song
        {
            Mark = "M.K.",
            Name = "test song",
            SourceFormat = "Test",
            NumberOfTracks = numberOfTracks,
            RowsPerPattern = RowsPerPattern,
            InstrumentsCount = InstrumentsCount,
            OrdersCount = OrdersCount,
            TrackData = Array.Empty<TrackData>(),
            Channels = Enumerable.Range(0, numberOfTracks).Select(_ => new ChannelData()).ToArray(),
            Instruments = instruments,
            Length = orders.Length,
            PatternsCount = patterns.Count,
            Orders = allOrders,
            Patterns = patterns.ToArray()
        };
    }

    /// <summary>
    ///     Obdélníkový průběh: polovina periody +amplitude, druhá polovina -amplitude.
    /// </summary>
    public static byte[] SquareWave(int length, int wavePeriod = 32, sbyte amplitude = 100)
    {
        var data = new byte[length];
        for (var i = 0; i < length; i++)
        {
            data[i] = unchecked((byte) (i % wavePeriod < wavePeriod / 2 ? amplitude : (sbyte) -amplitude));
        }

        return data;
    }

    /// <summary>
    ///     Nástroj se všemi vzorky stejné hodnoty, vhodný pro kontrolu hlasitosti na výstupu.
    /// </summary>
    public static byte[] Constant(int length, sbyte value)
    {
        return Enumerable.Repeat(unchecked((byte) value), length).ToArray();
    }

    private Pattern GetPattern(int index)
    {
        while (patterns.Count <= index)
        {
            var rows = new RowData[RowsPerPattern];
            for (var row = 0; row < RowsPerPattern; row++)
            {
                rows[row] = new RowData
                {
                    Note = Enumerable.Range(0, numberOfTracks)
                        .Select(_ => new NoteData { Period = -1, PeriodIndex = -1 })
                        .ToArray()
                };
            }

            patterns.Add(new Pattern { Row = rows });
        }

        return patterns[index];
    }
}
