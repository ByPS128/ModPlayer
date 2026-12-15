using ModPlayer.Tests.TestData;

namespace ModPlayer.Tests.Playback;

public sealed class SongDurationTests
{
    // Řádek při výchozím speed 6 a tempu 125 BPM trvá 6 × 0,02 s.
    private const double RowSeconds = 6 * 14188 / 709379.0;

    // Skladba bez skoků trvá do konce seznamu orderů. Chrání základní výpočet délky pro ukazatel průběhu.
    [Fact]
    public void SongDuration_SongWithoutJumps_LastsAllOrders()
    {
        var player = PlayerHarness.Prepare(new SongBuilder().WithOrders(0, 1).Build());

        player.SongDuration!.Value.TotalSeconds.Should().BeApproximately(128 * RowSeconds, 0.5e-7);
    }

    // Tempo nastavené efektem Fxx platí od dalšího ticku, stejně jako při přehrávání. Chrání shodu délky se
    // skutečně přehraným časem.
    [Fact]
    public void SongDuration_TempoChange_CountsNewTempoFromNextTick()
    {
        var song = new SongBuilder().WithNote(row: 0, track: 0, effect: 0x0F, parameter: 250).Build();

        var player = PlayerHarness.Prepare(song);

        var seconds = (14188 + (64 * 6 - 1) * 7094) / 709379.0;
        player.SongDuration!.Value.TotalSeconds.Should().BeApproximately(seconds, 0.5e-7);
    }

    // Skladba, která se smyčkou Bxx vrací na už hranou pozici, trvá jeden průchod do návratu. Chrání délku skladeb,
    // které se cyklí (jinak by se délka nedala spočítat).
    [Fact]
    public void SongDuration_BackwardJump_LastsUntilJumpBack()
    {
        var song = new SongBuilder()
            .WithOrders(0, 1, 2)
            .WithNote(row: 10, track: 0, effect: 0x0B, parameter: 1, pattern: 2)
            .Build();

        var player = PlayerHarness.Prepare(song);

        player.SongDuration!.Value.TotalSeconds.Should().BeApproximately((128 + 11) * RowSeconds, 0.5e-7);
    }

    // Skok Dxx na další order dopředu skladbu nekončí. Chrání před příliš krátkou délkou u skladeb s Dxx.
    [Fact]
    public void SongDuration_PatternBreak_ContinuesInNextOrder()
    {
        var song = new SongBuilder()
            .WithOrders(0, 1)
            .WithNote(row: 31, track: 0, effect: 0x0D, parameter: 0x10)
            .Build();

        var player = PlayerHarness.Prepare(song);

        player.SongDuration!.Value.TotalSeconds.Should().BeApproximately((32 + 54) * RowSeconds, 0.5e-7);
    }

    // Opakování smyčkou E6x je součást skladby, ne její konec. Chrání délku skladeb se smyčkami v patternu.
    [Fact]
    public void SongDuration_PatternLoop_CountsRepeatedRows()
    {
        var song = new SongBuilder()
            .WithNote(row: 0, track: 0, effect: 0x0E, parameter: 0x60)
            .WithNote(row: 3, track: 0, effect: 0x0E, parameter: 0x62)
            .Build();

        var player = PlayerHarness.Prepare(song);

        player.SongDuration!.Value.TotalSeconds.Should().BeApproximately((64 + 8) * RowSeconds, 0.5e-7);
    }

    // Výpočet délky přehraje skladbu nanečisto na kopii. Chrání originál před změnou finetune efektem E5x,
    // který by jinak zazněl dřív, než ho skladba zahraje.
    [Fact]
    public void PrepareToPlay_SongWithFinetuneEffect_DoesNotChangeInstruments()
    {
        var song = new SongBuilder()
            .WithInstrument(1, SongBuilder.Constant(100, 10))
            .WithNote(row: 40, track: 0, period: 428, instrument: 1, effect: 0x0E, parameter: 0x53)
            .Build();

        PlayerHarness.Prepare(song);

        song.Instruments[1].FineTune.Should().Be(0);
    }
}
