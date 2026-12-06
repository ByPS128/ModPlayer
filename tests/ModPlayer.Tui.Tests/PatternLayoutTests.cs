using ModPlayer.Tui.Logic;

namespace ModPlayer.Tui.Tests;

public sealed class PatternLayoutTests
{
    // Klasický styl ukazuje jen hraný pattern; řádky mimo něj jsou prázdné a značky napojení nejsou. Chrání původní
    // podobu pattern view, na kterou jde klávesou S přepnout zpátky.
    [Fact]
    public void Classic_ShowsOnlyCurrentPattern()
    {
        var song = TestSongs.WithOrders(0, 1);

        var lines = PatternLayout.Build(song, order: 0, row: 62, linesAbove: 1, linesBelow: 3, PatternViewMode.Classic);

        lines.Should().Equal(
            new PatternLine(0, 0, 61, false, false),
            new PatternLine(0, 0, 62, true, false),
            new PatternLine(0, 0, 63, false, false),
            null,
            null);
    }

    // Plynulý styl za koncem patternu pokračuje dalším orderem; jeho první řádek nese značku napojení (rozhodnutí
    // R38, podle Open Cubic Playeru). Chrání náhled, ve kterém je vidět, co zazní po konci patternu.
    [Fact]
    public void Sticky_BelowEndOfPattern_ContinuesWithNextOrder()
    {
        var song = TestSongs.WithOrders(0, 1);

        var lines = PatternLayout.Build(song, order: 0, row: 62, linesAbove: 0, linesBelow: 3, PatternViewMode.Sticky);

        lines.Should().Equal(
            new PatternLine(0, 0, 62, true, false),
            new PatternLine(0, 0, 63, false, false),
            new PatternLine(1, 1, 0, false, true),
            new PatternLine(1, 1, 1, false, false));
    }

    // Nad začátkem patternu je konec předchozího orderu; značka je na prvním řádku hraného patternu.
    [Fact]
    public void Sticky_AboveStartOfPattern_ShowsEndOfPreviousOrder()
    {
        var song = TestSongs.WithOrders(0, 1);

        var lines = PatternLayout.Build(song, order: 1, row: 1, linesAbove: 3, linesBelow: 0, PatternViewMode.Sticky);

        lines.Should().Equal(
            new PatternLine(0, 0, 62, false, false),
            new PatternLine(0, 0, 63, false, false),
            new PatternLine(1, 1, 0, false, true),
            new PatternLine(1, 1, 1, true, false));
    }

    // Nad začátkem skladby nic není: konec skladby nad prvním řádkem by mátl. Řádek 00 má značku i tady (Petr: „červeně
    // označuje 00 řádek“).
    [Fact]
    public void Sticky_AboveStartOfSong_IsEmpty()
    {
        var song = TestSongs.WithOrders(0, 1);

        var lines = PatternLayout.Build(song, order: 0, row: 0, linesAbove: 2, linesBelow: 0, PatternViewMode.Sticky);

        lines.Should().Equal(null, null, new PatternLine(0, 0, 0, true, true));
    }

    // Za posledním orderem pokračuje první, jako při opakování skladby.
    [Fact]
    public void Sticky_BelowEndOfSong_ContinuesWithFirstOrder()
    {
        var song = TestSongs.WithOrders(0, 1);

        var lines = PatternLayout.Build(song, order: 1, row: 63, linesAbove: 0, linesBelow: 1, PatternViewMode.Sticky);

        lines[1].Should().Be(new PatternLine(0, 0, 0, false, true));
    }

    // Náhled sleduje Dxx: po řádku se skokem následuje cílový řádek dalšího orderu se značkou (rozhodnutí R39).
    // Chrání náhled skladeb, které skáčou doprostřed patternu (cndmcrrp.mod).
    [Fact]
    public void Sticky_PatternBreak_ContinuesAtTargetRow()
    {
        var song = TestSongs.WithOrders(0, 1).WithEffect(pattern: 0, row: 10, track: 0, effect: 0x0D, parameter: 0x05);

        var lines = PatternLayout.Build(song, order: 0, row: 10, linesAbove: 0, linesBelow: 2, PatternViewMode.Sticky);

        lines.Should().Equal(
            new PatternLine(0, 0, 10, true, false),
            new PatternLine(1, 1, 5, false, true),
            new PatternLine(1, 1, 6, false, false));
    }

    // Dxx na posledním řádku jde do dalšího orderu, ne o jeden dál (stejně jako přehrávač po opravě R35).
    [Fact]
    public void NextPosition_PatternBreakOnLastRow_GoesToNextOrder()
    {
        var song = TestSongs.WithOrders(0, 1, 2).WithEffect(pattern: 0, row: 63, track: 0, effect: 0x0D, parameter: 0x05);

        PatternLayout.NextPosition(song, 0, 63).Should().Be((1, 5));
    }

    // Bxx skočí na začátek zadaného orderu.
    [Fact]
    public void NextPosition_PositionJump_GoesToRowZeroOfTargetOrder()
    {
        var song = TestSongs.WithOrders(0, 1, 2).WithEffect(pattern: 0, row: 10, track: 0, effect: 0x0B, parameter: 0x02);

        PatternLayout.NextPosition(song, 0, 10).Should().Be((2, 0));
    }

    // Bxx a Dxx na stejném řádku: order z Bxx, řádek z Dxx (ProTracker).
    [Fact]
    public void NextPosition_PositionJumpAndPatternBreak_CombinesOrderAndRow()
    {
        var song = TestSongs.WithOrders(0, 1, 2)
            .WithEffect(pattern: 0, row: 10, track: 0, effect: 0x0B, parameter: 0x02)
            .WithEffect(pattern: 0, row: 10, track: 1, effect: 0x0D, parameter: 0x05);

        PatternLayout.NextPosition(song, 0, 10).Should().Be((2, 5));
    }

    // Skok na řádku se zpožděním patternu (EEx) cílový řádek přeskočí (stejně jako přehrávač podle R36).
    [Fact]
    public void NextPosition_PatternBreakWithPatternDelay_SkipsTargetRow()
    {
        var song = TestSongs.WithOrders(0, 1)
            .WithEffect(pattern: 0, row: 10, track: 0, effect: 0x0D, parameter: 0x05)
            .WithEffect(pattern: 0, row: 10, track: 1, effect: 0x0E, parameter: 0xE1);

        PatternLayout.NextPosition(song, 0, 10).Should().Be((1, 6));
    }

    // Smyčky E6x náhled nepředvídá, pokračuje dalším řádkem (rozhodnutí R39).
    [Fact]
    public void NextPosition_PatternLoop_ContinuesWithNextRow()
    {
        var song = TestSongs.WithOrders(0, 1).WithEffect(pattern: 0, row: 10, track: 0, effect: 0x0E, parameter: 0x62);

        PatternLayout.NextPosition(song, 0, 10).Should().Be((0, 11));
    }
}
