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

    // Po více než 300 tisících snímcích od spuštění nástroje mají obě hrany vlny odpovídat referenční Paule.
    // Odchylka pěti snímků připouští jiné vyhlazení hran, ale odhalí vynechanou 19snímkovou prodlevu DMA.
    [Fact]
    public void Part2_LongRunningSampleMatchesPaulaThresholdCrossings()
    {
        var song = SongLoader.LoadFromFile(SongFiles.PathOf("TestFiles/LaxityTracker2/Part2.unic"));
        using var player = PlayerHarness.Prepare(song);
        player.ResamplingEnabled = false;
        player.ChannelSamplesEnabled = true;
        const int rowStart = 367494;
        var samples = new short[1000];
        PlayerHarness.RenderFrames(player, rowStart + samples.Length);
        player.CopyChannelSamples(0, samples);
        Array.FindIndex(samples, sample => sample >= 2048).Should().BeInRange(311 - 5, 311 + 5);
        Array.FindIndex(samples, sample => sample <= -2048).Should().BeInRange(775 - 5, 775 + 5);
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
