using ModPlayer.Tests.TestData;

namespace ModPlayer.Tests.Output;

public sealed class WriteWaveDataTests
{
    // Export zapíše přesně tolik bajtů, kolik odpovídá zadané délce: vzorkovací frekvence * milisekundy / 1000 *
    // bajty na snímek. Chrání proti chybějícímu dělení 1000 (1000× delší záznam) a proti přetečení int, kvůli kterému
    // dvouminutový export zůstal prázdný.
    [Theory]
    [InlineData(44100, 16, ChannelsVariation.Stereo, 1000, 176400)]
    [InlineData(44100, 16, ChannelsVariation.Stereo, 120000, 21168000)]
    [InlineData(22050, 8, ChannelsVariation.Mono, 500, 11025)]
    public void WriteWaveData_GivenLength_WritesExactlyThatDuration(
        int sampleRate,
        int bitsPerSample,
        ChannelsVariation channels,
        int milliseconds,
        long expectedBytes)
    {
        var song = new SongBuilder()
            .WithInstrument(1, SongBuilder.SquareWave(512), loopLength: 512)
            .WithNote(row: 0, track: 0, period: 428, instrument: 1)
            .Build();
        var player = PlayerHarness.Prepare(song, sampleRate, bitsPerSample, channels);
        using var stream = new MemoryStream();

        player.WriteWaveData(stream, milliseconds);

        stream.Length.Should().Be(expectedBytes);
    }
}
