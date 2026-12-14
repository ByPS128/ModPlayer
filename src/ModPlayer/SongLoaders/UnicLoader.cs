using System.Text;
using ModPlayer.Models;

namespace ModPlayer.SongLoaders;

/// <summary>
///     UNIC Tracker 2 - Created by Anders E. Hansen (Laxity / Kefrens) 1991-1993.
///     Sometimes called UNIC Tracker 2, a module packer created by Anders Emil Hansen (Laxity), used in Kefrens demos.
/// </summary>
public sealed class UnicLoader : Loaderbase, ISongLoader
{
    public const string FormatName = "Laxity Tracker (Kefrens)";

    // Frequency table for UNIC format.
    // 5 octaves
    // UNIC Tracker does not store periods in the music file, but only indey do
    // frequency tables. That's why I have a conversion table here that is already
    // compatible with ProTracker frequency table.
    private static ushort[] UnicPeriods { get; } = new ushort[61]
    {
        0,
        856, 808, 762, 720, 678, 640, 604, 570, 538, 508, 480, 453, // C-1 až B-1
        428, 404, 381, 360, 339, 320, 302, 285, 269, 254, 240, 226, // C-2 až B-2
        214, 202, 190, 180, 170, 160, 151, 143, 135, 127, 120, 113, // C-3 až B-3
        107, 101, 95, 90, 85, 80, 75, 71, 67, 63, 60, 56, // C-4 až B-4
        53, 50, 47, 45, 42, 40, 37, 35, 33, 31, 30, 28 // C-5 až B-5
    };

    private const int InstrumentsInFile = 31;
    private const int InstrumentHeaderSize = 30;
    private const int OrdersInFile = 128;
    private const int SongLengthOffset = InstrumentsInFile * InstrumentHeaderSize;
    private const int OrdersOffset = SongLengthOffset + 2;
    private const int PatternsOffset = OrdersOffset + OrdersInFile;
    private const int PatternSize = 64 * 4 * 3;

    /// <summary>
    ///     UNIC Tracker 2 nemá v souboru značku formátu, pozná se podle struktury: délka skladby 1 až 128, hlasitosti
    ///     nástrojů nejvýš 64, smyčky uvnitř nástrojů, čísla not v rozsahu tabulky period a velikost souboru pokryje
    ///     hlavičku, všechny patterny i data nástrojů. Skutečné soubory UNIC to splní přesně, cizí formáty (XM, S3M,
    ///     PTM) to poruší, takže je SongLoader odmítne místo skládání šumu z cizích dat.
    /// </summary>
    public override bool CanHandle(Span<byte> songData)
    {
        if (songData.Length < PatternsOffset)
        {
            return false;
        }

        var songLength = songData[SongLengthOffset];
        if (songLength == 0 || songLength > OrdersInFile)
        {
            return false;
        }

        long instrumentsDataLength = 0;
        for (var instrument = 0; instrument < InstrumentsInFile; instrument++)
        {
            var index = instrument * InstrumentHeaderSize + 22;
            var length = ReadAmigaWord(songData, ref index);
            index++; // nepoužitý bajt
            var volume = songData[index++];
            var loopStart = ReadAmigaWord(songData, ref index);
            var loopLength = ReadAmigaWord(songData, ref index);

            // Nástroj bez smyčky má délku smyčky 2 bajty, proto rezerva 2.
            if (volume > SongConstants.VolumeMax || (length > 0 && loopStart + loopLength > length + 2))
            {
                return false;
            }

            instrumentsDataLength += length;
        }

        var patternsCount = 0;
        for (var order = 0; order < OrdersInFile; order++)
        {
            patternsCount = Math.Max(patternsCount, songData[OrdersOffset + order] + 1);
        }

        if (PatternsOffset + (long) patternsCount * PatternSize + instrumentsDataLength > songData.Length)
        {
            return false;
        }

        // První bajt každé noty: horní bit je nepoužitý, dolních 6 bitů je číslo noty do tabulky UnicPeriods.
        for (var note = PatternsOffset; note < PatternsOffset + patternsCount * PatternSize; note += 3)
        {
            if ((songData[note] & 0x80) != 0 || (songData[note] & 0x3F) >= UnicPeriods.Length)
            {
                return false;
            }
        }

        return true;
    }

    public override Song Load(Span<byte> songData)
    {
        if (CanHandle(songData) is false)
        {
            throw new ApplicationException("Unsupported UNIC file format.");
        }

        var index = 0;
        // song.Name = Encoding.ASCII.GetString(songData.Slice(index, 20));
        // index += 20;

        song.TrackData = new TrackData[song.NumberOfTracks];
        SetupBasicProperties();
        SetupChannels();
        ParseInstruments(songData, ref index);
        ReadSongData(songData, ref index);
        //index++; // Skip over this byte, it's no longer used
        ParsePatterns(songData, ref index);
        LoadInstruments(songData, index);

        return song;
    }

