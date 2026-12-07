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
        player.Equalizer!.IsActive.Should().BeFalse();

        player.EqualizerEnabled = true;
        player.Equalizer.IsActive.Should().BeTrue();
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
