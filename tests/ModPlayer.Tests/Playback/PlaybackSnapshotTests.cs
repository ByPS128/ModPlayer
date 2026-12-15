using ModPlayer.Tests.TestData;
using NAudio.Wave;
using NSubstitute;

namespace ModPlayer.Tests.Playback;

public sealed class PlaybackSnapshotTests
{
    private const int Ticks = PlayerHarness.FramesPerTickAt125Bpm;

    // Dokud přehrávač nezpracoval žádný tick, snímek není. Chrání UI před stavem, který přehrávač ještě nemá.
    [Fact]
    public void GetPlaybackSnapshot_BeforeFirstTick_ReturnsNull()
    {
        var player = PlayerHarness.Prepare(new SongBuilder().Build());

        player.GetPlaybackSnapshot().Should().BeNull();
    }

    // Bez zvukového výstupu (export do WAV, testy) je snímek poslední zpracovaný tick: pozice, tick v řádku, speed
    // a tempo a pozice ve výstupu, kde tick začal. Chrání údaje, ze kterých UI kreslí pattern a hlavičku.
    [Fact]
    public void GetPlaybackSnapshot_WithoutWavePlayer_DescribesLastProcessedTick()
    {
        var player = PlayerHarness.Prepare(new SongBuilder().WithOrders(0, 1).Build());

        PlayerHarness.RenderTicks(player, 20);

        var snapshot = player.GetPlaybackSnapshot();
        snapshot.Should().NotBeNull();
        snapshot!.Order.Should().Be(0);
        snapshot.Pattern.Should().Be(0);
        snapshot.Row.Should().Be(3);
        snapshot.Tick.Should().Be(1);
        snapshot.Speed.Should().Be(6);
        snapshot.BeatsPerMinute.Should().Be(125);
        snapshot.OutputFrame.Should().Be(19 * Ticks);
    }

    // Pattern ve snímku je číslo patternu na hrané pozici, ne pozice samotná. Chrání pattern view, které podle něj
    // vybírá řádky k zobrazení.
    [Fact]
    public void GetPlaybackSnapshot_PatternFromOrderList()
    {
        var player = PlayerHarness.Prepare(new SongBuilder().WithOrders(1, 0).Build());

        PlayerHarness.RenderTicks(player, 1);

        player.GetPlaybackSnapshot()!.Pattern.Should().Be(1);
    }

    // Speed a tempo nastavené efektem Fxx v řádku jsou ve snímku téhož ticku. Chrání údaje v hlavičce UI.
    [Fact]
    public void GetPlaybackSnapshot_AfterSetSpeedAndTempo_ReportsNewValues()
    {
        var song = new SongBuilder()
            .WithNote(row: 0, track: 0, effect: 0x0F, parameter: 0x04)
            .WithNote(row: 0, track: 1, effect: 0x0F, parameter: 0x96)
            .Build();
        var player = PlayerHarness.Prepare(song);

        PlayerHarness.RenderTicks(player, 1);

        var snapshot = player.GetPlaybackSnapshot()!;
        snapshot.Speed.Should().Be(4);
        snapshot.BeatsPerMinute.Should().Be(150);
    }

    // F20 nastavuje speed 32, ne tempo 32 BPM: hranice je 0x20 včetně jako v Impulse Trackeru a ModPlugu (rozhodnutí
    // R34 podle nahrávky klisje.mod). Chrání skladby, které F20 používají jako krátkou pomlku a s tempem 32 BPM by
    // zbytek skladby hrály 3,9× pomaleji.
    [Fact]
    public void GetPlaybackSnapshot_AfterF20_SetsSpeedNotTempo()
    {
        var player = PlayerHarness.Prepare(new SongBuilder().WithNote(row: 0, track: 0, effect: 0x0F, parameter: 0x20).Build());

        PlayerHarness.RenderTicks(player, 1);

        var snapshot = player.GetPlaybackSnapshot()!;
        snapshot.Speed.Should().Be(32);
        snapshot.BeatsPerMinute.Should().Be(125);
    }

    // F21 a výš nastavuje tempo. Chrání tempo v BPM u ProTrackerových skladeb.
    [Fact]
    public void GetPlaybackSnapshot_AfterF21_SetsTempo()
    {
        var player = PlayerHarness.Prepare(new SongBuilder().WithNote(row: 0, track: 0, effect: 0x0F, parameter: 0x21).Build());

        PlayerHarness.RenderTicks(player, 1);

        var snapshot = player.GetPlaybackSnapshot()!;
        snapshot.Speed.Should().Be(6);
        snapshot.BeatsPerMinute.Should().Be(33);
    }

