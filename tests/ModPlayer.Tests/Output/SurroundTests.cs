using ModPlayer.Tests.TestData;

namespace ModPlayer.Tests.Output;

public sealed class SurroundTests
{
    // Pravý kanál má dostat levý se zpožděním i přes hranice krátkých bloků při obou frekvencích.
    [Theory]
    [InlineData(22050, 1)]
    [InlineData(22050, 128)]
    [InlineData(44100, 127)]
    [InlineData(44100, 4096)]
    public void Read_Surround_DelaysOppositeChannelAcrossBlocks(int rate, int blockFrames)
    {
        var song = new SongBuilder()
            .WithInstrument(1, SongBuilder.SquareWave(256), loopLength: 256)
            .WithNote(0, 0, period: 428, instrument: 1)
            .Build();
        using var player = PlayerHarness.Prepare(song, rate, channels: ChannelsVariation.Surround);
        var output = PlayerHarness.ToInt16Samples(PlayerHarness.RenderFrames(player, 4096, blockFrames));

        var left = output.Where((_, index) => index % 2 == 0).ToArray();
        var right = output.Where((_, index) => index % 2 == 1).ToArray();
        var delay = rate / 44;
        left.Should().Contain(sample => sample != 0);
        right.Take(delay).Should().OnlyContain(sample => sample == 0);
        right.Skip(delay).Should().Equal(left.Take(left.Length - delay));
    }
}
