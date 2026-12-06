namespace ModPlayer.Tests.Timing;

public sealed class PitchTests
{
    // Paula v PAL Amize přehrává vzorek rychlostí 3 546 894,6 Hz / perioda (polovina hodin 7 093 789,2 Hz), C-2
    // s periodou 428 tedy 8 287,14 vzorku za sekundu. Chrání proti konstantě odpovídající 3 513 865 Hz, se kterou
    // přehrávač hrál o 0,93 % níž než ProTracker a Bassoon Tracker.
    [Theory]
    [InlineData(428, 8287.137)]
    [InlineData(856, 4143.568)]
    [InlineData(113, 31388.448)]
    public void Period2Frequency_PalAmiga_ReturnsPaulaPlaybackRate(int period, double expectedFrequency)
    {
        var frequency = ModPlay.Period2Frequency(period);

        frequency.Should().BeApproximately((float) expectedFrequency, 0.01f);
    }

    // Perioda 0 znamená „nic nehraje“ a musí dát 0 Hz, ne dělení nulou.
    [Fact]
    public void Period2Frequency_ZeroPeriod_ReturnsZero()
    {
        ModPlay.Period2Frequency(0).Should().Be(0);
    }
}
