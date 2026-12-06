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
}
