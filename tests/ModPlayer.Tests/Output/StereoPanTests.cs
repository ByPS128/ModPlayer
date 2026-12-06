using ModPlayer.Tests.TestData;

namespace ModPlayer.Tests.Output;

public sealed class StereoPanTests
{
    private const sbyte SampleValue = 100;

    // Stopa 1 hraje na Amize jen vlevo. Při oddělení 50 jde do levého kanálu 75 % a do pravého 25 % jejího signálu.
    // Chrání proti celočíselnému dělení, kvůli kterému každá hodnota pod 100 dávala mono.
    [Fact]
    public void StereoPan_HalfSeparation_MixesQuarterOfSignalToOppositeChannel()
    {
        var (left, right) = RenderLeftTrackOnly(stereoPan: 50);

        left.Should().Be(SampleValue * 64 * 3 / 4);
        right.Should().Be(SampleValue * 64 / 4);
    }

    // Oddělení 0 je mono: oba kanály dostanou průměr levé a pravé strany.
    [Fact]
    public void StereoPan_ZeroSeparation_IsMono()
    {
        var (left, right) = RenderLeftTrackOnly(stereoPan: 0);

        left.Should().Be(SampleValue * 64 / 2);
        right.Should().Be(left);
    }

    // Oddělení 100 hraje stejně jako režim Stereo, tedy pevné rozložení kanálů Amigy bez míchání.
    [Fact]
    public void StereoPan_FullSeparation_PlaysLikeStereo()
    {
        var expected = Render(ChannelsVariation.Stereo, stereoPan: 0);

        var output = Render(ChannelsVariation.StereoPan, stereoPan: 100);

        output.Should().Equal(expected);
    }

    // Hodnota mimo rozsah 0 až 100 se omezí na nejbližší mez. Chrání proti zesílení protějšího kanálu nad původní
    // signál nebo obrácení stran.
    [Theory]
    [InlineData(-20, 0)]
    [InlineData(150, 100)]
    public void StereoPan_OutOfRange_IsLimitedToNearestBound(int stereoPan, int expectedStereoPan)
    {
        var expected = Render(ChannelsVariation.StereoPan, expectedStereoPan);

        var output = Render(ChannelsVariation.StereoPan, stereoPan);

        output.Should().Equal(expected);
    }

    private static (int Left, int Right) RenderLeftTrackOnly(int stereoPan)
    {
        var samples = PlayerHarness.ToInt16Samples(Render(ChannelsVariation.StereoPan, stereoPan));
        return (samples[0], samples[1]);
    }

    private static byte[] Render(ChannelsVariation channels, int stereoPan)
    {
        var song = new SongBuilder()
            .WithInstrument(1, SongBuilder.Constant(256, SampleValue), loopLength: 256)
            .WithInstrument(2, SongBuilder.SquareWave(256, amplitude: 50), loopLength: 256)
            .WithNote(row: 0, track: 0, period: 428, instrument: 1)
            .Build();
        var player = PlayerHarness.Prepare(song, channels: channels);
        player.SetStereoPan(stereoPan);

        return PlayerHarness.RenderTicks(player, 6);
    }
}
