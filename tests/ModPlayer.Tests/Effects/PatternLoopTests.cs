using ModPlayer.Tests.TestData;

namespace ModPlayer.Tests.Effects;

public sealed class PatternLoopTests
{
    // E60 na řádku 1 označí začátek smyčky, E62 na řádku 2 ji dvakrát zopakuje: řádky 1 a 2 zazní třikrát. Platí
    // i pro úplně první smyčku na kanálu. Chrání proti počítadlu opakování, které začínalo na 0 místo -1, takže první
    // smyčka na každém kanálu se přeskočila.
    [Fact]
    public void PatternLoop_FirstLoopOnChannel_RepeatsRows()
    {
        var song = new SongBuilder()
            .WithNote(row: 0, track: 1, effect: 0xF, parameter: 1)
            .WithNote(row: 1, track: 0, effect: 0xE, parameter: 0x60)
            .WithNote(row: 2, track: 0, effect: 0xE, parameter: 0x62)
            .Build();
        var player = PlayerHarness.Prepare(song);

        var playedRows = PlayRows(player, 9);

        playedRows.Should().Equal(0, 1, 2, 1, 2, 1, 2, 3, 4);
    }

    // Druhá smyčka na témže kanálu se zopakuje stejně jako první. Chrání návrat počítadla do výchozího stavu po
    // dokončení smyčky.
    [Fact]
    public void PatternLoop_SecondLoopOnChannel_RepeatsRows()
    {
        var song = new SongBuilder()
            .WithNote(row: 0, track: 1, effect: 0xF, parameter: 1)
            .WithNote(row: 1, track: 0, effect: 0xE, parameter: 0x60)
            .WithNote(row: 2, track: 0, effect: 0xE, parameter: 0x61)
            .WithNote(row: 4, track: 0, effect: 0xE, parameter: 0x60)
            .WithNote(row: 5, track: 0, effect: 0xE, parameter: 0x61)
            .Build();
        var player = PlayerHarness.Prepare(song);

        var playedRows = PlayRows(player, 10);

        playedRows.Should().Equal(0, 1, 2, 1, 2, 3, 4, 5, 4, 5);
    }

    /// <summary>
    ///     Při rychlosti 1 je řádek jeden tick; vrátí řádky v pořadí, v jakém zazněly.
    /// </summary>
    private static int[] PlayRows(ModPlay player, int count)
    {
        var rows = new int[count];
        for (var i = 0; i < count; i++)
        {
            PlayerHarness.RenderTicks(player, 1);
            rows[i] = player.LastPlayedRow;
        }

        return rows;
    }
}
