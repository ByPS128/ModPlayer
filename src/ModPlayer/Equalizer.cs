using NAudio.Dsp;

public class Equalizer
{
    private readonly int sampleRate;

    // Pásmo na 0 dB nepotřebuje filtr. Každý kanál aktivního pásma má vlastní historii vzorků.
    private sealed record Band(float Gain, BiQuadFilter Left, BiQuadFilter Right);

    private readonly Band?[] bands;
    private volatile Band[] activeBands = [];
    private volatile bool isActive = true;

    public bool IsActive
    {
        get => isActive;
        set => isActive = value;
    }

    /// <summary>
    ///     Počet pásem ekvalizéru.
    /// </summary>
    public int BandsCount => bands.Length;

    public Equalizer(int sampleRate, int numberOfBands)
    {
        this.sampleRate = sampleRate;
        bands = new Band?[numberOfBands];
    }

    // Nastavení zisku pro pásmo
    public void SetGain(int bandIndex, float gain)
    {
        var frequency = GetBandFrequency(bandIndex);
        var band = gain == 0f
            ? null
            : new Band(
                gain,
                BiQuadFilter.PeakingEQ(sampleRate, frequency, 0.7f, gain),
                BiQuadFilter.PeakingEQ(sampleRate, frequency, 0.7f, gain));

        // Vlákno zvuku převezme celou sadu až na začátku bloku. Filtry ostatních pásem si zachovají historii.
        lock (bands)
        {
            bands[bandIndex] = band;
            activeBands = bands.OfType<Band>().ToArray();
        }
    }

    /// <summary>
    ///     Zisk pásma v dB, jak byl naposledy nastaven.
    /// </summary>
    public float GetGain(int bandIndex)
    {
        if (bandIndex < 0 || bandIndex >= bands.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(bandIndex), "Invalid band index.");
        }

        lock (bands)
        {
            return bands[bandIndex]?.Gain ?? 0f;
        }
    }

    /// <summary>
    ///     Střední frekvence pásma v Hz; pásma jsou rozložená logaritmicky od 20 Hz do 20 kHz.
    /// </summary>
    public float GetBandFrequency(int bandIndex)
    {
        if (bandIndex < 0 || bandIndex >= bands.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(bandIndex), "Invalid band index.");
        }

        return GetFrequencyForBand(bandIndex, bands.Length);
    }

    /// <summary>
    ///     Upraví vzorky obou kanálů podle zisků pásem. Při všech pásmech na 0 dB zůstanou vzorky beze změny.
    /// </summary>
    public void ApplyEqualization(Span<int> leftChannelBuffer, Span<int> rightChannelBuffer, int samplesCount)
    {
        var filters = activeBands;
        if (IsActive is false || filters.Length == 0)
        {
            return;
        }

        for (var i = 0; i < samplesCount; i++)
        {
            float leftSample = leftChannelBuffer[i];
            float rightSample = rightChannelBuffer[i];

            foreach (var band in filters)
            {
                leftSample = band.Left.Transform(leftSample);
                rightSample = band.Right.Transform(rightSample);
            }

            leftChannelBuffer[i] = (int) leftSample;
            rightChannelBuffer[i] = (int) rightSample;
        }
    }

    // Vypočítá frekvenci pro pásmo
    private float GetFrequencyForBand(int bandIndex, int numberOfBands)
    {
        var minFreq = 20f; // Dolní frekvence
        var maxFreq = 20000f; // Horní frekvence

        if (numberOfBands <= 1)
        {
            return (minFreq + maxFreq) / 2f;
        }

        return minFreq * (float) Math.Pow(maxFreq / minFreq, (float) bandIndex / (numberOfBands - 1));
    }
}
