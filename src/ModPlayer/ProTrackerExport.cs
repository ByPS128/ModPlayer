using System.Buffers.Binary;
using System.Text;
using ModPlayer.Models;
using ModPlayer.SongLoaders;

namespace ModPlayer;

public sealed class ProTrackerExport
{
    private readonly Song song;
    private readonly Instrument[] instruments;

    public ProTrackerExport(Song song)
    {
        if (song.SourceFormat != UnicLoader.FormatName)
        {
            throw new NotSupportedException("Export requires a Laxity Tracker song.");
        }

        this.song = song;
        // E5x can change tuning during playback. Keep the original headers and share the PCM data.
        instruments = song.Instruments.Skip(1).Select(instrument => instrument with { }).ToArray();
    }

    public void Save(string path, bool overwrite = false)
    {
        using var output = new MemoryStream();
        WriteText(output, song.Name ?? Path.GetFileNameWithoutExtension(song.SourceFileName) ?? "", 20);
        using var samples = new MemoryStream();
        foreach (var instrument in instruments)
        {
            WriteInstrument(output, samples, instrument);
        }

        output.WriteByte(checked((byte)song.Length));
        output.WriteByte(127);
        foreach (var order in song.Orders)
        {
            output.WriteByte(checked((byte)order));
        }

        output.Write("M.K."u8);
        foreach (var pattern in song.Patterns)
        {
            foreach (var row in pattern.Row)
            {
                foreach (var note in row.Note)
                {
                    WriteNote(output, note);
                }
            }
        }

        samples.WriteTo(output);
        var temporary = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!, Path.GetRandomFileName());
        var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        try
        {
            using (file)
            {
                output.WriteTo(file);
            }

            File.Move(temporary, path, overwrite);
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    private static void WriteInstrument(Stream header, Stream samples, Instrument instrument)
    {
        var length = instrument.Length;
        var start = instrument.LoopStart;
        var repeat = instrument.LoopLength;
        samples.Write(instrument.Data.AsSpan(0, length));
        if (repeat <= 2 || length == 0)
        {
            start = 0;
            repeat = 2;
        }
        else
        {
            repeat = Math.Min(repeat, length - start);
            if (repeat <= 2)
            {
                throw new InvalidDataException("Loop is outside the sample.");
            }

            // MOD players may end the first pass at loop end. Put a copy of the repeat after the full attack.
            if (start + repeat < length)
            {
                samples.Write(instrument.Data, start, repeat);
                start = length;
                length += repeat;
            }
        }

        WriteText(header, instrument.Name, 22);
        WriteWordLength(header, length);
        header.WriteByte((byte)(instrument.FineTune & 15));
        header.WriteByte((byte)instrument.Volume);
        WriteWordLength(header, start);
        WriteWordLength(header, repeat);
    }

    private static void WriteWordLength(Stream output, int bytes)
    {
        if ((bytes & 1) != 0 || bytes / 2 > ushort.MaxValue)
        {
            throw new InvalidDataException("Sample exceeds the ProTracker MOD length limit.");
        }

        Span<byte> word = stackalloc byte[2];
        BinaryPrimitives.WriteUInt16BigEndian(word, (ushort)(bytes / 2));
        output.Write(word);
    }

    private static void WriteText(Stream output, string text, int length)
    {
        var field = new byte[length];
        Encoding.ASCII.GetBytes(text.AsSpan(0, Math.Min(text.Length, length)), field);
        output.Write(field);
    }

    private static void WriteNote(Stream output, NoteData note)
    {
        var period = Math.Max(0, note.Period);
        var parameter = note.EffectParameters;
        if (note.Effect == 13)
        {
            parameter = parameter / 10 * 16 + parameter % 10;
        }

        output.WriteByte((byte)((note.InstrumentNumber & 16) | (period >> 8)));
        output.WriteByte((byte)period);
        output.WriteByte((byte)((note.InstrumentNumber << 4) | note.Effect));
        output.WriteByte((byte)parameter);
    }
}
