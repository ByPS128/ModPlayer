using ModPlayer.SongLoaders;
using ModPlayer.Tests.TestData;

namespace ModPlayer.Tests.SongLoaders;

public sealed class ProTrackerExportTests
{
    [Theory]
    [InlineData("checknobankh.unic")]
    [InlineData("Intro.unic")]
    [InlineData("Part2.unic")]
    [InlineData("HiddenPart.unic")]
    public void Save_ReloadPreservesNotesAndSamplePlayback(string name)
    {
        var song = SongLoader.LoadFromFile(SongFiles.PathOf("TestFiles/LaxityTracker2/" + name));
        var file = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".mod");
        try
        {
            var export = new ProTrackerExport(song);
            export.Save(file);
            var result = SongLoader.LoadFromFile(file);
            result.Mark.Should().Be("M.K.");
            result.Orders.Should().Equal(song.Orders);
            result.Length.Should().Be(song.Length);
            var originalNotes = song.Patterns.SelectMany(pattern => pattern.Row).SelectMany(row => row.Note);
            var exportedNotes = result.Patterns.SelectMany(pattern => pattern.Row).SelectMany(row => row.Note);
            foreach (var (original, saved) in originalNotes.Zip(exportedNotes))
            {
                saved.Period.Should().Be(original.Period);
                saved.InstrumentNumber.Should().Be(original.InstrumentNumber);
                saved.Effect.Should().Be(original.Effect);
                var value = saved.Effect == 13
                    ? saved.EffectParameterX * 10 + saved.EffectParameterY
                    : saved.EffectParameters;
                value.Should().Be(original.EffectParameters);
            }

            for (var i = 1; i < song.InstrumentsCount; i++)
            {
                var original = song.Instruments[i];
                var saved = result.Instruments[i];
                var firstPass = original.Data.AsSpan(0, original.Length);
                saved.Data.AsSpan(0, original.Length).SequenceEqual(firstPass).Should().BeTrue();
                if (original.LoopLength > 2)
                {
                    saved.LoopLength.Should().Be(original.LoopLength);
                    saved.LoopEnd.Should().Be(saved.Length);
                    var repeat = original.Data.AsSpan(original.LoopStart, original.LoopLength);
                    saved.Data.AsSpan(saved.LoopStart, saved.LoopLength).SequenceEqual(repeat).Should().BeTrue();
                }
            }

            var saveAgain = () => export.Save(file);
            saveAgain.Should().Throw<IOException>();
            export.Save(file, overwrite: true);
            SongLoader.LoadFromFile(file).Length.Should().Be(song.Length);
        }
        finally
        {
            File.Delete(file);
        }
    }
}
