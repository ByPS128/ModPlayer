using ModPlayer.Tests.TestData;

namespace ModPlayer.Tests.Timing;

public sealed class TempoTests
{
    // F9D nastaví 157 BPM od dalšího kroku (11296 cyklů CIA). První krok ještě trvá 14188 cyklů.
    // Rychlost 1 umožní ověřit počet zpracovaných kroků přímo podle čísla řádku.
    [Fact]
    public void Read_Bpm157_AdvancesAtCiaTempo()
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

    // Výchozí tempo 125 BPM a rychlost 6: po 64 řádcích uplyne 338698 celých vzorků. Chrání
    // výchozí tempo před změnou při přepisu výpočtu délky ticku.
    [Fact]
    public void Read_DefaultTempo_PlaysOnePatternIn64RowsOfSixTicks()
    {
        var song = new SongBuilder().WithOrders(0, 1).Build();
        var player = PlayerHarness.Prepare(song);

        PlayerHarness.RenderFrames(player, 338698);

        player.LastPlayedOrder.Should().Be(0);
        player.LastPlayedRow.Should().Be(63);

        PlayerHarness.RenderFrames(player, 1);

        player.LastPlayedOrder.Should().Be(1);
        player.LastPlayedRow.Should().Be(0);
    }
}
