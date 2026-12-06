using ModPlayer.Tests.TestData;

namespace ModPlayer.Tests;

public sealed class PlayerSmokeTests
{
    // Skladba bez not musí dát ticho a celý buffer. Chrání základní tok Read() a testovací pomůcky, na kterých stojí
    // ostatní testy přehrávače.
    [Fact]
    public void Read_SongWithoutNotes_ProducesSilence()
    {
        var song = new SongBuilder().Build();
        var player = PlayerHarness.Prepare(song);

        var output = PlayerHarness.RenderTicks(player, 12);

        output.Should().OnlyContain(b => b == 0, "a song without notes is silent");
    }

    // Nota s nástrojem se musí ozvat. Chrání, že SongBuilder skládá noty tak, jak je čte přehrávač.
    [Fact]
    public void Read_NoteWithInstrument_ProducesSound()
    {
        var song = new SongBuilder()
            .WithInstrument(1, SongBuilder.SquareWave(512), loopLength: 512)
            .WithNote(row: 0, track: 0, period: 428, instrument: 1)
            .Build();
        var player = PlayerHarness.Prepare(song);

        var output = PlayerHarness.RenderTicks(player, 6);

        output.Should().Contain(b => b != 0, "a played note produces non-zero samples");
    }
}
