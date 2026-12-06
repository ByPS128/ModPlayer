using ModPlayer.Tests.TestData;

namespace ModPlayer.Tests.Playback;

public sealed class EqualizerControlTests
{
    private readonly ModPlay _player = PlayerHarness.Prepare(new SongBuilder().Build());

    // Přehrávač bez ekvalizéru hlásí nula pásem a vypnutý ekvalizér. Chrání UI, které podle toho ovládání ekvalizéru
    // skryje, před přístupem k neexistujícím pásmům.
    [Fact]
    public void NewPlayer_HasNoEqualizer()
    {
        _player.EqualizerBandsCount.Should().Be(0);
        _player.EqualizerEnabled.Should().BeFalse();
    }

    // SetEqualizer založí zadaný počet pásem s nulovým ziskem, rozložených od 20 Hz do 20 kHz, a ekvalizér zapne.
    // Chrání popisky posuvníků v UI, které frekvence a zisky čtou z přehrávače.
    [Fact]
    public void SetEqualizer_CreatesEnabledBandsWithZeroGain()
    {
        _player.SetEqualizer(5);

        _player.EqualizerBandsCount.Should().Be(5);
        _player.EqualizerEnabled.Should().BeTrue();
        Enumerable.Range(0, 5).Select(_player.GetEqualizerGain).Should().OnlyContain(gain => gain == 0f);
        _player.GetEqualizerBandFrequency(0).Should().BeApproximately(20f, 0.01f);
        _player.GetEqualizerBandFrequency(4).Should().BeApproximately(20000f, 1f);
    }

    // Zisk nastavený přes přehrávač jde přečíst zpátky. Chrání posuvníky v UI, které ukazují aktuální zisk pásma.
    [Fact]
    public void SetEqualizerGain_ThenGetEqualizerGain_ReturnsGain()
    {
        _player.SetEqualizer(3);

        _player.SetEqualizerGain(1, -6.5f);

        _player.GetEqualizerGain(1).Should().Be(-6.5f);
    }

    // Vypnutí ekvalizéru přes přehrávač vypne jeho zpracování a zapnutí ho vrátí. Chrání přepínač ekvalizéru v UI.
    [Fact]
    public void EqualizerEnabled_CanBeSwitchedOffAndOn()
    {
        _player.SetEqualizer(3);

        _player.EqualizerEnabled = false;
        _player.Equalizer!.IsActive.Should().BeFalse();

        _player.EqualizerEnabled = true;
        _player.Equalizer.IsActive.Should().BeTrue();
    }

    // Zisk pásma, které neexistuje, je chyba volajícího. Chrání proti tichému čtení nesmyslné hodnoty.
    [Fact]
    public void GetEqualizerGain_InvalidBand_Throws()
    {
        _player.SetEqualizer(3);

        var act = () => _player.GetEqualizerGain(3);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
