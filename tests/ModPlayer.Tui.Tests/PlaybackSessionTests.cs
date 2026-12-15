using ModPlayer.Models;
using ModPlayer.Tui.Logic;
using NSubstitute;

namespace ModPlayer.Tui.Tests;

public sealed class PlaybackSessionTests
{
    private static readonly string[] Playlist = { "a.mod", "b.mod", "c.mod" };

    private readonly IModPlayer player = Substitute.For<IModPlayer>();
    private readonly Dictionary<string, Song> songs = Playlist.ToDictionary(path => path, _ => TestSongs.Create());
    private readonly PlaybackSession session;

    public PlaybackSessionTests()
    {
        session = new PlaybackSession(
            player,
            path => songs.TryGetValue(path, out var song) ? song : throw new NotSupportedException("The song format is not supported."));
        player.IsPlaying.Returns(true);
    }

    // Play připraví skladbu pro výstup UI (44,1 kHz, 16 bitů, stereo pan s výchozí hlasitostí 32 a panem 50)
    // a spustí ji. Chrání výchozí nastavení zvuku v UI.
    [Fact]
    public void Play_PreparesAndStartsSong()
    {
        session.Play(Playlist, 1).Should().BeTrue();

        player.Received(1).PrepareToPlay(songs["b.mod"], 44100, 16, ChannelsVariation.StereoPan, 32);
        player.Received(1).SetStereoPan(50);
        player.Received(1).Play();
        session.CurrentIndex.Should().Be(1);
        session.CurrentSong.Should().BeSameAs(songs["b.mod"]);
    }

    // Soubor, který nejde načíst, se přeskočí a hraje další; důvod se ukáže ve stavovém řádku. Chrání UI před
    // pádem na souboru, který není skladba.
    [Fact]
    public void Play_UnloadableSong_PlaysNextAndReportsReason()
    {
        var playlist = new[] { "broken.xm", "a.mod" };

        session.Play(playlist, 0).Should().BeTrue();

        session.CurrentFile.Should().Be("a.mod");
        session.StatusMessage.Should().Contain("broken.xm").And.Contain("not supported");
    }

    // Když nejde načíst žádná skladba seznamu, přehrávání se zastaví a Play vrátí false. Chrání před nekonečným
    // zkoušením a před přehráváním staré skladby.
    [Fact]
    public void Play_NoLoadableSong_StopsAndReturnsFalse()
    {
        session.Play(new[] { "x.xm", "y.s3m" }, 0).Should().BeFalse();

        player.Received().Stop();
        session.CurrentSong.Should().BeNull();
    }

    // Ekvalizér se založí při první skladbě (potřebuje vzorkovací frekvenci výstupu) a zůstane vypnutý. Chrání
    // panel ekvalizéru, který čte pásma z přehrávače.
    [Fact]
    public void Play_FirstSong_SetsUpDisabledEqualizer()
    {
        player.EqualizerBandsCount.Returns(0);

        session.Play(Playlist, 0);

        player.Received(1).SetEqualizer(PlaybackSession.EqualizerBands);
        player.Received().EqualizerEnabled = false;
    }

    // Po konci skladby (bez opakování) Update spustí další skladbu seznamu (rozhodnutí R21).
    [Fact]
    public void Update_SongEnded_PlaysNextSong()
    {
        session.Play(Playlist, 0);
        player.GetPlaybackSnapshot().Returns(Snapshot(hasEnded: true));

        session.Update();

        session.CurrentIndex.Should().Be(1);
    }

    // Za poslední skladbou seznamu pokračuje první.
    [Fact]
    public void Update_LastSongEnded_PlaysFirstSong()
    {
        session.Play(Playlist, 2);
        player.GetPlaybackSnapshot().Returns(Snapshot(hasEnded: true));

        session.Update();

        session.CurrentIndex.Should().Be(0);
    }

    // Dokud skladba hraje, Update nic nepřepíná. Chrání před přeskakováním skladeb.
    [Fact]
    public void Update_SongPlaying_KeepsSong()
    {
        session.Play(Playlist, 0);
        player.GetPlaybackSnapshot().Returns(Snapshot(hasEnded: false));

        session.Update();

        session.CurrentIndex.Should().Be(0);
    }

    // Během pauzy se na další skladbu nepřechází, i kdyby snímek hlásil konec.
    [Fact]
    public void Update_Paused_KeepsSong()
    {
        session.Play(Playlist, 0);
        player.IsPaused.Returns(true);
        player.GetPlaybackSnapshot().Returns(Snapshot(hasEnded: true));

        session.Update();

        session.CurrentIndex.Should().Be(0);
    }

    // Předchozí skladba před první je poslední.
    [Fact]
    public void PreviousSong_OnFirstSong_PlaysLastSong()
    {
        session.Play(Playlist, 0);

        session.PreviousSong();

        session.CurrentIndex.Should().Be(2);
    }

    // Šipky skáčou po orderech od právě slyšené pozice; za poslední order se neskáče. Chrání ovládání pozice.
    [Fact]
    public void NextOrder_JumpsFromHeardOrderAndStopsAtLast()
    {
        session.Play(Playlist, 0);
        player.GetPlaybackSnapshot().Returns(Snapshot(order: 1));

        session.NextOrder();
        player.Received(1).JumpToOrder(2);

        player.GetPlaybackSnapshot().Returns(Snapshot(order: 2));
        session.NextOrder();
        player.DidNotReceive().JumpToOrder(3);
    }

    // Předchozí order na prvním skočí na jeho začátek.
    [Fact]
    public void PreviousOrder_OnFirstOrder_RestartsIt()
    {
        session.Play(Playlist, 0);
        player.GetPlaybackSnapshot().Returns(Snapshot(order: 0));

        session.PreviousOrder();

        player.Received(1).JumpToOrder(0);
    }

