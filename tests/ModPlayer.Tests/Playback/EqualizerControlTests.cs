using ModPlayer.Models;
using ModPlayer.Tests.TestData;

namespace ModPlayer.Tests.Playback;

public sealed class EqualizerControlTests
{
    private readonly ModPlay player = PlayerHarness.Prepare(new SongBuilder().Build());

    // Přehrávač bez ekvalizéru hlásí nula pásem a vypnutý ekvalizér. Chrání UI, které podle toho ovládání ekvalizéru
    // skryje, před přístupem k neexistujícím pásmům.
    [Fact]
    public void NewPlayer_HasNoEqualizer()
    {
        player.EqualizerBandsCount.Should().Be(0);
        player.EqualizerEnabled.Should().BeFalse();
    }

    // SetEqualizer založí zadaný počet pásem s nulovým ziskem, rozložených od 20 Hz do 20 kHz, a ekvalizér zapne.
    // Chrání popisky posuvníků v UI, které frekvence a zisky čtou z přehrávače.
    [Fact]
    public void SetEqualizer_CreatesEnabledBandsWithZeroGain()
    {
        player.SetEqualizer(5);

        player.EqualizerBandsCount.Should().Be(5);
        player.EqualizerEnabled.Should().BeTrue();
        Enumerable.Range(0, 5).Select(player.GetEqualizerGain).Should().OnlyContain(gain => gain == 0f);
        player.GetEqualizerBandFrequency(0).Should().BeApproximately(20f, 0.01f);
        player.GetEqualizerBandFrequency(4).Should().BeApproximately(20000f, 1f);
    }

    // Zisk nastavený přes přehrávač jde přečíst zpátky. Chrání posuvníky v UI, které ukazují aktuální zisk pásma.
    [Fact]
    public void SetEqualizerGain_ThenGetEqualizerGain_ReturnsGain()
    {
        player.SetEqualizer(3);

        player.SetEqualizerGain(1, -6.5f);

        player.GetEqualizerGain(1).Should().Be(-6.5f);
    }

    // Vypnutí ekvalizéru přes přehrávač vypne jeho zpracování a zapnutí ho vrátí. Chrání přepínač ekvalizéru v UI.
    [Fact]
    public void EqualizerEnabled_CanBeSwitchedOffAndOn()
    {
        player.SetEqualizer(3);

        player.EqualizerEnabled = false;
        player.EqualizerEnabled.Should().BeFalse();

        player.EqualizerEnabled = true;
        player.EqualizerEnabled.Should().BeTrue();
    }

    // Porovnává stejné místo skladby s vypnutým ekvalizérem při zapnutí uprostřed přehrávání i po návratu
    // posledního upraveného pásma na nulu. V obou případech musí sedět každý výstupní vzorek.
    [Theory]
    [InlineData(8, ChannelsVariation.Stereo)]
    [InlineData(16, ChannelsVariation.Stereo)]
    [InlineData(16, ChannelsVariation.StereoPan)]
    public void FlatEqualizer_DuringPlayback_PreservesStereoOutput(int bitsPerSample, ChannelsVariation channels)
    {
        var builder = new SongBuilder()
            .WithInstrument(1, SongBuilder.SquareWave(64), loopLength: 64)
            .WithNote(0, 0, period: 428, instrument: 1)
            .WithNote(0, 1, period: 320, instrument: 1);
        using var reference = PlayerHarness.Prepare(builder.Build(), bitsPerSample: bitsPerSample, channels: channels);
        using var playback = PlayerHarness.Prepare(builder.Build(), bitsPerSample: bitsPerSample, channels: channels);
        reference.SetStereoPan(50);
        playback.SetStereoPan(50);
        playback.SetEqualizer(5);
        playback.EqualizerEnabled = false;
        PlayerHarness.RenderFrames(reference, 512);
        PlayerHarness.RenderFrames(playback, 512);

        playback.EqualizerEnabled = true;
        var expected = PlayerHarness.RenderFrames(reference, 512);
        expected.Distinct().Should().HaveCountGreaterThan(1);
        PlayerHarness.RenderFrames(playback, 512).Should().Equal(expected);

        playback.SetEqualizerGain(2, 6f);
        PlayerHarness.RenderFrames(playback, 512).Should().NotEqual(PlayerHarness.RenderFrames(reference, 512));

        playback.EqualizerEnabled = false;
        PlayerHarness.RenderFrames(playback, 512).Should().Equal(PlayerHarness.RenderFrames(reference, 512));
        playback.EqualizerEnabled = true;
        PlayerHarness.RenderFrames(playback, 512).Should().NotEqual(PlayerHarness.RenderFrames(reference, 512));

        playback.SetEqualizerGain(2, 0f);
        PlayerHarness.RenderFrames(playback, 512).Should().Equal(PlayerHarness.RenderFrames(reference, 512));
    }

