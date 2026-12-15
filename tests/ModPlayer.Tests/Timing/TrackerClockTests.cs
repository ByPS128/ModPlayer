using ModPlayer.Models;
using ModPlayer.SongLoaders;
using ModPlayer.Tests.TestData;

namespace ModPlayer.Tests.Timing;

public sealed class TrackerClockTests
{
    [Theory]
    [InlineData(125, 14188)]
    [InlineData(250, 7094)]
    [InlineData(157, 11296)]
    public void ProTracker_UsesIntegerCiaLatchAndUnderflow(int bpm, int cycles)
    {
        new ProTrackerClock().GetTickCycles(bpm, 0).Should().Be(cycles);
    }

    [Fact]
    public void Laxity_UsesRecordedStartupAndFiveInterruptSequence()
    {
        var clock = new LaxityClock();
        var longer = Enumerable.Range(0, 272).Where(t => clock.GetTickCycles(125, t) == 14211);
        longer.Should().Equal(0, 256, 261, 266, 271);
        clock.GetTickCycles(125, 255).Should().Be(14210);
    }

    // Délky v celých snímcích z emulace původní rutiny. Reference zaokrouhluje na nejbližší snímek.
    [Theory]
    [InlineData("Intro", 10774019)]
    [InlineData("checknobankh", 11190104)]
    [InlineData("Part2", 12665392)]
    [InlineData("HiddenPart", 2063634)]
    public void Laxity_AnalyzedDurationMatchesRecordedEnd(string name, int frames)
    {
        var song = SongLoader.LoadFromFile(SongFiles.PathOf($"TestFiles/LaxityTracker2/{name}.unic"));
        using var player = PlayerHarness.Prepare(song);
        Math.Round(player.SongDuration!.Value.TotalSeconds * 44100).Should().Be(frames);
    }

    [Fact]
    public void HiddenPart_JumpRestoresPhaseAtOrderStart()
    {
        var song = SongLoader.LoadFromFile(SongFiles.PathOf("TestFiles/LaxityTracker2/HiddenPart.unic"));
        // Při jednom výstupním snímku za cyklus CIA lze rozlišit i jediný cyklus.
        using var player = PlayerHarness.Prepare(song, sampleRate: 709379);
        player.JumpToOrder(1);
        // Order 1 začíná krokem 288. Kroky 288, 289 a 290 mají po 14210 cyklech.
        PlayerHarness.RenderFrames(player, 3 * 14210 + 1);
        var snapshot = player.GetPlaybackSnapshot()!;
        snapshot.Order.Should().Be(1);
        snapshot.Tick.Should().Be(3);
        snapshot.OutputFrame.Should().Be(3 * 14210);
    }

    [Fact]
    public void HiddenPart_PlaybackAfterAnalysisHitsRecordedLastRow()
    {
        var song = SongLoader.LoadFromFile(SongFiles.PathOf("TestFiles/LaxityTracker2/HiddenPart.unic"));
        using var player = PlayerHarness.Prepare(song);
        var buffer = new byte[4096 * player.WaveFormat.BlockAlign];
        var remaining = 2060101;
        while (remaining > 0)
        {
            var count = Math.Min(4096, remaining);
            player.Read(buffer, 0, count * player.WaveFormat.BlockAlign);
            remaining -= count;
        }

        var snapshot = player.GetPlaybackSnapshot()!;
        snapshot.Order.Should().Be(8);
        snapshot.Row.Should().Be(63);
        snapshot.Tick.Should().Be(0);
        snapshot.OutputFrame.Should().BeInRange(2060099, 2060100);
    }
}