    // Klávesa kanálu přepne jeho zapnutí; kanál mimo skladbu se ignoruje. Chrání vypínání kanálů klávesami 1 až 9.
    [Fact]
    public void ToggleChannel_FlipsChannelAndIgnoresMissingOne()
    {
        session.Play(Playlist, 0);
        player.IsChannelOn(1).Returns(true);

        session.ToggleChannel(1);
        session.ToggleChannel(4);

        player.Received(1).TurnOnOffChannel(1, false);
        player.DidNotReceive().TurnOnOffChannel(4, Arg.Any<bool>());
    }

    // Hlasitost se krokuje po 4 a drží v rozsahu 0 až 64, nastavení platí i pro další skladby. Chrání šipky
    // hlasitosti.
    [Fact]
    public void ChangeMasterVolume_StepsAndClamps()
    {
        session.Play(Playlist, 0);

        for (var i = 0; i < 10; i++)
        {
            session.ChangeMasterVolume(PlaybackSession.VolumeStep);
        }

        player.Received().SetMasterVolume(64);
        session.NextSong();
        player.Received(1).PrepareToPlay(songs["b.mod"], 44100, 16, ChannelsVariation.StereoPan, 64);
    }

    // Stereo pan se krokuje po 10 a drží v rozsahu 0 až 100.
    [Fact]
    public void ChangeStereoPan_StepsAndClamps()
    {
        session.Play(Playlist, 0);

        for (var i = 0; i < 6; i++)
        {
            session.ChangeStereoPan(-PlaybackSession.StereoPanStep);
        }

        player.Received().SetStereoPan(0);
        player.DidNotReceive().SetStereoPan(-10);
    }

    // Ovládání projde všemi režimy, oběma frekvencemi a přenese zvolený výstup na další skladbu.
    [Fact]
    public void OutputKeys_CycleModesAndRatesAndCarrySelectionToNextSong()
    {
        session.Play(Playlist, 0);
        session.ToggleSampleRate();
        foreach (var mode in new[] { ChannelsVariation.Surround, ChannelsVariation.Mono, ChannelsVariation.Stereo, ChannelsVariation.StereoPan })
        {
            session.CycleOutputMode();
            session.OutputMode.Should().Be(mode);
            player.Received().ChangeOutput(22050, mode);
        }

        session.CycleOutputMode();
        session.NextSong();
        player.Received(1).PrepareToPlay(songs["b.mod"], 22050, 16, ChannelsVariation.Surround, 32);
        session.ToggleSampleRate();
        player.Received(1).ChangeOutput(44100, ChannelsVariation.Surround);
    }

    // Odmítnutá změna má zobrazit chybu a příští skladba se musí otevřít s posledním funkčním nastavením.
    [Fact]
    public void OutputKeys_DeviceError_ReportsFailureAndKeepsSettings()
    {
        session.Play(Playlist, 0);
        player.When(p => p.ChangeOutput(22050, ChannelsVariation.StereoPan))
            .Do(_ => throw new InvalidOperationException("Device unavailable"));

        session.ToggleSampleRate();

        session.StatusMessage.Should().Contain("Device unavailable");
        session.SampleRate.Should().Be(44100);
        session.NextSong();
        player.Received(1).PrepareToPlay(songs["b.mod"], 44100, 16, ChannelsVariation.StereoPan, 32);
    }

    // Změna šířky má účinek jen v nastavitelném stereu a jiný režim si dřívější šířku nesmí přepsat.
    [Fact]
    public void ChangeStereoPan_OtherMode_PreservesSelectedSeparation()
    {
        session.Play(Playlist, 0);
        session.ChangeStereoPan(10);
        session.CycleOutputMode();
        session.ChangeStereoPan(10);
        session.NextSong();

        player.DidNotReceive().SetStereoPan(70);
        player.Received(2).SetStereoPan(60);
    }

    // Opakování skladby a převzorkování se přepínají na přehrávači. Chrání klávesy R a I.
    [Fact]
    public void ToggleRepeatAndResampling_FlipPlayerSettings()
    {
        player.RepeatSong = true;
        player.ResamplingEnabled = false;

        session.ToggleRepeat();
        session.ToggleResampling();

        player.RepeatSong.Should().BeFalse();
        player.ResamplingEnabled.Should().BeTrue();
    }

    // Zisk pásma ekvalizéru se krokuje v rozsahu ±24 dB. Chrání šipky v panelu ekvalizéru.
    [Fact]
    public void ChangeEqualizerGain_ClampsToRange()
    {
        player.EqualizerBandsCount.Returns(5);
        player.GetEqualizerGain(2).Returns(23.5f);
        session.SelectEqualizerBand(2);

        session.ChangeEqualizerGain(PlaybackSession.EqualizerGainStep);

        player.Received(1).SetEqualizerGain(2, 24f);
    }

    // Výběr pásma ekvalizéru zůstává v rozsahu pásem.
    [Fact]
    public void SelectEqualizerBand_StaysWithinBands()
    {
        player.EqualizerBandsCount.Returns(5);

        session.SelectEqualizerBand(10);
        session.SelectedEqualizerBand.Should().Be(4);

        session.SelectEqualizerBand(-10);
        session.SelectedEqualizerBand.Should().Be(0);
    }

    private static PlaybackSnapshot Snapshot(int order = 0, bool hasEnded = false)
    {
        return new PlaybackSnapshot(
            0,
            order,
            0,
            0,
            0,
            6,
            125,
            TimeSpan.Zero,
            hasEnded,
            Array.Empty<ChannelSnapshot>(),
            order,
            1,
            Array.Empty<PlayedRow>());
    }
}
