using ModPlayer.Tests.TestData;

namespace ModPlayer.Tests.Effects;

public sealed class RetrigNoteTests
{
    // E90 (retrig s intervalem 0) notu nikdy znovu nespustí, hraje tedy stejně jako nota bez efektu. Chrání proti
    // pádu na dělení nulou v efektech ticku.
    [Fact]
    public void RetrigNote_ZeroInterval_PlaysLikeNoteWithoutEffect()
    {
        var expected = Render(effect: 0, parameter: 0);

        var output = Render(effect: 0xE, parameter: 0x90);

        output.Should().Equal(expected, "retrigger with interval 0 never retriggers the note");
    }

    private static byte[] Render(int effect, int parameter)
    {
        var song = new SongBuilder()
            .WithInstrument(1, SongBuilder.SquareWave(4096))
            .WithNote(row: 0, track: 0, period: 428, instrument: 1, effect: effect, parameter: parameter)
            .Build();
        var player = PlayerHarness.Prepare(song);

        return PlayerHarness.RenderTicks(player, 6);
    }
}
