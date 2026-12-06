using ModPlayer.SongLoaders;

namespace ModPlayer.Tests;

public sealed class RealSongsTests
{
    private const int SecondsToRender = 180;

    // Každá skladba z repa ve formátu, který přehrávač podporuje, se musí načíst a tři minuty přehrávat bez výjimky.
    // Chrání před pády v reálných skladbách (space_debris.mod padal na hlasitosti C91, Bud Rap na tremolu).
    [Theory]
    [MemberData(nameof(SupportedSongs))]
    public void Render_SupportedSong_DoesNotThrow(string relativePath)
    {
        var song = SongLoader.LoadFromFile(Path.Combine(ModsDirectory(), relativePath));
        var player = new ModPlay();
        player.PrepareToPlay(song, 44100, 16, ChannelsVariation.Stereo, 64);
        var buffer = new byte[player.WaveFormat.AverageBytesPerSecond / 10];

        var render = () =>
        {
            for (var i = 0; i < SecondsToRender * 10; i++)
            {
                player.Read(buffer, 0, buffer.Length);
            }
        };

        render.Should().NotThrow();
    }

    public static IEnumerable<object[]> SupportedSongs()
    {
        var mods = ModsDirectory();
        return Directory.GetFiles(mods, "*.mod")
            .Concat(Directory.GetFiles(Path.Combine(mods, "TestFiles", "FastTracker")))
            .Concat(Directory.GetFiles(Path.Combine(mods, "TestFiles", "Vibrato"), "*.mod"))
            .Concat(Directory.GetFiles(Path.Combine(mods, "TestFiles", "LaxityTracker2"), "*.unic"))
            .Select(path => new object[] { Path.GetRelativePath(mods, path) });
    }

    /// <summary>
    ///     Skladby se čtou přímo ze zdrojové složky projektu, ne z výstupu buildu: do výstupu se kopírují jen
    ///     některé.
    /// </summary>
    private static string ModsDirectory()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, "src", "ModPlayer", "Mods");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new DirectoryNotFoundException($"Directory 'src/ModPlayer/Mods' was not found above '{AppContext.BaseDirectory}'.");
    }
}
