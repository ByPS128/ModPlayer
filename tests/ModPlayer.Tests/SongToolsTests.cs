using ModPlayer.Tests.TestData;
using NAudio.Wave;

namespace ModPlayer.Tests;

public sealed class SongToolsTests : IDisposable
{
    private readonly string rootDirectory = Path.Combine(
        Path.GetTempPath(),
        "ModPlayer.Tests",
        Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(rootDirectory))
        {
            Directory.Delete(rootDirectory, recursive: true);
        }
    }

    // Zápis nástrojů do složky, která neexistuje, ji založí a uloží každý nástroj jako 8bitový WAV bez znaménka.
    // Chrání proti pádu aplikace hned po startu na stroji bez složky pro výstup (dřív natvrdo C:\temp).
    [Fact]
    public void WriteInstrumentsToFiles_MissingOutputDirectory_CreatesItAndWritesInstrument()
    {
        var samples = SongBuilder.SquareWave(64);
        var song = new SongBuilder().WithInstrument(1, samples).Build();
        var outputDirectory = Path.Combine(rootDirectory, "nested", "output");

        SongTools.WriteInstrumentsToFiles(song, outputDirectory);

        var file = Path.Combine(outputDirectory, "test song-instrument01.wav");
        File.Exists(file).Should().BeTrue();
        using var reader = new WaveFileReader(file);
        var data = new byte[reader.Length];
        reader.Read(data, 0, data.Length);
        data.Should().Equal(samples.Select(sample => (byte) (sample ^ 0x80)));
    }
}
