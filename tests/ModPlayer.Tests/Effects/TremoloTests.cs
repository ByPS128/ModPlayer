using ModPlayer.Tests.TestData;

namespace ModPlayer.Tests.Effects;

public sealed class TremoloTests
{
    private const int InstrumentVolume = 32;
    private const sbyte SampleValue = 100;

    // Tremolo 748 (rychlost 4, hloubka 8) kolísá hlasitostí kolem hlasitosti nástroje o ±(255 * 8) / 64 = ±31, tedy
    // od 1 do 63, jako v ProTrackeru. Chrání proti ztlumení kanálu (hlasitost nastavená jen na odchylku) a proti pádu,
    // když pozice ve 64krokové tabulce sinusovky přeteče (maska & 64 místo & 63).
    [Fact]
    public void Tremolo_SeveralCycles_OscillatesAroundInstrumentVolume()
    {
        var song = SongWithTremoloOnEveryRow(0x48);
        var player = PlayerHarness.Prepare(song);

        var volumes = RenderVolumePerTick(player, ticks: 96);

        volumes.Should().OnlyContain(volume => volume >= SongConstants.VolumeMin && volume <= SongConstants.VolumeMax);
        volumes.Max().Should().Be(InstrumentVolume + 31);
        volumes.Min().Should().Be(InstrumentVolume - 31);
    }

    private static Models.Song SongWithTremoloOnEveryRow(int parameter)
    {
        var builder = new SongBuilder()
            .WithInstrument(1, SongBuilder.Constant(256, SampleValue), volume: InstrumentVolume, loopLength: 256)
            .WithNote(row: 0, track: 0, period: 428, instrument: 1, effect: 0x7, parameter: parameter);
        for (var row = 1; row < 64; row++)
        {
            builder.WithNote(row: row, track: 0, effect: 0x7, parameter: parameter);
        }

        return builder.Build();
    }

    /// <summary>
    ///     Hlasitost stopy 0 v každém ticku, odečtená z prvního vzorku levého kanálu. Při hlavní hlasitosti 64 je
    ///     vzorek roven hodnotě vzorku nástroje krát hlasitost.
    /// </summary>
    private static int[] RenderVolumePerTick(ModPlay player, int ticks)
    {
        var volumes = new int[ticks];
        for (var tick = 0; tick < ticks; tick++)
        {
            var samples = PlayerHarness.ToInt16Samples(PlayerHarness.RenderTicks(player, 1));
            volumes[tick] = samples[0] / SampleValue;
        }

        return volumes;
    }
}
