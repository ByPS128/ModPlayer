using ModPlayer.Tests.TestData;

namespace ModPlayer.Tests.Effects;

public sealed class ProTrackerReplayTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void F00_StopsOnCommandEvenWithRowsRemaining(bool repeat)
    {
        var song = new SongBuilder().WithNote(row: 1, track: 0, effect: 15, parameter: 0).Build();
        using var player = PlayerHarness.Prepare(song);
        player.RepeatSong = repeat;
        PlayerHarness.RenderTicks(player, 7);
        player.GetPlaybackSnapshot()!.HasEnded.Should().BeTrue();
        player.SongDuration!.Value.TotalSeconds.Should().BeApproximately(6 * 14188 / 709379.0, 0.00000005);
    }

    [Fact]
    public void PatternDelay_RepeatsFineVolumeSlideAtStartOfEachGroup()
    {
        var song = new SongBuilder()
            .WithInstrument(1, SongBuilder.Constant(32, 30), volume: 12, loopLength: 32)
            .WithNote(row: 0, track: 0, effect: 14, parameter: 0xE2)
            .WithNote(row: 0, track: 1, period: 240, instrument: 1, effect: 14, parameter: 0xB2)
            .Build();
        using var player = PlayerHarness.Prepare(song);
        PlayerHarness.RenderTicks(player, 1);
        foreach (var volume in new[] { 10, 8, 6 })
        {
            player.GetPlaybackSnapshot()!.Channels[1].Volume.Should().Be(volume);
            PlayerHarness.RenderTicks(player, 6);
        }
    }

    [Theory]
    [InlineData(0, 856, 856)]
    [InlineData(-8, 113, 120)]
    public void TonePortamento_UsesFinetunedTarget(int fineTune, int period, int expected)
    {
        SongConstants.TonePortamentoTarget(period, fineTune).Should().Be(expected);
    }

    [Fact]
    public void Arpeggio_CanCrossTheEndOfATuningBank()
    {
        SongConstants.ArpeggioPeriod(113, 0, 1).Should().Be(0);
        SongConstants.ArpeggioPeriod(113, 0, 2).Should().Be(850);
    }
}
