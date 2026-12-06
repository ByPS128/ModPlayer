using ModPlayer.Models;
using ModPlayer.Tui.Logic;
using NSubstitute;

namespace ModPlayer.Tui.Tests;

public sealed class PlaybackSessionTests
{
    private static readonly string[] Playlist = { "a.mod", "b.mod", "c.mod" };

    private readonly IModPlayer _player = Substitute.For<IModPlayer>();
    private readonly Dictionary<string, Song> _songs = Playlist.ToDictionary(path => path, _ => TestSongs.Create());
    private readonly PlaybackSession _session;

    public PlaybackSessionTests()
    {
        _session = new PlaybackSession(_player, path => _songs.TryGetValue(path, out var song) ? song : throw new NotSupportedException("The song format is not supported."));
        _player.IsPlaying.Returns(true);
    }

    // Play připraví skladbu pro výstup UI (44,1 kHz, 16 bitů, stereo pan s výchozí hlasitostí 32 a panem 50)
    // a spustí ji. Chrání výchozí nastavení zvuku v UI.
    [Fact]
    public void Play_PreparesAndStartsSong()
    {
        _session.Play(Playlist, 1).Should().BeTrue();

        _player.Received(1).PrepareToPlay(_songs["b.mod"], 44100, 16, ChannelsVariation.StereoPan, 32);
        _player.Received(1).SetStereoPan(50);
        _player.Received(1).Play();
        _session.CurrentIndex.Should().Be(1);
        _session.CurrentSong.Should().BeSameAs(_songs["b.mod"]);
    }

    // Soubor, který nejde načíst, se přeskočí a hraje další; důvod se ukáže ve stavovém řádku. Chrání UI před
    // pádem na souboru, který není skladba.
    [Fact]
    public void Play_UnloadableSong_PlaysNextAndReportsReason()
    {
        var playlist = new[] { "broken.xm", "a.mod" };

        _session.Play(playlist, 0).Should().BeTrue();

        _session.CurrentFile.Should().Be("a.mod");
        _session.StatusMessage.Should().Contain("broken.xm").And.Contain("not supported");
    }

    // Když nejde načíst žádná skladba seznamu, přehrávání se zastaví a Play vrátí false. Chrání před nekonečným
    // zkoušením a před přehráváním staré skladby.
    [Fact]
    public void Play_NoLoadableSong_StopsAndReturnsFalse()
    {
        _session.Play(new[] { "x.xm", "y.s3m" }, 0).Should().BeFalse();

        _player.Received().Stop();
        _session.CurrentSong.Should().BeNull();
    }

    // Ekvalizér se založí při první skladbě (potřebuje vzorkovací frekvenci výstupu) a zůstane vypnutý. Chrání
    // panel ekvalizéru, který čte pásma z přehrávače.
    [Fact]
    public void Play_FirstSong_SetsUpDisabledEqualizer()
    {
        _player.EqualizerBandsCount.Returns(0);

        _session.Play(Playlist, 0);

        _player.Received(1).SetEqualizer(PlaybackSession.EqualizerBands);
        _player.Received().EqualizerEnabled = false;
    }

    // Po konci skladby (bez opakování) Update spustí další skladbu seznamu (rozhodnutí R21).
    [Fact]
    public void Update_SongEnded_PlaysNextSong()
    {
        _session.Play(Playlist, 0);
        _player.GetPlaybackSnapshot().Returns(Snapshot(hasEnded: true));

        _session.Update();

        _session.CurrentIndex.Should().Be(1);
    }

    // Za poslední skladbou seznamu pokračuje první.
    [Fact]
    public void Update_LastSongEnded_PlaysFirstSong()
    {
        _session.Play(Playlist, 2);
        _player.GetPlaybackSnapshot().Returns(Snapshot(hasEnded: true));

        _session.Update();

        _session.CurrentIndex.Should().Be(0);
    }

    // Dokud skladba hraje, Update nic nepřepíná. Chrání před přeskakováním skladeb.
    [Fact]
    public void Update_SongPlaying_KeepsSong()
    {
        _session.Play(Playlist, 0);
        _player.GetPlaybackSnapshot().Returns(Snapshot(hasEnded: false));

        _session.Update();

        _session.CurrentIndex.Should().Be(0);
    }

    // Během pauzy se na další skladbu nepřechází, i kdyby snímek hlásil konec.
    [Fact]
    public void Update_Paused_KeepsSong()
    {
        _session.Play(Playlist, 0);
        _player.IsPaused.Returns(true);
        _player.GetPlaybackSnapshot().Returns(Snapshot(hasEnded: true));

        _session.Update();

        _session.CurrentIndex.Should().Be(0);
    }

