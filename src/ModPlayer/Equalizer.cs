using NAudio.Dsp;

public class Equalizer
{
    // Oba kanály mají samostatnou historii. Zvukové vlákno převezme sadu dvojic na začátku bloku.
    private sealed record FilterPair(BiQuadFilter Left, BiQuadFilter Right);

    private int sampleRate;
    private readonly (float Gain, FilterPair? Filters)[] bands;
    private volatile FilterPair[] activeFilters = [];
    private bool isActive = true;

    public bool IsActive
    {
        get
        {
            lock (bands)
            {
                return isActive;
            }
        }
        set
        {
            lock (bands)
            {
                if (isActive == value)
                {
                    return;
                }

                isActive = value;
                RebuildFilters();
            }
        }
    }

    /// <summary>
    ///     Počet pásem ekvalizéru.
    /// </summary>
    public int BandsCount => bands.Length;

    public Equalizer(int sampleRate, int numberOfBands)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sampleRate);
        this.sampleRate = sampleRate;
        bands = new (float, FilterPair?)[numberOfBands];
    }

    // Nastavení zisku pro pásmo
    public void SetGain(int bandIndex, float gain)
    {
        var frequency = GetBandFrequency(bandIndex);
        if (!float.IsFinite(gain))
        {
            throw new ArgumentOutOfRangeException(nameof(gain), "The band gain must be finite.");
        }

        lock (bands)
        {
            if (bands[bandIndex].Gain == gain)
            {
                return;
            }

            bands[bandIndex] = (gain, CreateFilters(frequency, gain));
            PublishFilters();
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
            return bands[bandIndex].Gain;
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

    // Nastavení pásem platí i pro další skladbu, historie vzorků vždy začíná znovu.
    internal void PrepareForSong(int newSampleRate)
    {
        lock (bands)
        {
            sampleRate = newSampleRate;
            RebuildFilters();
        }
    }

    private void RebuildFilters()
    {
        for (var i = 0; i < bands.Length; i++)
        {
            bands[i].Filters = CreateFilters(GetBandFrequency(i), bands[i].Gain);
        }

        PublishFilters();
    }

    private FilterPair? CreateFilters(float frequency, float gain)
    {
        // Nad mezí výstupu zisk zůstane uložený pro příští skladbu s vyšší vzorkovací frekvencí.
        if (!isActive || gain == 0f || frequency >= sampleRate / 2.0)
        {
            return null;
        }

        return new FilterPair(
            BiQuadFilter.PeakingEQ(sampleRate, frequency, 0.7f, gain),
            BiQuadFilter.PeakingEQ(sampleRate, frequency, 0.7f, gain));
    }

    private void PublishFilters()
    {
        activeFilters = bands.Select(band => band.Filters).OfType<FilterPair>().ToArray();
    }

    /// <summary>
    ///     Upraví vzorky obou kanálů podle zisků pásem. Při všech pásmech na 0 dB zůstanou vzorky beze změny.
    /// </summary>
    public void ApplyEqualization(Span<int> leftChannelBuffer, Span<int> rightChannelBuffer, int samplesCount)
    {
        var filters = activeFilters;
        if (filters.Length == 0)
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
