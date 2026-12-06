using BenchmarkDotNet.Attributes;
using ModPlayer.SongLoaders;

namespace ModPlayer.Benchmarks;

/// <summary>
///     Propustnost mixéru: kolik stojí vyrenderovat jednu sekundu skladby (44 100 Hz, 16 bitů, stereo).
///     Skladba se hraje dál přes všechna volání, měří se tedy průměr přes různá místa skladby.
/// </summary>
[MemoryDiagnoser]
public class MixerBenchmarks
{
    private byte[] _buffer = null!;
    private ModPlay _player = null!;

    [Params("Mods/space_debris.mod", "Mods/TestFiles/FastTracker/8_belle-helene-8ch.md8")]
    public string SongFile { get; set; } = string.Empty;

    [Params(false, true)]
    public bool ResamplingEnabled { get; set; }

    // Vzorky jednotlivých kanálů pro osciloskop a VU v UI; vypnuté mají stát nic.
    [Params(false, true)]
    public bool ChannelSamplesEnabled { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        var song = SongLoader.LoadFromFile(ResolveSongPath(SongFile));
        _player = new ModPlay { ResamplingEnabled = ResamplingEnabled, ChannelSamplesEnabled = ChannelSamplesEnabled };
        _player.PrepareToPlay(song, 44100, 16, ChannelsVariation.Stereo, 64);
        _buffer = new byte[_player.WaveFormat.AverageBytesPerSecond];
    }

    [Benchmark]
    public int RenderOneSecond()
    {
        return _player.Read(_buffer, 0, _buffer.Length);
    }

    /// <summary>
    ///     BenchmarkDotNet spouští benchmark z vlastní vygenerované složky, proto se skladba hledá od ní nahoru
    ///     ke kořeni repa.
    /// </summary>
    private static string ResolveSongPath(string relativePath)
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, "src", "ModPlayer", relativePath);
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new FileNotFoundException($"Song '{relativePath}' was not found above '{AppContext.BaseDirectory}'.");
    }
}
