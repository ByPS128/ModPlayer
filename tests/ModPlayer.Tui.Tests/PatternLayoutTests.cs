using ModPlayer.Models;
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

        var lines = PatternLayout.Build(song, At(song, 0, 62), linesAbove: 1, linesBelow: 3, PatternViewMode.Classic);

        lines.Should().Equal(
            new PatternLine(0, 0, 61, false, false),
            new PatternLine(0, 0, 62, true, false),
            new PatternLine(0, 0, 63, false, false),
            null,
            null);
    }

    // Plynulý styl za koncem patternu pokračuje dalším orderem; řádek 00 nese značku napojení (rozhodnutí R38, podle
    // Open Cubic Playeru). Chrání náhled, ve kterém je vidět, co zazní po konci patternu.
    [Fact]
    public void Sticky_BelowEndOfPattern_ContinuesWithNextOrder()
    {
        var song = TestSongs.WithOrders(0, 1);

        var lines = PatternLayout.Build(song, At(song, 0, 62), linesAbove: 0, linesBelow: 3, PatternViewMode.Sticky);

        lines.Should().Equal(
            new PatternLine(0, 0, 62, true, false),
            new PatternLine(0, 0, 63, false, false),
            new PatternLine(1, 1, 0, false, true),
            new PatternLine(1, 1, 1, false, false));
    }

    // Nad hraným řádkem jsou řádky, které opravdu hrály (historie z přehrávače, rozhodnutí R41); řádek 00 má značku.
    [Fact]
    public void Sticky_Above_ShowsPlayedHistory()
    {
        var song = TestSongs.WithOrders(0, 1);
        var snapshot = At(
            song,
            1,
            1,
            history: new[] { new PlayedRow(0, 62), new PlayedRow(0, 63), new PlayedRow(1, 0) });

        var lines = PatternLayout.Build(song, snapshot, linesAbove: 3, linesBelow: 0, PatternViewMode.Sticky);

        lines.Should().Equal(
            new PatternLine(0, 0, 62, false, false),
            new PatternLine(0, 0, 63, false, false),
            new PatternLine(1, 1, 0, false, true),
            new PatternLine(1, 1, 1, true, false));
    }

    // Po skoku doprostřed patternu jsou nahoře řádky před skokem, ne nepřehrané řádky cílového patternu; hraný řádek
    // (cíl skoku) má značku. Chrání pravdivou cestu nahoře (cndmcrrp.mod skáče D32).
    [Fact]
    public void Sticky_AboveAfterJump_ShowsRowsBeforeJump()
    {
        var song = TestSongs.WithOrders(0, 1);
        var snapshot = At(song, 1, 32, history: new[] { new PlayedRow(0, 62), new PlayedRow(0, 63) });

        var lines = PatternLayout.Build(song, snapshot, linesAbove: 2, linesBelow: 0, PatternViewMode.Sticky);

        lines.Should().Equal(
            new PatternLine(0, 0, 62, false, false),
            new PatternLine(0, 0, 63, false, false),
            new PatternLine(1, 1, 32, true, true));
    }

    // Kratší historie (začátek skladby) nechá nahoře prázdné řádky. Řádek 00 má značku i tady (Petr: „červeně
    // označuje 00 řádek“).
    [Fact]
    public void Sticky_AboveStartOfSong_IsEmpty()
    {
        var song = TestSongs.WithOrders(0, 1);

        var lines = PatternLayout.Build(song, At(song, 0, 0), linesAbove: 2, linesBelow: 0, PatternViewMode.Sticky);

        lines.Should().Equal(null, null, new PatternLine(0, 0, 0, true, true));
    }

    // Za posledním orderem pokračuje první, jako při opakování skladby.
    [Fact]
    public void Sticky_BelowEndOfSong_ContinuesWithFirstOrder()
    {
        var song = TestSongs.WithOrders(0, 1);

        var lines = PatternLayout.Build(song, At(song, 1, 63), linesAbove: 0, linesBelow: 1, PatternViewMode.Sticky);

        lines[1].Should().Be(new PatternLine(0, 0, 0, false, true));
    }

    // První řádek pod hraným je pozice, kterou spočítal přehrávač (zná i stav smyček a zpoždění). Chrání náhled před
    // odhadem, který by se s přehrávačem rozešel.
    [Fact]
    public void Sticky_BelowCurrentRow_StartsAtPlayerNextPosition()
    {
        var song = TestSongs.WithOrders(0, 1);

        var lines = PatternLayout.Build(
            song,
            At(song, 0, 3, next: (0, 1)),
            linesAbove: 0,
            linesBelow: 2,
            PatternViewMode.Sticky);

        lines.Should().Equal(
            new PatternLine(0, 0, 3, true, false),
            new PatternLine(0, 0, 1, false, true),
            new PatternLine(0, 0, 2, false, false));
    }

    // Náhled odehraje smyčku E6x i s počítáním opakování, jak ji zahraje přehrávač (rozhodnutí R40): E60 na řádku 1
    // a E62 na řádku 3 hrají řádky 1 až 3 třikrát, pak řádek 4.
    [Fact]
    public void Sticky_PatternLoop_RepeatsLikePlayer()
    {
        var song = TestSongs.WithOrders(0, 1)
            .WithEffect(pattern: 0, row: 1, track: 0, effect: 0x0E, parameter: 0x60)
            .WithEffect(pattern: 0, row: 3, track: 0, effect: 0x0E, parameter: 0x62);
        var snapshot = At(song, 0, 2, next: (0, 3), loops: new[] { (1, -1) });

        var rows = PatternLayout.Build(song, snapshot, linesAbove: 0, linesBelow: 8, PatternViewMode.Sticky)
            .Skip(1)
            .Select(line => line!.Value.Row);

        rows.Should().Equal(3, 1, 2, 3, 1, 2, 3, 4);
    }

    // Uprostřed smyčky náhled pokračuje se zbývajícím počtem opakování ze snímku.
    [Fact]
    public void Sticky_PatternLoopInProgress_UsesRemainingCount()
    {
        var song = TestSongs.WithOrders(0, 1)
            .WithEffect(pattern: 0, row: 1, track: 0, effect: 0x0E, parameter: 0x60)
            .WithEffect(pattern: 0, row: 3, track: 0, effect: 0x0E, parameter: 0x62);
        var snapshot = At(song, 0, 2, next: (0, 3), loops: new[] { (1, 1) });

        var rows = PatternLayout.Build(song, snapshot, linesAbove: 0, linesBelow: 5, PatternViewMode.Sticky)
            .Skip(1)
            .Select(line => line!.Value.Row);

        rows.Should().Equal(3, 1, 2, 3, 4);
    }

    // Náhled sleduje Dxx: po řádku se skokem následuje cílový řádek dalšího orderu se značkou (rozhodnutí R39).
    // Chrání náhled skladeb, které skáčou doprostřed patternu (cndmcrrp.mod).
    [Fact]
    public void Sticky_PatternBreakFurtherDown_ContinuesAtTargetRow()
    {
        var song = TestSongs.WithOrders(0, 1).WithEffect(pattern: 0, row: 11, track: 0, effect: 0x0D, parameter: 0x05);

        var lines = PatternLayout.Build(song, At(song, 0, 10), linesAbove: 0, linesBelow: 3, PatternViewMode.Sticky);

        lines.Should().Equal(
            new PatternLine(0, 0, 10, true, false),
            new PatternLine(0, 0, 11, false, false),
            new PatternLine(1, 1, 5, false, true),
            new PatternLine(1, 1, 6, false, false));
    }

    // Dxx na posledním řádku jde do dalšího orderu, ne o jeden dál (stejně jako přehrávač po opravě R35).
    [Fact]
    public void NextPosition_PatternBreakOnLastRow_GoesToNextOrder()
    {
        var song = TestSongs.WithOrders(0, 1, 2).WithEffect(
            pattern: 0,
            row: 63,
            track: 0,
            effect: 0x0D,
            parameter: 0x05);

        PatternLayout.NextPosition(song, 0, 63).Should().Be((1, 5));
    }

    // Bxx skočí na začátek zadaného orderu.
    [Fact]
    public void NextPosition_PositionJump_GoesToRowZeroOfTargetOrder()
    {
        var song = TestSongs.WithOrders(0, 1, 2).WithEffect(
            pattern: 0,
            row: 10,
            track: 0,
            effect: 0x0B,
            parameter: 0x02);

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

    // Smyčka bez E60 se vrací na řádek 0 jako v přehrávači (začátek smyčky je výchozí 0).
    [Fact]
    public void NextPosition_PatternLoopWithoutStart_JumpsToRowZero()
    {
        var song = TestSongs.WithOrders(0, 1).WithEffect(pattern: 0, row: 10, track: 0, effect: 0x0E, parameter: 0x62);

        PatternLayout.NextPosition(song, 0, 10).Should().Be((0, 0));
    }

    // Snímek pro testy: hraná pozice, pozice, kterou přehrávač zahraje jako další (výchozí podle náhledu), historie
    // a stav smyček kanálů (začátek, zbývající opakování).
    private static PlaybackSnapshot At(
        Song song,
        int order,
        int row,
        (int Order, int Row)? next = null,
        PlayedRow[]? history = null,
        (int Row, int Count)[]? loops = null)
    {
        var (nextOrder, nextRow) = next ?? PatternLayout.NextPosition(song, order, row);
        var channels = Enumerable.Range(0, song.NumberOfTracks)
            .Select(track => Channel(loops, track))
            .ToArray();
        return new PlaybackSnapshot(
            0,
            order,
            song.Orders[order],
            row,
            0,
            6,
            125,
            TimeSpan.Zero,
            false,
            channels,
            nextOrder,
            nextRow,
            history ?? Array.Empty<PlayedRow>());
    }

    // Kanál snímku se stavem smyčky ze zadání; kanál bez zadané smyčky ji nemá (-1).
    private static ChannelSnapshot Channel((int Row, int Count)[]? loops, int track)
    {
        return loops is not null && track < loops.Length
            ? new ChannelSnapshot(0, 0, 0, true, loops[track].Row, loops[track].Count)
            : new ChannelSnapshot(0, 0, 0, true, 0, -1);
    }
}
