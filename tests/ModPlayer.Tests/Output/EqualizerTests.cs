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

    // Zesílení pásma o 12 dB musí platit pro vzorkovací frekvenci přehrávače: jediné pásmo (střed 10 010 Hz) při
    // 22 050 Hz zesílí sinus na své frekvenci 3,98× a kompenzace 0,8 dá 3,19×. Chrání proti filtru navrženému natvrdo
    // pro 44 100 Hz, se kterým by zesílení bylo 0,85×.
    [Fact]
    public void SetGain_AtPlayerSampleRate_BoostsBandCenterFrequency()
    {
        const int sampleRate = 22050;
        var equalizer = new Equalizer(sampleRate, 1);
        equalizer.SetGain(0, 12f);
        var left = Sine(10010, sampleRate, sampleRate);
        var right = Sine(10010, sampleRate, sampleRate);

        equalizer.ApplyEqualization(left, right, left.Length);

        var settled = left.Skip(left.Length / 2).Max(Math.Abs);
        ((double) settled / Amplitude).Should().BeApproximately(3.19, 0.1);
    }

    private static int[] Sine(double frequency, int sampleRate, int length)
    {
        return Enumerable.Range(0, length)
            .Select(i => (int) Math.Round(Amplitude * Math.Sin(2 * Math.PI * frequency * i / sampleRate)))
            .ToArray();
    }
}
