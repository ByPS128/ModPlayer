using ModPlayer.Tests.TestData;
using NAudio.Wave;
using NSubstitute;

namespace ModPlayer.Tests;

public sealed class PlaybackControlTests
{
    private readonly List<IWavePlayer> _createdPlayers = new();
    private readonly ModPlay _player;

    public PlaybackControlTests()
    {
        _player = new ModPlay(() =>
        {
            var wavePlayer = Substitute.For<IWavePlayer>();
            _createdPlayers.Add(wavePlayer);
            return wavePlayer;
        });
        _player.PrepareToPlay(new SongBuilder().Build(), 44100, 16, ChannelsVariation.Stereo, 64);
    }

    // Play spustí zvukový výstup napojený na přehrávač. Chrání základní spuštění přehrávání.
    [Fact]
    public void Play_StartsWavePlayerReadingFromModPlayer()
    {
        _player.Play();

        _createdPlayers.Should().ContainSingle();
        _createdPlayers[0].Received(1).Init(_player);
        _createdPlayers[0].Received(1).Play();
    }

    // Stop zastaví a uvolní zvukový výstup, který Play spustil. Chrání proti přehrávání, které nejde zastavit,
    // protože si Play výstup neuložil.
    [Fact]
    public void Stop_AfterPlay_StopsAndDisposesWavePlayer()
    {
        _player.Play();

        _player.Stop();

        _createdPlayers[0].Received(1).Stop();
        _createdPlayers[0].Received(1).Dispose();
    }

    // Po Stop jde přehrávání znovu spustit. Chrání proti příznaku „hraje“, který po Stop zůstal nastavený a další
    // Play ignoroval.
    [Fact]
    public void Play_AfterStop_StartsPlayingAgain()
    {
        _player.Play();
        _player.Stop();

        _player.Play();

        _createdPlayers.Should().HaveCount(2);
        _createdPlayers[1].Received(1).Play();
    }

    // Druhé Play během přehrávání nic nového nespouští.
    [Fact]
    public void Play_WhilePlaying_DoesNotStartSecondOutput()
    {
        _player.Play();

        _player.Play();

        _createdPlayers.Should().ContainSingle();
    }

    // Dispose zastaví přehrávání stejně jako Stop.
    [Fact]
    public void Dispose_WhilePlaying_StopsWavePlayer()
    {
        _player.Play();

        _player.Dispose();

        _createdPlayers[0].Received(1).Stop();
        _createdPlayers[0].Received(1).Dispose();
    }

    // Pause pozastaví zvukový výstup, nezastaví ho. Chrání pauzu, po které se pokračuje tam, kde se přestalo, a ne
    // znovu od místa, kam už mixer napočítal buffer dopředu.
    [Fact]
    public void Pause_WhilePlaying_PausesWavePlayer()
    {
        _player.Play();

        _player.Pause();

        _createdPlayers[0].Received(1).Pause();
        _createdPlayers[0].DidNotReceive().Stop();
        _player.IsPaused.Should().BeTrue();
    }

    // Resume po pauze rozjede stejný zvukový výstup (NAudio z pauzy pokračuje voláním Play). Chrání před založením
    // druhého výstupu, který by hrál souběžně s prvním.
    [Fact]
    public void Resume_AfterPause_ContinuesSameWavePlayer()
    {
        _player.Play();
        _player.Pause();

        _player.Resume();

        _createdPlayers.Should().ContainSingle();
        _createdPlayers[0].Received(2).Play();
        _player.IsPaused.Should().BeFalse();
    }

    // Play během pauzy pokračuje stejně jako Resume. Chrání před ignorovaným Play, protože přehrávač „pořád hraje“.
    [Fact]
    public void Play_WhilePaused_Resumes()
    {
        _player.Play();
        _player.Pause();

        _player.Play();

        _createdPlayers.Should().ContainSingle();
        _createdPlayers[0].Received(2).Play();
        _player.IsPaused.Should().BeFalse();
    }

    // Pauza bez přehrávání nic nedělá. Chrání před příznakem pauzy, který by po pozdějším Play zůstal viset.
    [Fact]
    public void Pause_WhenNotPlaying_DoesNothing()
    {
        _player.Pause();

        _player.IsPaused.Should().BeFalse();
        _createdPlayers.Should().BeEmpty();
    }

    // Stop během pauzy pauzu ukončí. Chrání další Play, které má založit nový výstup, ne obnovovat starý.
    [Fact]
    public void Stop_WhilePaused_ClearsPause()
    {
        _player.Play();
        _player.Pause();

        _player.Stop();
        _player.Play();

        _player.IsPaused.Should().BeFalse();
        _createdPlayers.Should().HaveCount(2);
    }
}
