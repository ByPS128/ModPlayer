using ModPlayer.Tests.TestData;

namespace ModPlayer.Tests.Output;

public sealed class VolumeTableTests
{
    // Vzorek nástroje je 8bitový se znaménkem: bajt 0xFF je -1, 0x80 je -128. Při hlasitosti 64 a hlavní hlasitosti
    // 64 je výstup hodnota vzorku krát 64. Chrání proti převodu záporných vzorků přes j - 254, který z -1 dělal +1
    // a celou zápornou půlvlnu posouval o 2.
    [Theory]
    [InlineData(-1)]
    [InlineData(-2)]
    [InlineData(-128)]
    [InlineData(1)]
    [InlineData(127)]
    public void Read_ConstantSample_OutputsSampleValueTimesVolume(int sampleValue)
    {
        var song = new SongBuilder()
            .WithInstrument(1, SongBuilder.Constant(256, (sbyte) sampleValue), loopLength: 256)
            .WithNote(row: 0, track: 0, period: 428, instrument: 1)
            .Build();
        var player = PlayerHarness.Prepare(song);

        var samples = PlayerHarness.ToInt16Samples(PlayerHarness.RenderTicks(player, 1));

        samples[0].Should().Be((short) (sampleValue * 64));
    }
}