    // Nastavení filtru vyžaduje vzorkovací frekvenci. Chybná posloupnost volání má uvést potřebný krok.
    [Fact]
    public void SetEqualizer_BeforePrepare_ReportsRequiredPreparation()
    {
        using var unprepared = new ModPlay();
        var act = () => unprepared.SetEqualizer(5);

        act.Should().Throw<InvalidOperationException>().WithMessage("*PrepareToPlay*");
        unprepared.EqualizerBandsCount.Should().Be(0);
        unprepared.SetEqualizer(0);
    }

    // Nová skladba musí znít jako na čerstvém přehrávači, se stejnou předvolbou. Zahrnuje opětovné
    // použití frekvence i přechod přes mez, od které lze přehrát horní pásmo.
    [Theory]
    [InlineData(44100, 44100, true)]
    [InlineData(44100, 22050, true)]
    [InlineData(22050, 44100, true)]
    [InlineData(44100, 22050, false)]
    public void PrepareToPlay_PreservesSettingsAndStartsNewFilters(int firstRate, int nextRate, bool enabled)
    {
        var builder = new SongBuilder()
            .WithInstrument(1, SongBuilder.SquareWave(64), loopLength: 64)
            .WithNote(0, 0, period: 428, instrument: 1);
        using var reused = PlayerHarness.Prepare(builder.Build(), sampleRate: firstRate);
        reused.SetEqualizer(5);
        reused.SetEqualizerGain(2, 12f);
        reused.SetEqualizerGain(4, 6f);
        PlayerHarness.RenderFrames(reused, 1000);
        reused.EqualizerEnabled = enabled;

        reused.PrepareToPlay(builder.Build(), nextRate, 16, ChannelsVariation.Stereo, 64);
        reused.EqualizerEnabled.Should().Be(enabled);
        reused.GetEqualizerGain(2).Should().Be(12f);
        reused.GetEqualizerGain(4).Should().Be(6f);
        reused.EqualizerEnabled = true;

        using var fresh = PlayerHarness.Prepare(builder.Build(), sampleRate: nextRate);
        fresh.SetEqualizer(5);
        fresh.SetEqualizerGain(2, 12f);
        fresh.SetEqualizerGain(4, 6f);
        PlayerHarness.RenderFrames(reused, 2048).Should().Equal(PlayerHarness.RenderFrames(fresh, 2048));
    }

    // Při zrušení ekvalizéru za chodu musí čtení zvuku i současné ovládání vždy dokončit svůj blok.
    [Fact]
    public void SetEqualizer_WhileRenderingAndChangingGain_CompletesAllReads()
    {
        var buffer = new byte[128];
        Parallel.Invoke(
            () =>
            {
                for (var i = 0; i < 50000; i++)
                {
                    player.SetEqualizer(5);
                    player.SetEqualizer(0);
                }
            },
            () =>
            {
                for (var i = 0; i < 50000; i++)
                {
                    player.SetEqualizerGain(2, 1f);
                    player.EqualizerEnabled = true;
                }
            },
            () =>
            {
                for (var i = 0; i < 5000; i++)
                {
                    player.Read(buffer, 0, buffer.Length).Should().Be(buffer.Length);
                }
            });
    }

    // Zisk pásma, které neexistuje, je chyba volajícího. Chrání proti tichému čtení nesmyslné hodnoty.
    [Fact]
    public void GetEqualizerGain_InvalidBand_Throws()
    {
        player.SetEqualizer(3);

        var act = () => player.GetEqualizerGain(3);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
