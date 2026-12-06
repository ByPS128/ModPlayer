using ModPlayer.SongLoaders;
using ModPlayer.Tests.TestData;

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
        var song = SongLoader.LoadFromFile(SongFiles.PathOf(relativePath));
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
        var mods = SongFiles.ModsDirectory();
        return Directory.GetFiles(mods, "*.mod")
            .Concat(Directory.GetFiles(Path.Combine(mods, "TestFiles", "FastTracker")))
            .Concat(Directory.GetFiles(Path.Combine(mods, "TestFiles", "Vibrato"), "*.mod"))
            .Concat(Directory.GetFiles(Path.Combine(mods, "TestFiles", "LaxityTracker2"), "*.unic"))
            .Concat(Directory.GetFiles(Path.Combine(mods, "TestFiles", "LaxityTracker1"), "*.lax", SearchOption.AllDirectories))
            .Select(path => new object[] { Path.GetRelativePath(mods, path) });
    }
}
