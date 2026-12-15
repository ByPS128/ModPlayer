namespace ModPlayer.Tests.Output;

public sealed class EqualizerTests
{
    private const int Amplitude = 1000;

    // Filtr levého kanálu nesmí ovlivnit pravý: ticho v pravém kanálu zůstane tichem, i když levý hraje a pásmo je
    // zesílené. Chrání proti sdílenému stavu filtru, kterým střídavě procházely vzorky obou kanálů.
    [Fact]
    public void ApplyEqualization_SilentRightChannel_StaysSilent()
    {
        var equalizer = new Equalizer(44100, 5);
        equalizer.SetGain(2, 12f);
        var left = Sine(632, 44100, 4410);
        var right = new int[left.Length];

        equalizer.ApplyEqualization(left, right, left.Length);

        right.Should().OnlyContain(sample => sample == 0);
    }

    // Na středu jediného pásma musí poměr amplitud odpovídat nastaveným dB při vzorkovací frekvenci přehrávače.
    // Ověřuje zesílení i útlum a zachytí také pevné zeslabení celého výstupu.
    [Theory]
    [InlineData(12f)]
    [InlineData(-12f)]
    public void SetGain_AtPlayerSampleRate_AppliesGainAtBandCenter(float gain)
    {
        const int sampleRate = 22050;
        var equalizer = new Equalizer(sampleRate, 1);
        equalizer.SetGain(0, gain);
        var left = Sine(10010, sampleRate, sampleRate);
        var right = Sine(10010, sampleRate, sampleRate);

        equalizer.ApplyEqualization(left, right, left.Length);

        var settled = left.Skip(left.Length / 2).Max(Math.Abs);
        ((double) settled / Amplitude).Should().BeApproximately(Math.Pow(10, gain / 20.0), 0.01);
    }

    // Dva vzdálené tóny dostanou současně opačné korekce podle frekvence. Chrání před použitím poslední
    // změny zisku na celý signál nebo ztrátou dříve nastaveného pásma.
    [Fact]
    public void SetGain_TwoBands_BoostsLowToneAndCutsHighTone()
    {
        const int sampleRate = 44100;
        var equalizer = new Equalizer(sampleRate, 5);
        equalizer.SetGain(1, 6f);
        equalizer.SetGain(3, -6f);
        var low = Sine(equalizer.GetBandFrequency(1), sampleRate, sampleRate);
        var high = Sine(equalizer.GetBandFrequency(3), sampleRate, sampleRate);

        equalizer.ApplyEqualization(low, high, sampleRate);

        var lowPeak = low.Skip(sampleRate / 2).Max(Math.Abs);
        var highPeak = high.Skip(sampleRate / 2).Max(Math.Abs);
        ((double) lowPeak / Amplitude).Should().BeApproximately(Math.Pow(10, 6 / 20.0), 0.02);
        ((double) highPeak / Amplitude).Should().BeApproximately(Math.Pow(10, -6 / 20.0), 0.02);
    }

    // Zvuk přichází po různě dlouhých blocích. Rozdělení nesmí změnit historii filtrů ani přepsat
    // dosud nezpracované vzorky za koncem bloku.
    [Fact]
    public void ApplyEqualization_SplitAcrossBuffers_MatchesContinuousOutput()
    {
        const int split = 37;
        var continuous = new Equalizer(44100, 5);
        var chunked = new Equalizer(44100, 5);
        continuous.SetGain(2, -6f);
        chunked.SetGain(2, -6f);
        var left = Sine(700, 44100, 256);
        var right = Sine(250, 44100, 256);
        var chunkedLeft = left.ToArray();
        var chunkedRight = right.ToArray();

        chunked.ApplyEqualization(chunkedLeft, chunkedRight, split);
        chunkedLeft[split..].Should().Equal(left[split..]);
        chunkedRight[split..].Should().Equal(right[split..]);
        chunked.ApplyEqualization(chunkedLeft.AsSpan(split), chunkedRight.AsSpan(split), left.Length - split);
        continuous.ApplyEqualization(left, right, left.Length);

        chunkedLeft.Should().Equal(left);
        chunkedRight.Should().Equal(right);
    }

    private static int[] Sine(double frequency, int sampleRate, int length)
    {
        return Enumerable.Range(0, length)
            .Select(i => (int) Math.Round(Amplitude * Math.Sin(2 * Math.PI * frequency * i / sampleRate)))
            .ToArray();
    }
}
