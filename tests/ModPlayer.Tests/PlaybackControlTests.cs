using ModPlayer.Tests.TestData;
using NAudio.Wave;
using NSubstitute;

namespace ModPlayer.Tests;

public sealed class PlaybackControlTests
{
    private readonly List<IWavePlayer> createdPlayers = new();
    private readonly List<IWaveProvider> inputs = new();
    private readonly ModPlay player;

    public PlaybackControlTests()
    {
        player = new ModPlay(() =>
        {
            var wavePlayer = Substitute.For<IWavePlayer>();
            wavePlayer.When(output => output.Init(Arg.Any<IWaveProvider>()))
                .Do(call => inputs.Add(call.Arg<IWaveProvider>()));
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
        inputs.Single().WaveFormat.Should().Be(player.WaveFormat);
        var buffer = Enumerable.Repeat((byte) 0x7F, 408).ToArray();
        inputs[0].Read(buffer, 4, 400).Should().Be(400);
        buffer.Take(4).Concat(buffer.TakeLast(4)).Should().OnlyContain(value => value == 0x7F);
        buffer.Skip(4).Take(400).Should().OnlyContain(value => value == 0);
        player.GetPlaybackSnapshot().Should().NotBeNull();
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

    // Přepnutí za běhu otevře skutečný nový formát, zachová stav skladby a oddělí opožděné čtení starého zařízení.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ChangeOutput_PreservesTransportAndSongState(bool paused)
    {
        player.Play();
        PlayerHarness.RenderFrames(player, 6200);
        player.TurnOnOffChannel(1, false);
        player.SetEqualizer(5);
        player.SetEqualizerGain(2, 4);
        player.SetStereoPan(70);
        var snapshot = player.GetPlaybackSnapshot();
        if (paused)
        {
            player.Pause();
        }

        player.ChangeOutput(22050, ChannelsVariation.Mono);

        inputs.Should().HaveCount(2);
        inputs[1].WaveFormat.SampleRate.Should().Be(22050);
        inputs[1].WaveFormat.Channels.Should().Be(1);
        inputs[0].Read(new byte[400], 0, 400).Should().Be(0);
        createdPlayers[0].Received(1).Dispose();
        player.GetPlaybackSnapshot().Should().BeSameAs(snapshot);
        player.IsChannelOn(1).Should().BeFalse();
        player.StereoPan.Should().Be(70);
        player.GetEqualizerGain(2).Should().Be(4);
        player.IsPlaying.Should().BeTrue();
        player.IsPaused.Should().Be(paused);
        if (paused)
        {
            createdPlayers[1].DidNotReceive().Play();
            player.Resume();
        }

        createdPlayers[1].Received(1).Play();
        inputs[1].Read(new byte[4000], 0, 4000).Should().Be(4000);
        player.GetPlaybackSnapshot()!.SongTime.Should().BeGreaterThan(snapshot!.SongTime);
    }

    // Při změně mezi dvoukanálovými režimy se výstup nezahazuje, takže už napočítané vzorky dohrají.
    [Fact]
    public void ChangeOutput_SameDeviceFormat_KeepsOutput()
    {
        player.Play();
        player.ChangeOutput(44100, ChannelsVariation.Surround);
        createdPlayers.Should().ContainSingle();
        player.ChannelsKind.Should().Be(ChannelsVariation.Surround);
    }

    // Po změně frekvence uprostřed kroku musí znít stejné vzorky i efekty jako po stejně dlouhém hraní v cílové frekvenci.
    [Theory]
    [InlineData(44100, 22050)]
    [InlineData(22050, 44100)]
    public void ChangeOutput_MidTick_PreservesSamplePhaseAndEffectTiming(int from, int to)
    {
        var song = new SongBuilder()
            .WithInstrument(1, SongBuilder.SquareWave(256), loopLength: 256)
            .WithNote(0, 0, period: 428, instrument: 1, effect: 0x0A, parameter: 0x01)
            .Build();
        using var tested = PlayerHarness.Prepare(song, from, channels: ChannelsVariation.Mono);
        using var reference = PlayerHarness.Prepare(song, to, channels: ChannelsVariation.Mono);
        PlayerHarness.RenderFrames(tested, 543 * (from / 22050));
        PlayerHarness.RenderFrames(reference, 543 * (to / 22050));

        tested.ChangeOutput(to, ChannelsVariation.Mono);

        var expected = PlayerHarness.RenderFrames(reference, 6000);
        PlayerHarness.RenderFrames(tested, 6000).Should().Equal(expected);
    }

    // Po odmítnutí nového formátu zvukovkou zůstane funkční původní zařízení a jeho nastavení.
    [Fact]
    public void ChangeOutput_UnsupportedFormat_KeepsPreviousOutput()
    {
        var original = Substitute.For<IWavePlayer>();
        var rejected = Substitute.For<IWavePlayer>();
        rejected.When(device => device.Init(Arg.Any<IWaveProvider>())).Do(_ => throw new InvalidOperationException());
        var devices = new Queue<IWavePlayer>([original, rejected]);
        using var tested = new ModPlay(devices.Dequeue);
        tested.PrepareToPlay(new SongBuilder().Build(), 44100, 16, ChannelsVariation.Stereo, 64);
        tested.Play();

        var change = () => tested.ChangeOutput(22050, ChannelsVariation.Mono);
        change.Should().Throw<InvalidOperationException>();

        rejected.Received(1).Dispose();
        original.DidNotReceive().Stop();
        tested.WaveFormat.SampleRate.Should().Be(44100);
        tested.ChannelsKind.Should().Be(ChannelsVariation.Stereo);
        tested.IsPlaying.Should().BeTrue();
    }
}
