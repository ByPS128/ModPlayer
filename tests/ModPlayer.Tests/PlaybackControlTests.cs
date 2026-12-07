using ModPlayer.Tests.TestData;
using NAudio.Wave;
using NSubstitute;

namespace ModPlayer.Tests;

public sealed class PlaybackControlTests
{
    private readonly List<IWavePlayer> createdPlayers = new();
    private readonly ModPlay player;

    public PlaybackControlTests()
    {
        player = new ModPlay(() =>
        {
            var wavePlayer = Substitute.For<IWavePlayer>();
            createdPlayers.Add(wavePlayer);
            return wavePlayer;
        });
        player.PrepareToPlay(new SongBuilder().Build(), 44100, 16, ChannelsVariation.Stereo, 64);
    }

    // Play spustí zvukový výstup napojený na přehrávač. Chrání základní spuštění přehrávání.
    [Fact]
    public void Play_StartsWavePlayerReadingFromModPlayer()
    {
        player.Play();

        createdPlayers.Should().ContainSingle();
        createdPlayers[0].Received(1).Init(player);
        createdPlayers[0].Received(1).Play();
    }

    // Stop zastaví a uvolní zvukový výstup, který Play spustil. Chrání proti přehrávání, které nejde zastavit,
    // protože si Play výstup neuložil.
    [Fact]
    public void Stop_AfterPlay_StopsAndDisposesWavePlayer()
    {
        player.Play();

        player.Stop();

        createdPlayers[0].Received(1).Stop();
        createdPlayers[0].Received(1).Dispose();
    }

    // Po Stop jde přehrávání znovu spustit. Chrání proti příznaku „hraje“, který po Stop zůstal nastavený a další
    // Play ignoroval.
    [Fact]
    public void Play_AfterStop_StartsPlayingAgain()
    {
        player.Play();
        player.Stop();

        player.Play();

        createdPlayers.Should().HaveCount(2);
        createdPlayers[1].Received(1).Play();
    }

    // Druhé Play během přehrávání nic nového nespouští.
    [Fact]
    public void Play_WhilePlaying_DoesNotStartSecondOutput()
    {
        player.Play();

        player.Play();

        createdPlayers.Should().ContainSingle();
    }

    // Dispose zastaví přehrávání stejně jako Stop.
    [Fact]
    public void Dispose_WhilePlaying_StopsWavePlayer()
    {
        player.Play();

        player.Dispose();

        createdPlayers[0].Received(1).Stop();
        createdPlayers[0].Received(1).Dispose();
    }

    // Pause pozastaví zvukový výstup, nezastaví ho. Chrání pauzu, po které se pokračuje tam, kde se přestalo, a ne
    // znovu od místa, kam už mixer napočítal buffer dopředu.
    [Fact]
    public void Pause_WhilePlaying_PausesWavePlayer()
    {
        player.Play();

        player.Pause();

        createdPlayers[0].Received(1).Pause();
        createdPlayers[0].DidNotReceive().Stop();
        player.IsPaused.Should().BeTrue();
    }

    // Resume po pauze rozjede stejný zvukový výstup (NAudio z pauzy pokračuje voláním Play). Chrání před založením
    // druhého výstupu, který by hrál souběžně s prvním.
    [Fact]
    public void Resume_AfterPause_ContinuesSameWavePlayer()
    {
        player.Play();
        player.Pause();

        player.Resume();

        createdPlayers.Should().ContainSingle();
        createdPlayers[0].Received(2).Play();
        player.IsPaused.Should().BeFalse();
    }

    // Play během pauzy pokračuje stejně jako Resume. Chrání před ignorovaným Play, protože přehrávač „pořád hraje“.
    [Fact]
    public void Play_WhilePaused_Resumes()
    {
        player.Play();
        player.Pause();

        player.Play();

        createdPlayers.Should().ContainSingle();
        createdPlayers[0].Received(2).Play();
        player.IsPaused.Should().BeFalse();
    }

    // Pauza bez přehrávání nic nedělá. Chrání před příznakem pauzy, který by po pozdějším Play zůstal viset.
    [Fact]
    public void Pause_WhenNotPlaying_DoesNothing()
    {
        player.Pause();

        player.IsPaused.Should().BeFalse();
        createdPlayers.Should().BeEmpty();
    }

    // Stop během pauzy pauzu ukončí. Chrání další Play, které má založit nový výstup, ne obnovovat starý.
    [Fact]
    public void Stop_WhilePaused_ClearsPause()
    {
        player.Play();
        player.Pause();

        player.Stop();
        player.Play();

        player.IsPaused.Should().BeFalse();
        createdPlayers.Should().HaveCount(2);
    }
}