    // Snímek nese pro každý kanál hraný nástroj, periodu, hlasitost a zapnutí kanálu. Chrání VU, nástroje
    // a vypnuté kanály v UI.
    [Fact]
    public void GetPlaybackSnapshot_DescribesChannels()
    {
        var song = new SongBuilder()
            .WithInstrument(1, SongBuilder.Constant(1000, 50), volume: 40)
            .WithNote(row: 0, track: 1, period: 428, instrument: 1)
            .Build();
        var player = PlayerHarness.Prepare(song);
        song.TurnOnOffChannel(2, false);

        PlayerHarness.RenderTicks(player, 1);

        var channels = player.GetPlaybackSnapshot()!.Channels;
        channels.Should().HaveCount(4);
        channels[1].Should().Be(new ChannelSnapshot(
            InstrumentNumber: 1,
            Period: 428,
            Volume: 40,
            IsOn: true,
            LoopRow: 0,
            LoopCount: -1) { BasePeriod = 428 });
        channels[0].InstrumentNumber.Should().Be(0);
        channels[2].IsOn.Should().BeFalse();
    }

    // Snímek nese pozici, kterou přehrávač po hraném řádku opravdu zahraje, i se skokem Dxx. Chrání náhled plynulého
    // pattern view (rozhodnutí R39 a R40).
    [Fact]
    public void GetPlaybackSnapshot_NextPosition_FollowsPatternBreak()
    {
        var player = PlayerHarness.Prepare(new SongBuilder().WithOrders(0, 1).WithNote(row: 0, track: 0, effect: 0x0D, parameter: 0x05).Build());

        PlayerHarness.RenderTicks(player, 1);

        var snapshot = player.GetPlaybackSnapshot()!;
        snapshot.NextOrder.Should().Be(1);
        snapshot.NextRow.Should().Be(5);
    }

    // U smyčky E6x snímek nese návrat na začátek smyčky a stav smyčky kanálu (začátek a zbývající opakování).
    // Chrání náhled, který smyčky odehraje stejně jako přehrávač (rozhodnutí R40).
    [Fact]
    public void GetPlaybackSnapshot_PatternLoop_ReportsLoopStateAndJumpBack()
    {
        var song = new SongBuilder()
            .WithNote(row: 1, track: 0, effect: 0x0E, parameter: 0x60)
            .WithNote(row: 2, track: 0, effect: 0x0E, parameter: 0x62)
            .Build();
        var player = PlayerHarness.Prepare(song);

        PlayerHarness.RenderTicks(player, 2 * 6 + 1);

        var snapshot = player.GetPlaybackSnapshot()!;
        snapshot.Row.Should().Be(2);
        snapshot.NextRow.Should().Be(1);
        snapshot.Channels[0].LoopRow.Should().Be(1);
        snapshot.Channels[0].LoopCount.Should().Be(1);
    }

    // Snímek nese řádky, které opravdu hrály před hraným řádkem, nejstarší první. Chrání horní část plynulého
    // pattern view, která ukazuje skutečnou cestu i po skocích (rozhodnutí R41).
    [Fact]
    public void GetPlaybackSnapshot_History_ListsRowsPlayedBefore()
    {
        var player = PlayerHarness.Prepare(new SongBuilder().Build());

        PlayerHarness.RenderTicks(player, 3 * 6 + 1);

        player.GetPlaybackSnapshot()!.History.Should().Equal(
            new PlayedRow(0, 0),
            new PlayedRow(0, 1),
            new PlayedRow(0, 2));
    }

    // Řádek opakovaný zpožděním patternu (EEx) je v historii jednou. Chrání před zdvojenými řádky nahoře.
    [Fact]
    public void GetPlaybackSnapshot_History_DoesNotRepeatDelayedRow()
    {
        var player = PlayerHarness.Prepare(new SongBuilder().WithNote(row: 1, track: 0, effect: 0x0E, parameter: 0xE2).Build());

        PlayerHarness.RenderTicks(player, 4 * 6 + 1);

        var snapshot = player.GetPlaybackSnapshot()!;
        snapshot.Row.Should().Be(2);
        snapshot.History.Should().Equal(new PlayedRow(0, 0), new PlayedRow(0, 1));
    }

