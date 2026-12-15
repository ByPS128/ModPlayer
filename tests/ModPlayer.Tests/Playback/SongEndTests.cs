using ModPlayer.Models;
using ModPlayer.Tests.TestData;

namespace ModPlayer.Tests.Playback;

public sealed class SongEndTests
{
    private const int TicksPerPattern = 64 * 6;
    private const double PatternSeconds = 64 * 6 * 14188 / 709379.0;

    // Výchozí chování je opakovat skladbu dokola, jak přehrávač hrál vždycky (rozhodnutí R21).
    [Fact]
    public void RepeatSong_IsOnByDefault()
    {
        new ModPlay().RepeatSong.Should().BeTrue();
    }

    // S opakováním se po posledním orderu hraje znovu od začátku a čas skladby začne znovu od nuly. Chrání čas
    // v UI, který by jinak po každém průchodu dál rostl.
    [Fact]
    public void EndOfOrderList_WithRepeat_StartsAgainWithTimeFromZero()
    {
        var player = PlayerHarness.Prepare(LoopingToneSong(orders: 0));

        PlayerHarness.RenderTicks(player, TicksPerPattern + 1);

        var snapshot = player.GetPlaybackSnapshot()!;
        snapshot.HasEnded.Should().BeFalse();
        snapshot.Order.Should().Be(0);
        snapshot.Row.Should().Be(0);
        snapshot.SongTime.Should().Be(TimeSpan.Zero);
    }

    // Bez opakování přehrávač po konci skladby ohlásí konec ve snímku a vydává ticho. Chrání přechod UI na další
    // skladbu (rozhodnutí R21).
    [Fact]
    public void EndOfOrderList_WithoutRepeat_ReportsEndAndOutputsSilence()
    {
        var player = PlayerHarness.Prepare(LoopingToneSong(orders: 0));
        player.RepeatSong = false;

        PlayerHarness.RenderTicks(player, TicksPerPattern + 1);
        var afterEnd = PlayerHarness.ToInt16Samples(PlayerHarness.RenderTicks(player, 2));

        player.GetPlaybackSnapshot()!.HasEnded.Should().BeTrue();
        afterEnd.Should().OnlyContain(sample => sample == 0);
    }

    // Návrat smyčkou Bxx s opakováním pokračuje a čas skladby skočí na čas místa, kam se skočilo. Chrání čas
    // u skladeb, které se cyklí (Petrova poznámka k R22).
    [Fact]
    public void BackwardJump_WithRepeat_SetsSongTimeOfJumpTarget()
    {
        var song = new SongBuilder()
            .WithOrders(0, 1)
            .WithNote(row: 63, track: 0, effect: 0x0B, parameter: 1, pattern: 1)
            .Build();
        var player = PlayerHarness.Prepare(song);

        PlayerHarness.RenderTicks(player, 2 * TicksPerPattern + 1);

        var snapshot = player.GetPlaybackSnapshot()!;
        snapshot.Order.Should().Be(1);
        snapshot.SongTime.TotalSeconds.Should().BeApproximately(PatternSeconds, 0.5e-7);
    }

    // Smyčka E6x se opakuje i bez opakování skladby. Chrání skladby se smyčkami v patternu před předčasným koncem.
    [Fact]
    public void PatternLoop_WithoutRepeat_DoesNotEndSong()
    {
        var song = new SongBuilder()
            .WithOrders(0, 1)
            .WithNote(row: 0, track: 0, effect: 0x0E, parameter: 0x60)
            .WithNote(row: 3, track: 0, effect: 0x0E, parameter: 0x62)
            .Build();
        var player = PlayerHarness.Prepare(song);
        player.RepeatSong = false;

        PlayerHarness.RenderTicks(player, (64 + 8) * 6 + 1);

        var snapshot = player.GetPlaybackSnapshot()!;
        snapshot.HasEnded.Should().BeFalse();
        snapshot.Order.Should().Be(1);
        snapshot.Row.Should().Be(0);
    }

    // Skok na order po konci skladby přehrávání znovu rozjede. Chrání ovládání UI po dohrání skladby.
    [Fact]
    public void JumpToOrder_AfterEnd_PlaysAgain()
    {
        var player = PlayerHarness.Prepare(LoopingToneSong(orders: 0));
        player.RepeatSong = false;
        PlayerHarness.RenderTicks(player, TicksPerPattern + 2);

        player.JumpToOrder(0);
        var samples = PlayerHarness.ToInt16Samples(PlayerHarness.RenderTicks(player, 1));

        player.GetPlaybackSnapshot()!.HasEnded.Should().BeFalse();
        samples.Should().Contain(sample => sample != 0);
    }

    // Čas skladby po skoku na order je čas začátku toho orderu. Chrání čas v UI po přeskočení šipkami.
    [Fact]
    public void JumpToOrder_SetsSongTimeOfTargetOrder()
    {
        var player = PlayerHarness.Prepare(new SongBuilder().WithOrders(0, 1, 2).Build());

        player.JumpToOrder(2);
        PlayerHarness.RenderTicks(player, 1);

        player.GetPlaybackSnapshot()!.SongTime.TotalSeconds.Should().BeApproximately(2 * PatternSeconds, 0.5e-7);
    }

    // Skladba s jedním nástrojem, který zní pořád (smyčka přes celý vzorek), aby šlo poznat ticho po konci.
    private static Song LoopingToneSong(params int[] orders)
    {
        return new SongBuilder()
            .WithInstrument(1, SongBuilder.Constant(64, 100), loopStart: 0, loopLength: 64)
            .WithNote(row: 0, track: 0, period: 428, instrument: 1)
            .WithOrders(orders)
            .Build();
    }
}
