using ModPlayer.Tests.TestData;

namespace ModPlayer.Tests.Playback;

public sealed class PlayerSettingsTests
{
    // Hlavní hlasitost jde přečíst, jak ji nastavil PrepareToPlay i pozdější SetMasterVolume. Chrání ukazatel
    // hlasitosti v UI a jeho krokování +/-.
    [Fact]
    public void MasterVolume_ReflectsLastSetting()
    {
        var player = PlayerHarness.Prepare(new SongBuilder().Build(), masterVolume: 32);
        player.MasterVolume.Should().Be(32);

        player.SetMasterVolume(48);

        player.MasterVolume.Should().Be(48);
    }

    // Hlasitost se omezí na rozsah 0 až 64 z dokumentace rozhraní: vyšší by zesilovala nad ProTracker, záporná by
    // obrátila fázi. Chrání UI, které hlasitost krokuje o kus dál, než rozsah dovolí.
    [Theory]
    [InlineData(-5, 0)]
    [InlineData(80, 64)]
    public void SetMasterVolume_OutOfRange_IsClamped(int volume, int expected)
    {
        var player = PlayerHarness.Prepare(new SongBuilder().Build());

        player.SetMasterVolume(volume);

        player.MasterVolume.Should().Be(expected);
    }

    // Oddělení kanálů jde přečíst po omezení na 0 až 100. Chrání ukazatel stereo panu v UI.
    [Fact]
    public void StereoPan_ReflectsClampedSetting()
    {
        var player = PlayerHarness.Prepare(new SongBuilder().Build(), channels: ChannelsVariation.StereoPan);

        player.SetStereoPan(150);

        player.StereoPan.Should().Be(100);
        player.ChannelsKind.Should().Be(ChannelsVariation.StereoPan);
    }

    // Kanál jde vypnout a zapnout přes přehrávač a stav přečíst. Chrání vypínání kanálů klávesami 1 až 9 v UI.
    [Fact]
    public void TurnOnOffChannel_ChangesChannelState()
    {
        var player = PlayerHarness.Prepare(new SongBuilder().Build());

        player.TurnOnOffChannel(2, false);

        player.IsChannelOn(2).Should().BeFalse();
        player.IsChannelOn(1).Should().BeTrue();
    }

    // Připravená skladba jde z přehrávače přečíst, UI z ní kreslí pattern a nástroje.
    [Fact]
    public void CurrentSong_IsPreparedSong()
    {
        var song = new SongBuilder().Build();
        var player = new ModPlay();
        player.CurrentSong.Should().BeNull();

        player.PrepareToPlay(song, PlayerHarness.SampleRate, 16, ChannelsVariation.Stereo, 64);

        player.CurrentSong.Should().BeSameAs(song);
    }
}
