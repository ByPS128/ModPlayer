using ModPlayer.SongLoaders;
using ModPlayer.Tests.TestData;

namespace ModPlayer.Tests.SongLoaders;

public sealed class InstrumentVolumeTests
{
    // Hlasitost nástroje nad 64 v hlavičce MOD souboru se při načtení omezí na 64. Chrání přehrávání před pádem na
    // indexu mimo tabulku hlasitostí, když nástroj zahraje notu.
    [Fact]
    public void LoadMod_InstrumentVolumeAboveMaximum_IsLimitedToMaximum()
    {
        var song = SongLoader.LoadFromSpan(ModFileBuilder.Create(instrumentVolume: 100));

        song.Instruments[1].Volume.Should().Be(SongConstants.VolumeMax);
        PlayerHarness.RenderTicks(PlayerHarness.Prepare(song), 6);
    }

    // Totéž pro UNIC: hlasitost nástroje nad 64 se omezí na 64 a nota se přehraje bez pádu.
    [Fact]
    public void LoadUnic_InstrumentVolumeAboveMaximum_IsLimitedToMaximum()
    {
        var song = SongLoader.LoadFromSpan(UnicFileBuilder.Create(instrumentVolume: 100));

        song.Instruments[1].Volume.Should().Be(SongConstants.VolumeMax);
        PlayerHarness.RenderTicks(PlayerHarness.Prepare(song), 6);
    }
}
