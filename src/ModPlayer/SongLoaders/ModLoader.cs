using System.Text;
using ModPlayer.Models;

namespace ModPlayer.SongLoaders;

public class ModLoader : Loaderbase, ISongLoader
{
    private const int MarkOffset = 1080;
    private const int HeaderSize = MarkOffset + 4;

    public override bool CanHandle(Span<byte> songData)
    {
        if (songData.Length < HeaderSize)
        {
            return false;
        }

        var modKind = Encoding.ASCII.GetString(songData[MarkOffset..HeaderSize]);
        if (modKind is not "M.K." and not "M!K!")
        {
            return false;
        }

        // UNIC 1 může mít stejnou značku, ale jeho noty zabírají tři bajty místo čtyř.
        // Stejně jako ReadSongData započítáme i vzory uvedené za koncem hraného pořadí.
        var patternCount = 0;
        foreach (var order in songData[952..MarkOffset])
        {
            patternCount = Math.Max(patternCount, order + 1);
        }

        const int patternSize = 64 * 4 * 4; // řádky × kanály × bajty na notu
        var requiredBytes = HeaderSize + patternCount * patternSize;
        for (var instrument = 0; instrument < 31; instrument++)
        {
            // Za názvem skladby je 31 hlaviček po 30 bajtech. Délka vzorku následuje po názvu nástroje.
            var lengthOffset = 20 + instrument * 30 + 22;
            requiredBytes += ReadAmigaWord(songData, ref lengthOffset);
        }

        return songData.Length >= requiredBytes;
    }

    public override Song Load(Span<byte> songData)
    {
        if (CanHandle(songData) is false)
        {
            throw new ApplicationException("Unsupported MOD file format.");
        }

        var index = 0;
        song.Mark = Encoding.ASCII.GetString(songData[MarkOffset..HeaderSize]);
        song.Name = Encoding.ASCII.GetString(songData.Slice(index, 20));
        index += 20;

        song.TrackData = new TrackData[song.NumberOfTracks];
        SetupBasicProperties();
        SetupChannels();
        ParseInstruments(songData, ref index);
        ReadSongData(songData, ref index);
        index += 4; // skip over the identifier, File format tag (M:K:, FLT4, FLT8, ...)
        ParsePatterns(songData, ref index);
        LoadInstruments(songData, index);

        return song;
    }

    protected void SetupChannels()
    {
        song.Channels = new ChannelData[song.NumberOfTracks];
        for (var i = 0; i < song.NumberOfTracks; i++)
        {
            song.Channels[i] = new ChannelData();
        }
    }

    protected virtual void SetupBasicProperties()
    {
        song.SourceFormat = "Protracker";
        song.NumberOfTracks = 4;
        song.RowsPerPattern = 64;
        song.InstrumentsCount = 32;
        song.OrdersCount = 128;
    }

    protected void ParseInstruments(Span<byte> songData, ref int index)
    {
        // Read in all the instrument headers - instrument #0 is ignored !
        song.Instruments = new Instrument[song.InstrumentsCount];
        // Initialize instrument #0 as empty to prevent null reference
        song.Instruments[0] = new Instrument { Data = Array.Empty<byte>(), Length = 0 };
        for (var i = 1; i < song.InstrumentsCount; i++)
        {
            // Read the instrument name
            song.Instruments[i] = new Instrument();
            song.Instruments[i].Name = Encoding.ASCII.GetString(songData.Slice(index, 22));
            index += 22;

            // Read remaining info about instrument
            song.Instruments[i].Length = ReadAmigaWord(songData, ref index);
            song.Instruments[i].FineTune = songData[index++] & 15;
            if (song.Instruments[i].FineTune > 7)
            {
                song.Instruments[i].FineTune -= 16;
            }

            // Hlasitost nad 64 by při přehrání indexovala mimo tabulku hlasitostí, ProTracker ji omezí na 64.
            song.Instruments[i].Volume = Math.Min((int) songData[index++], SongConstants.VolumeMax);
            song.Instruments[i].LoopStart = ReadAmigaWord(songData, ref index);
            song.Instruments[i].LoopLength = ReadAmigaWord(songData, ref index);
            song.Instruments[i].LoopEnd = song.Instruments[i].LoopStart + song.Instruments[i].LoopLength;

            // Fix loop end in case it goes too far
            if (song.Instruments[i].LoopEnd > song.Instruments[i].Length)
            {
                song.Instruments[i].LoopEnd = song.Instruments[i].Length;
            }
        }
    }

    protected void ReadSongData(Span<byte> modFileDataSpan, ref int index)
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

    protected void ParsePatterns(Span<byte> modFileDataSpan, ref int index)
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
        var noteData = new NoteData();

        // Get the 4 bytes for this note
        int b0 = modFileDataSpan[index++];
        int b1 = modFileDataSpan[index++];
        int b2 = modFileDataSpan[index++];
        int b3 = modFileDataSpan[index++];

        // Parse them
        var period = ((b0 & 0x0F) << 8) | b1;
        if (period != 0)
        {
            noteData.Period = period;
            // Běžnou notu hledá originál nejprve v základním ladění; stejná perioda může
            // být i v jiné ladicí tabulce. Finetune nástroje se přičte až při přehrávání.
            if (song.UsesProTrackerReplay && period is >= 113 and <= 856)
            {
                var start = SongConstants.NeutralBankStart;
                noteData.PeriodIndex = start + SongConstants.FindNote(period, start);
            }
            else if (SongConstants.PeriodsIndex.TryGetValue(period, out var periodIndex))
            {
                noteData.PeriodIndex = periodIndex;
            }
            else
            {
                // Knihovna nepíše do konzole aplikace (konzolové UI by to rozbilo); hlášení vidí jen debugger.
                System.Diagnostics.Debug.WriteLine($"Period {period} not found in the index.");
                noteData.PeriodIndex = -1;
            }
        }
        else
        {
            noteData.Period = -1;
            noteData.PeriodIndex = -1;
        }

        noteData.InstrumentNumber = (b0 & 0xF0) | (b2 >> 4);
        noteData.Effect = b2 & 0x0F;
        noteData.EffectParameters = b3;
        noteData.EffectParameterX = b3 >> 4;
        noteData.EffectParameterY = b3 & 0x0F;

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

            // Correct the loop end if needed.
            if (song.Instruments[i].LoopEnd > song.Instruments[i].Length)
            {
                song.Instruments[i].LoopEnd = song.Instruments[i].Length;
            }

            index += song.Instruments[i].Length;
        }
    }
}
