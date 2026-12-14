using ModPlayer.Models;
using ModPlayer.Tests.TestData;
using NAudio.Wave;
using NSubstitute;

namespace ModPlayer.Tests.Playback;

public sealed class ChannelSamplesTests
{
    // Vzorek 50 nástroje s hlasitostí 64 při hlavní hlasitosti 64: 64 × 64 × 50 / 64.
    private const short ToneSample = 3200;
    private const int Ticks = PlayerHarness.FramesPerTickAt125Bpm;

    [Fact]
    public void FullSampleBeforeLoop_PlaysTailOnceThenRepeatsAcrossReads()
    {
        byte[] data = [10, 10, 20, 20, 20, 20, 30, 30];
        var song = new SongBuilder()
            .WithInstrument(1, data, loopStart: 2, loopLength: 4)
            .WithNote(row: 0, track: 1, period: 428, instrument: 1)
            .Build();
        song.Instruments[1].PlayFullSampleBeforeLoop = true;
        var player = PlayerHarness.Prepare(song);
        player.ResamplingEnabled = false;
        player.ChannelSamplesEnabled = true;
        PlayerHarness.RenderFrames(player, 160, 7);
        var samples = new short[160];
        player.CopyChannelSamples(1, samples);
        var runs = samples.Where((sample, index) => index == 0 || samples[index - 1] != sample);
        runs.Should().Equal(640, 1280, 1920, 1280);
    }

    // Bez zapnutí mixer vzorky kanálů neukládá (nic to nestojí) a kopie je ticho. Chrání výkon přehrávače bez UI.
    [Fact]
    public void CopyChannelSamples_Disabled_ReturnsFalseAndSilence()
    {
        var player = PlayerHarness.Prepare(ToneSong());
        PlayerHarness.RenderTicks(player, 2);
        var samples = new short[100];
        samples.AsSpan().Fill(1);

        var copied = player.CopyChannelSamples(0, samples);

        copied.Should().BeFalse();
        samples.Should().OnlyContain(sample => sample == 0);
    }

    // Se zapnutými vzorky dostane každý kanál svůj průběh po hlasitosti, tichý kanál nuly. Chrání osciloskop a VU
    // kanálů v UI (rozhodnutí R25).
    [Fact]
    public void CopyChannelSamples_Enabled_ReturnsSamplesOfEachChannel()
    {
        var player = PlayerHarness.Prepare(ToneSong());
        player.ChannelSamplesEnabled = true;
        PlayerHarness.RenderTicks(player, 2);
        var playing = new short[100];
        var silent = new short[100];

        player.CopyChannelSamples(1, playing).Should().BeTrue();
        player.CopyChannelSamples(0, silent);

        playing.Should().OnlyContain(sample => sample == ToneSample);
        silent.Should().OnlyContain(sample => sample == 0);
    }

    // Zapnutí před PrepareToPlay platí i pro připravenou skladbu. Chrání pořadí volání, ve kterém UI přehrávač
    // nastaví jednou a pak mění skladby.
    [Fact]
    public void ChannelSamplesEnabled_BeforePrepareToPlay_StaysEnabled()
    {
        var player = new ModPlay { ChannelSamplesEnabled = true };
        player.PrepareToPlay(ToneSong(), PlayerHarness.SampleRate, 16, ChannelsVariation.Stereo, 64);
        PlayerHarness.RenderTicks(player, 1);
        var samples = new short[10];

        player.CopyChannelSamples(1, samples).Should().BeTrue();

        samples.Should().OnlyContain(sample => sample == ToneSample);
    }

    // Vypnutý kanál se nemixuje, jeho vzorky jsou ticho. Chrání VU vypnutého kanálu, které by jinak ukazovalo starý
    // průběh.
    [Fact]
    public void CopyChannelSamples_ChannelTurnedOff_ReturnsSilence()
    {
        var song = ToneSong();
        var player = PlayerHarness.Prepare(song);
        player.ChannelSamplesEnabled = true;
        player.TurnOnOffChannel(1, false);
        PlayerHarness.RenderTicks(player, 2);
        var samples = new short[100];

        player.CopyChannelSamples(1, samples);

        samples.Should().OnlyContain(sample => sample == 0);
    }

