using ModPlayer.Tests.TestData;

namespace ModPlayer.Tests.Effects;

public sealed class SetVolumeTests
{
    // Efekt Cxx s hodnotou nad 64 (třeba C91 ve space_debris.mod) musí hrát jako C40, ProTracker hlasitost omezí
    // na 64. Chrání proti pádu přehrávání na indexu mimo tabulku hlasitostí.
    [Theory]
    [InlineData(0x41)]
    [InlineData(0x91)]
    [InlineData(0xFF)]
    public void SetVolume_AboveMaximum_PlaysAsMaximumVolume(int volume)
    {
        var expected = Render(volumeEffectParameter: 0x40);

        var output = Render(volumeEffectParameter: volume);

        output.Should().Equal(expected, "volume above 64 is limited to 64");
    }

    private static byte[] Render(int volumeEffectParameter)
    {
        var song = new SongBuilder()
            .WithInstrument(1, SongBuilder.SquareWave(512), volume: 32, loopLength: 512)
            .WithNote(row: 0, track: 0, period: 428, instrument: 1, effect: 0xC, parameter: volumeEffectParameter)
            .Build();
        var player = PlayerHarness.Prepare(song);

        return PlayerHarness.RenderTicks(player, 12);
    }
}
