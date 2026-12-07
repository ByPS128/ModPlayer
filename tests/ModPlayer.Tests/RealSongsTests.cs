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

    // Každá skladba z repa má spočítanou délku jednoho průchodu (skladby se cyklí, délka končí návratem na už hranou
    // pozici). Chrání ukazatel průběhu v UI před skladbou bez délky, nulovou délkou nebo nekonečným výpočtem.
    [Theory]
    [MemberData(nameof(SupportedSongs))]
    public void SongDuration_SupportedSong_IsKnown(string relativePath)
    {
        var song = SongLoader.LoadFromFile(SongFiles.PathOf(relativePath));
        var player = new ModPlay();

        player.PrepareToPlay(song, 44100, 16, ChannelsVariation.Stereo, 64);

        player.SongDuration.Should().NotBeNull();
        player.SongDuration!.Value.Should().BeGreaterThan(TimeSpan.Zero).And.BeLessThan(TimeSpan.FromHours(1));
    }

    // Délka každé skladby z repa odpovídá referenčnímu přehrávači: libopenmpt (ffprobe -f libopenmpt, verze z ffmpeg
    // 7.1), u klisje.mod Impulse Tracker podle rozhodnutí R34 (nahrávka 13:21, libmodplug 801 s). Chrání pořadí
    // řádků a časování (Dxx, Bxx, EEx, E6x, Fxx) před regresí: chyba ve skoku se projeví změnou délky.
    [Theory]
    [MemberData(nameof(ReferenceDurations))]
    public void SongDuration_SupportedSong_MatchesReferencePlayer(
        string relativePath,
        double expectedSeconds,
        double toleranceSeconds)
    {
        var song = SongLoader.LoadFromFile(SongFiles.PathOf(relativePath));
        var player = new ModPlay();

        player.PrepareToPlay(song, 44100, 16, ChannelsVariation.Stereo, 64);

        player.SongDuration!.Value.TotalSeconds.Should().BeApproximately(expectedSeconds, toleranceSeconds);
    }

    // Tolerance 0,05 s pokryje zaokrouhlení; skladby se známou drobnou odchylkou od libopenmpt (do 0,18 s, příčina
    // neověřená, odložený nález 16) mají 0,2 s, klisje.mod 1 s (libmodplug hlásí celé sekundy).
    public static IEnumerable<object[]> ReferenceDurations()
    {
        const double exact = 0.05;
        const double knownDifference = 0.2;
        return new[]
        {
            new object[] { "9fingers.mod", 163.40, exact },
            new object[] { "big_time_sensuality.mod", 184.32, exact },
            new object[] { "bladerunner.mod", 130.56, exact },
            new object[] { "boesen.mod", 205.36, exact },
            new object[] { "brimble-superfrog-title.mod", 134.08, exact },
            new object[] { "chaos_engine_title.mod", 122.88, exact },
            new object[] { "cndmcrrp.mod", 207.30, exact },
            new object[] { "cyberotica.mod", 325.50, exact },
            new object[] { "desert1.mod", 245.54, exact },
            new object[] { "desert2.mod", 253.50, exact },
            new object[] { "desert3.mod", 286.74, exact },
            new object[] { "kefrens-remix.mod", 92.16, exact },
            new object[] { "klisje.mod", 801.0, 1.0 },
            new object[] { "lethal_end-hydra.mod", 20.48, exact },
            new object[] { "lethald2.mod", 320.92, exact },
            new object[] { "loader.mod", 122.88, exact },
            new object[] { "loadsong.mod", 57.60, exact },
            new object[] { "lotus2-title.mod", 168.96, exact },
            new object[] { "mortal_kombat_cia.mod", 190.74, knownDifference },
            new object[] { "remixedtitle.mod", 188.80, knownDifference },
            new object[] { "rythmizer-demo-xex-stereo.mod", 142.61, knownDifference },
            new object[] { "rythmizer-demo-xex.mod", 142.61, knownDifference },
            new object[] { "sahara.mod", 184.32, exact },
            new object[] { "space_debris.mod", 305.94, exact },
            new object[] { "teenagdi.mod", 134.93, exact },
            new object[] { "tequila.mod", 102.40, exact },
            new object[] { "testlast.mod", 163.40, exact },
            new object[] { "the_loop_-_loader.mod", 76.80, exact },
            new object[] { Path.Combine("TestFiles", "FastTracker", "8_belle-helene-8ch.md8"), 60.18, exact },
            new object[] { Path.Combine("TestFiles", "FastTracker", "Bud Rap.Bud Rap.Bud Rap-6ch.bud"), 156.00, exact },
            new object[] { Path.Combine("TestFiles", "FastTracker", "fatale-8ch.mod"), 153.76, exact },
            new object[] { Path.Combine("TestFiles", "FastTracker", "helion-8ch.mod"), 107.20, knownDifference },
            new object[] { Path.Combine("TestFiles", "FastTracker", "M-NBLUES-8ch.mod"), 171.56, exact },
            new object[] { Path.Combine("TestFiles", "FastTracker", "MOD_0-8ch.4C2"), 219.91, knownDifference },
            new object[] { Path.Combine("TestFiles", "FastTracker", "MOD_2-8ch.4C2"), 53.76, exact },
            new object[] { Path.Combine("TestFiles", "FastTracker", "OVERDRIV-8ch.FLX"), 138.24, exact },
            new object[] { Path.Combine("TestFiles", "FastTracker", "pitzdahero-6ch).ft"), 157.72, knownDifference },
            new object[] { Path.Combine("TestFiles", "Vibrato", "vibrato-01.mod"), 7.68, exact },
            new object[] { Path.Combine("TestFiles", "Vibrato", "vibrato-02.mod"), 7.68, exact },
            new object[] { Path.Combine("TestFiles", "Vibrato", "vibrato-03.mod"), 7.68, exact },
            new object[] { Path.Combine("TestFiles", "Vibrato", "vibrato-04.mod"), 7.68, exact }
        };
    }

    public static IEnumerable<object[]> SupportedSongs()
    {
        var mods = SongFiles.ModsDirectory();
        return Directory.GetFiles(mods, "*.mod")
            .Concat(Directory.GetFiles(Path.Combine(mods, "TestFiles", "FastTracker")))
            .Concat(Directory.GetFiles(Path.Combine(mods, "TestFiles", "Vibrato"), "*.mod"))
            .Concat(Directory.GetFiles(Path.Combine(mods, "TestFiles", "LaxityTracker2"), "*.unic"))
            .Concat(Directory.GetFiles(
                Path.Combine(mods, "TestFiles", "LaxityTracker1"),
                "*.lax",
                SearchOption.AllDirectories))
            .Select(path => new object[] { Path.GetRelativePath(mods, path) });
    }
}