    // Vzorky končí místem, které zvukovka právě přehrává, ne tím, kam došel mixer. Chrání osciloskop před
    // předbíháním hudby stejně jako snímek přehrávání.
    [Fact]
    public void CopyChannelSamples_WhilePlaying_EndsAtPositionHeardFromWavePlayer()
    {
        var wavePlayer = Substitute.For<IWavePlayer, IWavePosition>();
        var player = new ModPlay(() => wavePlayer) { ChannelSamplesEnabled = true };
        var song = new SongBuilder()
            .WithInstrument(1, SongBuilder.Constant(64, 50), loopStart: 0, loopLength: 64)
            .WithNote(row: 0, track: 1, period: 428, instrument: 1)
            .WithNote(row: 1, track: 1, effect: 0x0C, parameter: 0)
            .Build();
        player.PrepareToPlay(song, PlayerHarness.SampleRate, 16, ChannelsVariation.Stereo, 64);
        player.Play();
        PlayerHarness.RenderTicks(player, 12);
        var samples = new short[100];

        ((IWavePosition) wavePlayer).GetPosition().Returns((long) 3 * Ticks * player.WaveFormat.BlockAlign);
        player.CopyChannelSamples(1, samples);
        samples.Should().OnlyContain(sample => sample == ToneSample, "row 0 is being heard");

        ((IWavePosition) wavePlayer).GetPosition().Returns((long) 11 * Ticks * player.WaveFormat.BlockAlign);
        player.CopyChannelSamples(1, samples);
        samples.Should().OnlyContain(sample => sample == 0, "row 1 sets the volume to 0");
    }

    // Po konci skladby (bez opakování) jsou vzorky kanálů ticho. Chrání osciloskop před zamrzlým posledním průběhem.
    [Fact]
    public void CopyChannelSamples_AfterSongEnd_ReturnsSilence()
    {
        var player = PlayerHarness.Prepare(ToneSong());
        player.ChannelSamplesEnabled = true;
        player.RepeatSong = false;
        PlayerHarness.RenderTicks(player, 64 * 6 + 3);
        var samples = new short[100];

        player.CopyChannelSamples(1, samples);

        samples.Should().OnlyContain(sample => sample == 0);
    }

    // Před začátkem výstupu nejsou žádné vzorky. Chrání kopii delší, než kolik se zatím namixovalo.
    [Fact]
    public void CopyChannelSamples_LongerThanRenderedOutput_PadsBeginningWithSilence()
    {
        var player = PlayerHarness.Prepare(ToneSong());
        player.ChannelSamplesEnabled = true;
        PlayerHarness.RenderFrames(player, 10, 10);
        var samples = new short[30];

        player.CopyChannelSamples(1, samples);

        samples.Take(20).Should().OnlyContain(sample => sample == 0);
        samples.Skip(20).Should().OnlyContain(sample => sample == ToneSample);
    }

    // Kanál mimo skladbu je chyba volajícího.
    [Fact]
    public void CopyChannelSamples_InvalidChannel_Throws()
    {
        var player = PlayerHarness.Prepare(ToneSong());
        player.ChannelSamplesEnabled = true;

        var act = () => player.CopyChannelSamples(4, new short[10]);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    // Tón na kanálu 1 po celý pattern: nástroj se smyčkou přes celý vzorek konstantní hodnoty 50.
    private static Song ToneSong()
    {
        return new SongBuilder()
            .WithInstrument(1, SongBuilder.Constant(64, 50), loopStart: 0, loopLength: 64)
            .WithNote(row: 0, track: 1, period: 428, instrument: 1)
            .Build();
    }
}
