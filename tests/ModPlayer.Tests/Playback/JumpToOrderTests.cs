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
        PlayerHarness.RenderFrames(
            player,
            PlayerHarness.FramesPerTickAt125Bpm / 2,
            PlayerHarness.FramesPerTickAt125Bpm / 2);

        player.JumpToOrder(1);
        PlayerHarness.RenderFrames(
            player,
            PlayerHarness.FramesPerTickAt125Bpm / 2,
            PlayerHarness.FramesPerTickAt125Bpm / 2);
        player.LastPlayedOrder.Should().Be(0, "the current tick is finished first");

        PlayerHarness.RenderFrames(player, 1, 1);
        player.LastPlayedOrder.Should().Be(1);
        player.LastPlayedRow.Should().Be(0);
    }

    // Skok dopředu nastaví speed a tempo, se kterými cílový order začíná při normálním přehrávání, i když je nastavil
    // až order mezi místem skoku a cílem. Chrání poslech po skoku šipkami (teenagdi.mod hrál po skoku špatným tempem).
    [Fact]
    public void JumpToOrder_Forward_UsesSpeedAndTempoOfTargetOrder()
    {
        var song = new SongBuilder()
            .WithOrders(0, 1, 2)
            .WithNote(row: 0, track: 0, effect: 0x0F, parameter: 0x03, pattern: 1)
            .WithNote(row: 0, track: 1, effect: 0x0F, parameter: 0xA0, pattern: 1)
            .Build();
        var player = PlayerHarness.Prepare(song);

        player.JumpToOrder(2);
        PlayerHarness.RenderTicks(player, 1);

        var snapshot = player.GetPlaybackSnapshot()!;
        snapshot.Order.Should().Be(2);
        snapshot.Speed.Should().Be(3);
        snapshot.BeatsPerMinute.Should().Be(160);
    }

    // Skok dozadu vrátí speed a tempo, se kterými cílový order začíná, ne ty, které platily v místě skoku.
    [Fact]
    public void JumpToOrder_Backward_UsesSpeedAndTempoOfTargetOrder()
    {
        var song = new SongBuilder()
            .WithOrders(0, 1, 2)
            .WithNote(row: 0, track: 0, effect: 0x0F, parameter: 0x03, pattern: 1)
            .WithNote(row: 0, track: 1, effect: 0x0F, parameter: 0xA0, pattern: 1)
            .Build();
        var player = PlayerHarness.Prepare(song);
        // Order 0: 384 ticků po 882 snímcích; order 1: 192 ticků po 689 snímcích (160 BPM). Pak jsme v orderu 2.
        PlayerHarness.RenderFrames(player, 480_000);
        player.GetPlaybackSnapshot()!.Order.Should().Be(2);

        player.JumpToOrder(0);
        PlayerHarness.RenderFrames(player, 2_000);

        var snapshot = player.GetPlaybackSnapshot()!;
        snapshot.Order.Should().Be(0);
        snapshot.Speed.Should().Be(6);
        snapshot.BeatsPerMinute.Should().Be(125);
    }

    // Order, kam normální přehrávání nedojde (přeskočí ho Bxx), dostane speed a tempo z příkazů orderů před ním.
    [Fact]
    public void JumpToOrder_OrderNeverPlayed_UsesSpeedFromOrdersBefore()
    {
        var song = new SongBuilder()
            .WithOrders(0, 1, 2, 3)
            .WithNote(row: 0, track: 0, effect: 0x0B, parameter: 0x03)
            .WithNote(row: 10, track: 0, effect: 0x0F, parameter: 0x04, pattern: 1)
            .Build();
        var player = PlayerHarness.Prepare(song);

        player.JumpToOrder(2);
        PlayerHarness.RenderTicks(player, 1);

        player.GetPlaybackSnapshot()!.Speed.Should().Be(4);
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
