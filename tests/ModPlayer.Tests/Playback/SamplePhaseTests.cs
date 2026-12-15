using ModPlayer.SongLoaders;
using ModPlayer.Tests.TestData;

namespace ModPlayer.Tests.Playback;

public sealed class SamplePhaseTests
{
    [Fact]
    public void NoteCut_ResumesFromLaterPartOfSampleAfterVolumeReturns()
    {
        var song = SongLoader.LoadFromFile(SongFiles.PathOf("TestFiles/NoteCut/ec2-resume.mod"));
        using var player = PlayerHarness.Prepare(song);
        player.ResamplingEnabled = false;
        player.ChannelSamplesEnabled = true;
        foreach (var (frames, amplitude) in new[] { (882, 1536), (1764, 0), (2702, 6144) })
        {
            PlayerHarness.RenderFrames(player, frames);
            var samples = new short[32];
            player.CopyChannelSamples(0, samples);
            samples.Should().OnlyContain(value => Math.Abs((int) value) == amplitude);
        }
    }

    [Fact]
    public void Part2_LongRunningSampleReachesRecordedTransientOnRowSix()
    {
        var song = SongLoader.LoadFromFile(SongFiles.PathOf("TestFiles/LaxityTracker2/Part2.unic"));
        using var player = PlayerHarness.Prepare(song);
        player.ResamplingEnabled = false;
        player.ChannelSamplesEnabled = true;
        PlayerHarness.RenderFrames(player, 367494 + 5300);
        // Posledních 512 snímků řádku, první výrazný vzorek je v referenci na pozici 5023.
        var samples = new short[512];
        player.CopyChannelSamples(0, samples);
        var first = Array.FindIndex(samples, sample => Math.Abs((int) sample) > 32);
        first.Should().BeInRange(5023 - (5300 - 512) - 5, 5023 - (5300 - 512) + 5);
    }

    [Theory]
    [InlineData(0, 0x37, 1, 360)]
    [InlineData(4, 0x47, 2, 433)]
    public void Snapshot_SeparatesBaseAndOutputPeriod(int effect, int parameter, int tick, int expected)
    {
        var song = new SongBuilder()
            .WithInstrument(1, SongBuilder.Constant(32, 24), loopLength: 32)
            .WithNote(row: 0, track: 0, period: 428, instrument: 1, effect: effect, parameter: parameter)
            .Build();
        using var player = PlayerHarness.Prepare(song);
        PlayerHarness.RenderTicks(player, tick + 1);
        var channel = player.GetPlaybackSnapshot()!.Channels[0];
        channel.BasePeriod.Should().Be(428);
        channel.Period.Should().Be(expected);
    }
}
