using ModPlayer.Tests.TestData;

namespace ModPlayer.Tests.Effects;

public sealed class NoteCutAndDelayTests
{
    // EC0 uřízne notu už v ticku 0, řádek je celý potichu. Chrání proti tomu, že tick 0 zpracovává jen UpdateRow,
    // a ořez s parametrem 0 se proto nikdy neprovedl.
    [Fact]
    public void NoteCut_TickZero_SilencesWholeRow()
    {
        var output = Render(effect: 0xE, parameter: 0xC0);

        output.Should().OnlyContain(b => b == 0, "EC0 cuts the note on tick 0");
    }

    // ED0 notu nezpozdí: zazní stejně jako nota bez efektu. Chrání proti ztlumení celého řádku, protože zpoždění
    // na tick 0 se v efektech ticku nikdy neodblokovalo.
    [Fact]
    public void NoteDelay_TickZero_PlaysLikeNoteWithoutEffect()
    {
        var expected = Render(effect: 0, parameter: 0);

        var output = Render(effect: 0xE, parameter: 0xD0);

        output.Should().Equal(expected);
    }

    // ED3 nechá notu zaznít až v ticku 3; ticky 0 až 2 jsou potichu. Chrání stávající chování zpoždění s nenulovým
    // parametrem při úpravě ED0.
    [Fact]
    public void NoteDelay_TickThree_IsSilentUntilTickThree()
    {
        var samples = PlayerHarness.ToInt16Samples(Render(effect: 0xE, parameter: 0xD3));
        var samplesPerTick = PlayerHarness.FramesPerTickAt125Bpm * 2;

        samples.Take(3 * samplesPerTick).Should().OnlyContain(sample => sample == 0);
        samples.Skip(3 * samplesPerTick).Should().Contain(sample => sample != 0);
    }

    private static byte[] Render(int effect, int parameter)
    {
        var song = new SongBuilder()
            .WithInstrument(1, SongBuilder.SquareWave(512), loopLength: 512)
            .WithNote(row: 0, track: 0, period: 428, instrument: 1, effect: effect, parameter: parameter)
            .Build();
        var player = PlayerHarness.Prepare(song);

        return PlayerHarness.RenderTicks(player, 6);
    }
}
