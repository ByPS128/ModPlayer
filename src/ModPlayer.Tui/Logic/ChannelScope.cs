using System.Text;

namespace ModPlayer.Tui.Logic;

/// <summary>
///     Výpočty pro zobrazení vzorků kanálu: úroveň pro VU a průběh vlny pro osciloskop z Braillova písma (znak má
///     2 × 4 body, terminál tak ukáže dvakrát jemnější vodorovné a čtyřikrát jemnější svislé rozlišení než znaky).
/// </summary>
internal static class ChannelScope
{
    private const int DotColumnsPerCell = 2;
    private const int DotRowsPerCell = 4;
    private const int BrailleBlank = 0x2800;

    // Bit bodu v Braillově znaku podle [sloupec, řádek] (Unicode, vzor U+2800).
    private static readonly int[,] DotBits =
    {
        { 0x01, 0x02, 0x04, 0x40 },
        { 0x08, 0x10, 0x20, 0x80 }
    };

    /// <summary>
    ///     Plný rozsah vzorků kanálu při dané hlavní hlasitosti: vzorek nástroje ±128 × hlasitost kanálu 64 / 64 ×
    ///     hlavní hlasitost.
    /// </summary>
    public static int FullScale(int masterVolume)
    {
        return Math.Max(1, masterVolume * 128);
    }

    /// <summary>
    ///     Špička vzorků jako podíl plného rozsahu, 0 až 1.
    /// </summary>
    public static double PeakLevel(ReadOnlySpan<short> samples, int fullScale)
    {
        var peak = 0;
        foreach (var sample in samples)
        {
            peak = Math.Max(peak, Math.Abs((int) sample));
        }

        return Math.Min(1.0, (double) peak / fullScale);
    }

    /// <summary>
    ///     Průběh vlny jako řádky Braillových znaků. Kladné vzorky jsou nahoře, ticho uprostřed; sousední body se
    ///     propojí svislou čarou, aby byla vidět i strmá vlna.
    /// </summary>
    public static string[] Render(ReadOnlySpan<short> samples, int widthInCells, int heightInCells, int fullScale)
    {
        var dotColumns = widthInCells * DotColumnsPerCell;
        var dotRows = heightInCells * DotRowsPerCell;
        var cells = new int[heightInCells, widthInCells];
        var previousRow = -1;
        for (var x = 0; x < dotColumns && samples.Length > 0; x++)
        {
            var sample = samples[(int) ((long) x * samples.Length / dotColumns)];
            var normalized = Math.Clamp((double) sample / fullScale, -1.0, 1.0);
            var row = (int) Math.Round((1.0 - normalized) / 2.0 * (dotRows - 1));
            var from = previousRow < 0
                ? row
                : Math.Min(row, previousRow);
            var to = previousRow < 0
                ? row
                : Math.Max(row, previousRow);
            for (var y = from; y <= to; y++)
            {
                cells[y / DotRowsPerCell, x / DotColumnsPerCell] |= DotBits[x % DotColumnsPerCell, y % DotRowsPerCell];
            }

            previousRow = row;
        }

        var lines = new string[heightInCells];
        for (var cellRow = 0; cellRow < heightInCells; cellRow++)
        {
            var line = new StringBuilder(widthInCells);
            for (var cellColumn = 0; cellColumn < widthInCells; cellColumn++)
            {
                line.Append((char) (BrailleBlank + cells[cellRow, cellColumn]));
            }

            lines[cellRow] = line.ToString();
        }

        return lines;
    }
}