    private void SetupChannels()
    {
        song.Channels = new ChannelData[song.NumberOfTracks];
        for (var i = 0; i < song.NumberOfTracks; i++)
        {
            song.Channels[i] = new ChannelData();
        }
    }

    private void SetupBasicProperties()
    {
        song.SourceFormat = FormatName;
        song.Timing = EffectTiming.Laxity;
        song.NumberOfTracks = 4;
        song.RowsPerPattern = 64;
        song.InstrumentsCount = 32;
        song.OrdersCount = 128;
    }

    private void ParseInstruments(Span<byte> songData, ref int index)
    {
        // Read in all the instrument headers - instrument #0 is ignored !
        song.Instruments = new Instrument[song.InstrumentsCount];
        // Initialize instrument #0 as empty to prevent null reference
        song.Instruments[0] = new Instrument { Data = Array.Empty<byte>(), Length = 0 };
        for (var i = 1; i < song.InstrumentsCount; i++)
        {
            // Read the instrument name
            song.Instruments[i] = new Instrument();
            song.Instruments[i].Name = Encoding.ASCII.GetString(songData.Slice(index, 20));
            index += 20;

            // Read remaining info about instrument
            song.Instruments[i].FineTune = -((short) ReadAmigaWord(songData, ref index) / 2);
            song.Instruments[i].Length = ReadAmigaWord(songData, ref index);
            index++; // Skip one useless byte
            // Hlasitost nad 64 sem neprojde, takový soubor CanHandle odmítne.
            song.Instruments[i].Volume = songData[index++];
            song.Instruments[i].LoopStart = ReadAmigaWord(songData, ref index);
            song.Instruments[i].LoopLength = ReadAmigaWord(songData, ref index);
            var instrument = song.Instruments[i];
            // Desert Dream $0F08..$0F16: repeat offset in four-byte units, length in words.
            // Retain the word offset for variants where the larger offset would exceed the sample.
            if (instrument.LoopLength > 2 && 2 * instrument.LoopStart + instrument.LoopLength <= instrument.Length)
            {
                instrument.LoopStart *= 2;
            }

            instrument.PlayFullSampleBeforeLoop = true;
            instrument.LoopEnd = instrument.LoopStart + instrument.LoopLength;

            // Fix loop end in case it goes too far
            if (song.Instruments[i].LoopEnd > song.Instruments[i].Length)
            {
                song.Instruments[i].LoopEnd = song.Instruments[i].Length;
            }
        }
    }

    private void ReadSongData(Span<byte> modFileDataSpan, ref int index)
    {
        // Read in song data
        song.Length = modFileDataSpan[index++];
        index++; // Skip over this byte, it's no longer used
        song.PatternsCount = 0;
        song.Orders = new int[song.OrdersCount];
        for (var i = 0; i < song.OrdersCount; i++)
        {
            song.Orders[i] = modFileDataSpan[index++];
            song.PatternsCount = Math.Max(song.PatternsCount, song.Orders[i]);
        }

        song.PatternsCount++;
    }

    private void ParsePatterns(Span<byte> modFileDataSpan, ref int index)
    {
        // Load in the pattern data
        song.Patterns = new Pattern[song.PatternsCount];
        for (var pattern = 0; pattern < song.PatternsCount; pattern++)
        {
            // Set the number of rows for this pattern, for mods it's always 64
            song.Patterns[pattern] = new Pattern();
            song.Patterns[pattern].Row = new RowData[song.RowsPerPattern];

            // Loop through each row
            for (var row = 0; row < song.RowsPerPattern; row++)
            {
                // Set the number of notes for this pattern
                song.Patterns[pattern].Row[row] = new RowData();
                song.Patterns[pattern].Row[row].Note = new NoteData[song.NumberOfTracks];

                ParseRowNotes(modFileDataSpan, song.Patterns[pattern].Row[row].Note, ref index);
            }
        }
    }

    protected void ParseRowNotes(Span<byte> modFileDataSpan, NoteData[] notes, ref int index)
    {
        // Loop through each note
        for (var note = 0; note < song.NumberOfTracks; note++)
        {
            notes[note] = ParseTrackNote(modFileDataSpan, ref index);
        }
    }

