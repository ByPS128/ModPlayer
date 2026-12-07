using System.Text;

namespace ModPlayer.Tests.TestData;

/// <summary>
///     Skládá bajty MOD souboru (31 nástrojů, značka na offsetu 1080) pro testy loaderů. Skladba má jeden pattern
///     a na řádku 0 první stopy hraje nástroj 1 notu s periodou 428.
/// </summary>
internal static class ModFileBuilder
{
    public static byte[] Create(
        string name = "test song",
        string mark = "M.K.",
        int numberOfTracks = 4,
        byte instrumentVolume = 64,
        int instrumentLength = 64,
        int period = 428)
    {
        var file = new List<byte>();
        file.AddRange(FixedAscii(name, 20));

        for (var instrument = 1; instrument <= 31; instrument++)
        {
            var length = instrument == 1
                ? instrumentLength
                : 0;
            file.AddRange(FixedAscii($"instrument {instrument}", 22));
            file.AddRange(AmigaWord(length / 2));
            file.Add(0); // finetune
            file.Add(instrument == 1 ? instrumentVolume : (byte) 0);
            file.AddRange(AmigaWord(0)); // začátek smyčky
            file.AddRange(AmigaWord(1)); // délka smyčky 1 slovo = bez smyčky
        }

        file.Add(1); // délka skladby
        file.Add(0x7F); // restart, ProTracker ho nepoužívá
        file.AddRange(new byte[128]); // pořadí patternů: jen pattern 0
        file.AddRange(Encoding.ASCII.GetBytes(mark));

        var pattern = new byte[64 * numberOfTracks * 4];
        WriteNote(pattern, 0, period: period, instrument: 1);
        file.AddRange(pattern);

        file.AddRange(SongBuilder.SquareWave(instrumentLength));

        return file.ToArray();
    }

    private static void WriteNote(
        byte[] pattern,
        int offset,
        int period,
        int instrument,
        int effect = 0,
        int parameter = 0)
    {
        pattern[offset] = (byte) ((instrument & 0xF0) | (period >> 8));
        pattern[offset + 1] = (byte) (period & 0xFF);
        pattern[offset + 2] = (byte) (((instrument & 0x0F) << 4) | effect);
        pattern[offset + 3] = (byte) parameter;
    }

    private static byte[] AmigaWord(int value)
    {
        return new[] { (byte) (value >> 8), (byte) (value & 0xFF) };
    }

    private static byte[] FixedAscii(string text, int length)
    {
        var bytes = new byte[length];
        Encoding.ASCII.GetBytes(text, 0, Math.Min(text.Length, length), bytes, 0);
        return bytes;
    }
}
