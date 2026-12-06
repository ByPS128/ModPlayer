using ModPlayer.Tests.TestData;

namespace ModPlayer.Tests.Timing;

public sealed class TempoTests
{
    // Při BPM 157 trvá tick 2,5 / 157 s = 702,23 vzorku při 44 100 Hz, 157 ticků tedy přesně 110 250 vzorků. Skladba
    // s rychlostí 1 (řádek = tick) nastaví BPM 157 na řádku 0, který ještě hraje 882 vzorků při výchozím BPM 125.
    // Po 882 + 110 150 vzorcích musí hrát řádek 157 (řádek 29 druhého průchodu patternem), další řádek začíná až po
    // 882 + 110 250. Chrání proti celočíselnému BPM * 2 / 5 (711 vzorků na tick, o 1,25 % pomaleji) a proti
    // tempu načtenému jen jednou za volání Read.
    [Fact]
    public void Read_Bpm157_TickLastsTwoAndHalfDividedByBpmSeconds()
    {
        var song = new SongBuilder()
            .WithNote(row: 0, track: 0, effect: 0xF, parameter: 157)
            .WithNote(row: 0, track: 1, effect: 0xF, parameter: 1)
            .Build();
        var player = PlayerHarness.Prepare(song);

        PlayerHarness.RenderFrames(player, PlayerHarness.FramesPerTickAt125Bpm + 110150);

        player.LastPlayedOrder.Should().Be(0);
        player.LastPlayedRow.Should().Be(157 % 64);
    }

    // Výchozí tempo 125 BPM a rychlost 6: řádek trvá 6 * 882 vzorků, po 64 řádcích přesně jeden pattern. Chrání
    // výchozí tempo před změnou při přepisu výpočtu délky ticku.
    [Fact]
    public void Read_DefaultTempo_PlaysOnePatternIn64RowsOfSixTicks()
    {
        var song = new SongBuilder().WithOrders(0, 1).Build();
        var player = PlayerHarness.Prepare(song);

        PlayerHarness.RenderFrames(player, 64 * 6 * PlayerHarness.FramesPerTickAt125Bpm);

        player.LastPlayedOrder.Should().Be(0);
        player.LastPlayedRow.Should().Be(63);

        PlayerHarness.RenderFrames(player, 1);

        player.LastPlayedOrder.Should().Be(1);
        player.LastPlayedRow.Should().Be(0);
    }
}