    protected NoteData ParseTrackNote(Span<byte> modFileDataSpan, ref int index)
    {
        // Rozpis bitů je zarovnaný do sloupců, formátovač s ním nesmí hýbat.
        // @formatter:off
        /* Source: http://membres.multimania.fr/asle/AMPD_src/UNIC_Tracker2.html
                Sample number
                 /         | \
                |  b0      |  | b1        b2
                0000 0000  0000 0000  0000 0000
                | \     /       \  /  \       /
                | relative     effect   effect
                |  note                 value
                | number
                |
                \
               unused
        */
        // @formatter:on

        var noteData = new NoteData
        {
            PeriodIndex = -1,
            Period = -1
        };

        // Get the 3 bytes for this note
        int b0 = modFileDataSpan[index++];
        int b1 = modFileDataSpan[index++];
        int b2 = modFileDataSpan[index++];

        // hodnota hex: $80 $40 $20 $10  $08 $04 $02 $01
        // hodnota dec: 128 064 032 016  008 004 002 001
        // bit:           8   7   6   5    4   3   2   1

        // Parsuji zakodovana data kanalu.
        noteData.InstrumentNumber = ((b0 & 0x40) >> 2) | ((b1 & 0xF0) >> 4);
        // noteData.InstrumentNumber = 8;
        // if (noteData.InstrumentNumber == 5)
        // {
        //     noteData.InstrumentNumber = 0;
        // }

        // Kontrola, jestli neni v paternu instrument, ktery je mimo rozsah.
        // To se stane, kdyz se ulozi XM jako MOD. XM ma az 64 instrumentu, ale unic jen 32
        if (noteData.InstrumentNumber > song.InstrumentsCount)
        {
            noteData.PeriodIndex = -1;
        }
        else
        {
            var period = b0 & 0x3F;
            // Perioda v pojetí UNIC není forekvence, ale index ukazující do tabulky s frekvencemi.
            // To je uplně obráceně, než jak to má MOD, ale také UNIC ušetřil 1 bajt na kanálu.
            // Pro Amaigy to mohlo být zajímavé, zejména když se k distribuci používaly
            //  diskety single density s kapacitou 720KB
            if (period > 0)
            {
                if (period >= UnicPeriods.Length)
                {
                }

                noteData.Period = UnicPeriods[period];
                // Original replay table at $138c. Extended UNIC notes use the normal period lookup.
                noteData.LaxityTuningStep = period switch
                {
                    <= 2 => 6,
                    <= 5 => 5,
                    <= 9 => 4,
                    <= 14 => 3,
                    <= 21 => 2,
                    <= 36 => 1,
                    _ => 0
                };
                // Index na skokovou tabulku ale použiju už tu pro MOD, protože v
                //  mixéru již nechci řešit rozdílné formáty.
                if (SongConstants.PeriodsIndex.TryGetValue(noteData.Period, out var periodIndex))
                {
                    noteData.PeriodIndex = periodIndex;
                }
                else
                {
                    // Neznámá perioda, nebudu jí vůbec hrát.
                    // Knihovna nepíše do konzole aplikace (konzolové UI by to rozbilo); hlášení vidí jen debugger.
                    System.Diagnostics.Debug.WriteLine($"Period {period} not found in the index.");
                    noteData.PeriodIndex = -1;
                }
            }

            // Jaký efekt se bude používat?
            noteData.Effect = b1 & 0x0F;
            // Oba parametry dohromady dávají bajt, to se občas používá.
            if (noteData.Effect == 0xD)
            {
                // Laxity stores a binary row number; the shared model uses ProTracker decimal digits.
                b2 = b2 < 64
                    ? b2 / 10 * 16 + b2 % 10
                    : 0;
            }

            noteData.EffectParameters = b2;
            // Někdy ale se tento bajt rozdělí na horní a dolní 4 bity a pak získám parametry x a y.
            noteData.EffectParameterX = b2 >> 4; // Vyčtu paramet x.
            noteData.EffectParameterY = b2 & 0x0F; // Vyčtu paramet y.
        }

        return noteData;
    }

    private void LoadInstruments(Span<byte> modFileDataSpan, int index)
    {
        // Load in the instrument data
        for (var i = 1; i < song.InstrumentsCount; i++)
        {
            if (song.Instruments[i].Length == 0)
            {
                continue;
            }

            var sourceSpan = modFileDataSpan.Slice(index, song.Instruments[i].Length);
            var instrumentRawData = new byte[song.Instruments[i].Length + 1]; // Allocate extra byte for anti-aliasing
            sourceSpan.CopyTo(instrumentRawData);
            instrumentRawData[song.Instruments[i].Length] = instrumentRawData[song.Instruments[i].Length - 1];
            song.Instruments[i].Data = instrumentRawData; // Assign the processed data back to the instrument

            // for (var j = 0; j < song.Instruments[i].Length - 2; j++)
            // {
            //     // Invert the instrument samples
            //     song.Instruments[i].Data[j] = (byte) (song.Instruments[i].Data[j] ^ 0x80);
            // }

            // Correct the loop end if needed.
            if (song.Instruments[i].LoopEnd > song.Instruments[i].Length)
            {
                song.Instruments[i].LoopEnd = song.Instruments[i].Length;
            }

            index += song.Instruments[i].Length;
        }
    }
}
