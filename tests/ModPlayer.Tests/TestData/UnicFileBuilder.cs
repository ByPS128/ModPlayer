using System.Text;

namespace ModPlayer.Tests.TestData;

/// <summary>
///     Skládá bajty souboru UNIC Tracker 2 (bez titulku a bez značky, 31 nástrojů po 30 bajtech, noty po 3 bajtech)
///     pro testy loaderu. Skladba má jeden pattern a na řádku 0 první stopy hraje nástroj 1 notu C-2.
/// </summary>
internal static class UnicFileBuilder
{
    public const int HeaderSize = 31 * 30 + 2 + 128;
    public const int PatternSize = 64 * 4 * 3;

    public static byte[] Create(byte instrumentVolume = 64, int instrumentLength = 64, int numberOfPatterns = 1)
    {
        var file = new List<byte>();

        for (var instrument = 1; instrument <= 31; instrument++)
        {
            var length = instrument == 1
                ? instrumentLength
                : 0;
            file.AddRange(FixedAscii($"instrument {instrument}", 20));
            file.AddRange(AmigaWord(0)); // finetune
            file.AddRange(AmigaWord(length / 2));
            file.Add(0); // nepoužitý bajt
            file.Add(instrument == 1
                ? instrumentVolume
                : (byte) 0);
            file.AddRange(AmigaWord(0)); // začátek smyčky
            file.AddRange(AmigaWord(1)); // délka smyčky 1 slovo = bez smyčky
        }

        file.Add((byte) numberOfPatterns); // délka skladby
        file.Add(0x7F); // restart
        var orders = new byte[128];
        for (var i = 0; i < numberOfPatterns; i++)
        {
            orders[i] = (byte) i;
        }

        file.AddRange(orders);

        for (var pattern = 0; pattern < numberOfPatterns; pattern++)
        {
            var data = new byte[PatternSize];
            if (pattern == 0)
            {
                // nota 13 = C-2 (perioda 428), nástroj 1, bez efektu
                data[0] = 13;
                data[1] = 1 << 4;
            }

            file.AddRange(data);
        }

        file.AddRange(SongBuilder.SquareWave(instrumentLength));

        return file.ToArray();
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