    // Historie drží posledních 64 řádků. Chrání paměť při dlouhém přehrávání.
    [Fact]
    public void GetPlaybackSnapshot_History_KeepsLast64Rows()
    {
        var player = PlayerHarness.Prepare(new SongBuilder().WithOrders(0, 1).Build());

        PlayerHarness.RenderTicks(player, 70 * 6 + 1);

        var history = player.GetPlaybackSnapshot()!.History;
        history.Should().HaveCount(64);
        history[0].Should().Be(new PlayedRow(0, 6));
        history[^1].Should().Be(new PlayedRow(1, 5));
    }

    // Mixer je o buffer zvukového výstupu napřed. Snímek proto odpovídá místu, které zvukovka právě přehrává
    // (IWavePosition), ne poslednímu namixovanému ticku. Chrání pattern view před předbíháním hudby o 300 ms.
    [Fact]
    public void GetPlaybackSnapshot_WhilePlaying_MatchesPositionHeardFromWavePlayer()
    {
        var wavePlayer = Substitute.For<IWavePlayer, IWavePosition>();
        var player = PrepareWithOutput(wavePlayer);
        player.Play();
        PlayerHarness.RenderTicks(player, 10);

        ((IWavePosition) wavePlayer).GetPosition().Returns(BytesOf(player, 3 * Ticks + Ticks / 2));

        var snapshot = player.GetPlaybackSnapshot()!;
        snapshot.OutputFrame.Should().Be(3 * Ticks);
        snapshot.Tick.Should().Be(3);
    }

    // Nový zvukový výstup po Stop počítá přehranou pozici znovu od nuly. Chrání synchronizaci po zastavení
    // a opětovném spuštění, kdy by se snímek jinak vybíral z místa na začátku skladby.
    [Fact]
    public void GetPlaybackSnapshot_AfterStopAndPlay_CountsPositionFromNewOutput()
    {
        var firstOutput = Substitute.For<IWavePlayer, IWavePosition>();
        var secondOutput = Substitute.For<IWavePlayer, IWavePosition>();
        var outputs = new Queue<IWavePlayer>(new[] { firstOutput, secondOutput });
        var player = new ModPlay(() => outputs.Dequeue());
        player.PrepareToPlay(new SongBuilder().Build(), PlayerHarness.SampleRate, 16, ChannelsVariation.Stereo, 64);
        player.Play();
        PlayerHarness.RenderTicks(player, 10);
        player.Stop();

        player.Play();
        PlayerHarness.RenderTicks(player, 2);
        ((IWavePosition) secondOutput).GetPosition().Returns(BytesOf(player, Ticks));

        player.GetPlaybackSnapshot()!.OutputFrame.Should().Be(11 * Ticks);
    }

    // Kdyby zvukovka hlásila místo starší než všechny uložené snímky, vrátí se nejstarší, ne nic. Chrání UI před
    // prázdnou obrazovkou při velkém bufferu výstupu.
    [Fact]
    public void GetPlaybackSnapshot_PositionOlderThanHistory_ReturnsOldestSnapshot()
    {
        var wavePlayer = Substitute.For<IWavePlayer, IWavePosition>();
        var player = PrepareWithOutput(wavePlayer);
        player.Play();
        PlayerHarness.RenderTicks(player, 300);

        ((IWavePosition) wavePlayer).GetPosition().Returns(0);

        var snapshot = player.GetPlaybackSnapshot()!;
        snapshot.OutputFrame.Should().BeGreaterThan(0);
        snapshot.OutputFrame.Should().BeLessThan(300 * Ticks);
    }

    // Nová skladba zahodí snímky předchozí. Chrání UI před zobrazením pozice ze staré skladby.
    [Fact]
    public void PrepareToPlay_ClearsSnapshots()
    {
        var player = PlayerHarness.Prepare(new SongBuilder().Build());
        PlayerHarness.RenderTicks(player, 5);

        player.PrepareToPlay(new SongBuilder().Build(), PlayerHarness.SampleRate, 16, ChannelsVariation.Stereo, 64);

        player.GetPlaybackSnapshot().Should().BeNull();
    }

    private static ModPlay PrepareWithOutput(IWavePlayer wavePlayer)
    {
        var player = new ModPlay(() => wavePlayer);
        player.PrepareToPlay(new SongBuilder().Build(), PlayerHarness.SampleRate, 16, ChannelsVariation.Stereo, 64);
        return player;
    }

    private static long BytesOf(ModPlay player, int frames)
    {
        return (long) frames * player.WaveFormat.BlockAlign;
    }
}
