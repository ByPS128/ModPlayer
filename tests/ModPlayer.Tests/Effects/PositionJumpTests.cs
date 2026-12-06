using ModPlayer.Tests.TestData;

namespace ModPlayer.Tests.Effects;

public sealed class PositionJumpTests
{
    private const int TicksPerRow = 6;

    // Dxx na posledním řádku patternu pokračuje dalším orderem na zadaném řádku. Chrání před přeskočením celého orderu:
    // přehrávač počítal „další order“ od pozice, kterou už posunul konec patternu (cndmcrrp.mod přeskočil order 21).
    [Fact]
    public void PatternBreak_OnLastRow_ContinuesInNextOrder()
    {
        var song = new SongBuilder()
            .WithOrders(0, 1, 2)
            .WithNote(row: 63, track: 0, effect: 0x0D, parameter: 0x10)
            .Build();
        var player = PlayerHarness.Prepare(song);

        PlayerHarness.RenderTicks(player, 64 * TicksPerRow + 1);

        player.LastPlayedOrder.Should().Be(1);
        player.LastPlayedRow.Should().Be(10);
    }

    // Dxx na posledním řádku posledního orderu pokračuje prvním orderem. Chrání stejnou chybu na konci skladby.
    [Fact]
    public void PatternBreak_OnLastRowOfLastOrder_ContinuesInFirstOrder()
    {
        var song = new SongBuilder()
            .WithOrders(0, 1)
            .WithNote(row: 63, track: 0, effect: 0x0D, parameter: 0x05, pattern: 1)
            .Build();
        var player = PlayerHarness.Prepare(song);

        PlayerHarness.RenderTicks(player, 2 * 64 * TicksPerRow + 1);

        player.LastPlayedOrder.Should().Be(0);
        player.LastPlayedRow.Should().Be(5);
    }

    // Zpoždění patternu (EEx) na stejném řádku jako Dxx: ProTracker cílový řádek nehraje a pokračuje řádkem za ním
    // (OpenMPT, test DelayBreak.mod vyrobený z cndmcrrp.mod; potvrzeno nahrávkou verze SOTA). Chrání délku a pořadí
    // řádků u skladeb, které tak skáčou.
    [Fact]
    public void PatternBreakWithPatternDelay_SkipsTargetRow()
    {
        var song = new SongBuilder()
            .WithOrders(0, 1)
            .WithNote(row: 10, track: 0, effect: 0x0D, parameter: 0x05)
            .WithNote(row: 10, track: 1, effect: 0x0E, parameter: 0xE1)
            .Build();
        var player = PlayerHarness.Prepare(song);

        PlayerHarness.RenderTicks(player, (11 + 1) * TicksPerRow + 1);

        player.LastPlayedOrder.Should().Be(1);
        player.LastPlayedRow.Should().Be(6);
    }

    // Stejné pravidlo platí pro skok na pozici Bxx: cílový řádek 0 se nehraje.
    [Fact]
    public void PositionJumpWithPatternDelay_SkipsTargetRow()
    {
        var song = new SongBuilder()
            .WithOrders(0, 1)
            .WithNote(row: 10, track: 0, effect: 0x0B, parameter: 0x01)
            .WithNote(row: 10, track: 1, effect: 0x0E, parameter: 0xE1)
            .Build();
        var player = PlayerHarness.Prepare(song);

        PlayerHarness.RenderTicks(player, (11 + 1) * TicksPerRow + 1);

        player.LastPlayedOrder.Should().Be(1);
        player.LastPlayedRow.Should().Be(1);
    }

    // Přeskočený cílový řádek je poslední řádek patternu: pokračuje se dalším orderem od řádku 0.
    [Fact]
    public void PatternBreakWithPatternDelay_TargetOnLastRow_ContinuesInFollowingOrder()
    {
        var song = new SongBuilder()
            .WithOrders(0, 1, 2)
            .WithNote(row: 10, track: 0, effect: 0x0D, parameter: 0x63)
            .WithNote(row: 10, track: 1, effect: 0x0E, parameter: 0xE1)
            .Build();
        var player = PlayerHarness.Prepare(song);

        PlayerHarness.RenderTicks(player, (11 + 1) * TicksPerRow + 1);

        player.LastPlayedOrder.Should().Be(2);
        player.LastPlayedRow.Should().Be(0);
    }

    // EE0 nic nezpožďuje, cílový řádek se proto hraje. Chrání před přeskakováním bez zpoždění.
    [Fact]
    public void PatternBreakWithZeroPatternDelay_PlaysTargetRow()
    {
        var song = new SongBuilder()
            .WithOrders(0, 1)
            .WithNote(row: 10, track: 0, effect: 0x0D, parameter: 0x05)
            .WithNote(row: 10, track: 1, effect: 0x0E, parameter: 0xE0)
            .Build();
        var player = PlayerHarness.Prepare(song);

        PlayerHarness.RenderTicks(player, 11 * TicksPerRow + 1);

        player.LastPlayedOrder.Should().Be(1);
        player.LastPlayedRow.Should().Be(5);
    }
}
