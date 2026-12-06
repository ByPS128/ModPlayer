using ModPlayer.Tests.TestData;

namespace ModPlayer.Tests.Output;

public sealed class EightBitOutputTests
{
    private const int SampleRate = 22050;

    // 8bitový výstup musí v každém režimu kanálů odpovídat 16bitovému výstupu převedenému na 8 bitů bez znaménka
    // (horní bajt + 128). Chrání proti pádu 8bitového sterea (výstupní buffer kratší o počet kanálů) a proti dvojímu
    // přičtení biasu 128 ve stereo panu.
    [Theory]
    [InlineData(ChannelsVariation.Mono)]
    [InlineData(ChannelsVariation.Stereo)]
    [InlineData(ChannelsVariation.StereoPan)]
    [InlineData(ChannelsVariation.Surround)]
    public void Read_EightBit_MatchesSixteenBitOutputConvertedToUnsigned(ChannelsVariation channels)
    {
        var sixteenBit = PlayerHarness.ToInt16Samples(Render(16, channels));
        var expected = sixteenBit.Select(sample => (byte) ((sample >> 8) + 128)).ToArray();

        var eightBit = Render(8, channels);

        eightBit.Should().Equal(expected);
    }

    private static byte[] Render(int bitsPerSample, ChannelsVariation channels)
    {
        var song = new SongBuilder()
            .WithInstrument(1, SongBuilder.SquareWave(512, amplitude: 120), loopLength: 512)
            .WithInstrument(2, SongBuilder.SquareWave(512, wavePeriod: 20, amplitude: 70), loopLength: 512)
            .WithNote(row: 0, track: 0, period: 428, instrument: 1)
            .WithNote(row: 0, track: 1, period: 320, instrument: 2)
            .Build();
        var player = PlayerHarness.Prepare(song, SampleRate, bitsPerSample, channels);

        return PlayerHarness.RenderFrames(player, SampleRate / 2, framesPerRead: 2205);
    }
}
