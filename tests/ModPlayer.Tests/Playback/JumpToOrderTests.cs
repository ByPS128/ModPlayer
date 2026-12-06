using ModPlayer.Tests.TestData;

namespace ModPlayer.Tests.Playback;

public sealed class JumpToOrderTests
{
    // Skok na order hraje cílový order od řádku 0. Chrání před pokračováním z řádku, na kterém přehrávání zrovna bylo
    // (UI skáče šipkami po orderech a čeká začátek patternu).
    [Fact]
    public void JumpToOrder_InTheMiddleOfPattern_PlaysTargetOrderFromRowZero()
    {
        var player = PlayerHarness.Prepare(new SongBuilder().WithOrders(0, 1, 2).Build());
        PlayerHarness.RenderTicks(player, 6 * 5);

        player.JumpToOrder(2);
        PlayerHarness.RenderTicks(player, 1);

        player.LastPlayedOrder.Should().Be(2);
        player.LastPlayedRow.Should().Be(0);
    }

    // Skok zadaný uprostřed ticku se provede až na jeho konci: tick se dohraje a další už hraje cíl. Chrání stav
    // přehrávače, se kterým pracuje vlákno zvuku, před změnou uprostřed výpočtu.
    [Fact]
    public void JumpToOrder_InTheMiddleOfTick_TakesEffectFromNextTick()
    {
        var player = PlayerHarness.Prepare(new SongBuilder().WithOrders(0, 1, 2).Build());
        PlayerHarness.RenderFrames(player, PlayerHarness.FramesPerTickAt125Bpm / 2, PlayerHarness.FramesPerTickAt125Bpm / 2);

        player.JumpToOrder(1);
        PlayerHarness.RenderFrames(player, PlayerHarness.FramesPerTickAt125Bpm / 2, PlayerHarness.FramesPerTickAt125Bpm / 2);
        player.LastPlayedOrder.Should().Be(0, "the current tick is finished first");

        PlayerHarness.RenderFrames(player, 1, 1);
        player.LastPlayedOrder.Should().Be(1);
        player.LastPlayedRow.Should().Be(0);
    }

    // Order mimo délku skladby je chyba volajícího. Ohlásí se hned, ne až na vlákně zvuku, kde by výjimka zastavila
    // přehrávání.
    [Theory]
    [InlineData(-1)]
    [InlineData(3)]
    public void JumpToOrder_OutOfSong_Throws(int order)
    {
        var player = PlayerHarness.Prepare(new SongBuilder().WithOrders(0, 1, 2).Build());

        var act = () => player.JumpToOrder(order);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