    // Předchozí skladba před první je poslední.
    [Fact]
    public void PreviousSong_OnFirstSong_PlaysLastSong()
    {
        _session.Play(Playlist, 0);

        _session.PreviousSong();

        _session.CurrentIndex.Should().Be(2);
    }

    // Šipky skáčou po orderech od právě slyšené pozice; za poslední order se neskáče. Chrání ovládání pozice.
    [Fact]
    public void NextOrder_JumpsFromHeardOrderAndStopsAtLast()
    {
        _session.Play(Playlist, 0);
        _player.GetPlaybackSnapshot().Returns(Snapshot(order: 1));

        _session.NextOrder();
        _player.Received(1).JumpToOrder(2);

        _player.GetPlaybackSnapshot().Returns(Snapshot(order: 2));
        _session.NextOrder();
        _player.DidNotReceive().JumpToOrder(3);
    }

    // Předchozí order na prvním skočí na jeho začátek.
    [Fact]
    public void PreviousOrder_OnFirstOrder_RestartsIt()
    {
        _session.Play(Playlist, 0);
        _player.GetPlaybackSnapshot().Returns(Snapshot(order: 0));

        _session.PreviousOrder();

        _player.Received(1).JumpToOrder(0);
    }

    // Klávesa kanálu přepne jeho zapnutí; kanál mimo skladbu se ignoruje. Chrání vypínání kanálů klávesami 1 až 9.
    [Fact]
    public void ToggleChannel_FlipsChannelAndIgnoresMissingOne()
    {
        _session.Play(Playlist, 0);
        _player.IsChannelOn(1).Returns(true);

        _session.ToggleChannel(1);
        _session.ToggleChannel(4);

        _player.Received(1).TurnOnOffChannel(1, false);
        _player.DidNotReceive().TurnOnOffChannel(4, Arg.Any<bool>());
    }

    // Hlasitost se krokuje po 4 a drží v rozsahu 0 až 64, nastavení platí i pro další skladby. Chrání šipky
    // hlasitosti.
    [Fact]
    public void ChangeMasterVolume_StepsAndClamps()
    {
        _session.Play(Playlist, 0);

        for (var i = 0; i < 10; i++)
        {
            _session.ChangeMasterVolume(PlaybackSession.VolumeStep);
        }

        _player.Received().SetMasterVolume(64);
        _session.NextSong();
        _player.Received(1).PrepareToPlay(_songs["b.mod"], 44100, 16, ChannelsVariation.StereoPan, 64);
    }

    // Stereo pan se krokuje po 10 a drží v rozsahu 0 až 100.
    [Fact]
    public void ChangeStereoPan_StepsAndClamps()
    {
        _session.Play(Playlist, 0);

        for (var i = 0; i < 6; i++)
        {
            _session.ChangeStereoPan(-PlaybackSession.StereoPanStep);
        }

        _player.Received().SetStereoPan(0);
        _player.DidNotReceive().SetStereoPan(-10);
    }

    // Opakování skladby a převzorkování se přepínají na přehrávači. Chrání klávesy R a I.
    [Fact]
    public void ToggleRepeatAndResampling_FlipPlayerSettings()
    {
        _player.RepeatSong = true;
        _player.ResamplingEnabled = false;

        _session.ToggleRepeat();
        _session.ToggleResampling();

        _player.RepeatSong.Should().BeFalse();
        _player.ResamplingEnabled.Should().BeTrue();
    }

    // Zisk pásma ekvalizéru se krokuje v rozsahu ±24 dB. Chrání šipky v panelu ekvalizéru.
    [Fact]
    public void ChangeEqualizerGain_ClampsToRange()
    {
        _player.EqualizerBandsCount.Returns(5);
        _player.GetEqualizerGain(2).Returns(23.5f);
        _session.SelectEqualizerBand(2);

        _session.ChangeEqualizerGain(PlaybackSession.EqualizerGainStep);

        _player.Received(1).SetEqualizerGain(2, 24f);
    }

    // Výběr pásma ekvalizéru zůstává v rozsahu pásem.
    [Fact]
    public void SelectEqualizerBand_StaysWithinBands()
    {
        _player.EqualizerBandsCount.Returns(5);

        _session.SelectEqualizerBand(10);
        _session.SelectedEqualizerBand.Should().Be(4);

        _session.SelectEqualizerBand(-10);
        _session.SelectedEqualizerBand.Should().Be(0);
    }

    private static PlaybackSnapshot Snapshot(int order = 0, bool hasEnded = false)
    {
        return new PlaybackSnapshot(0, order, 0, 0, 0, 6, 125, TimeSpan.Zero, hasEnded, Array.Empty<ChannelSnapshot>(), order, 1, Array.Empty<PlayedRow>());
    }
}
