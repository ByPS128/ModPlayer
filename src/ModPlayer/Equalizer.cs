using NAudio.Dsp;

public class Equalizer
{
    private readonly int _sampleRate;

    // Filtr si pamatuje předchozí vzorky, proto má každý kanál vlastní sadu; se společnou sadou by se do jednoho
    // kanálu promítal druhý.
    private readonly BiQuadFilter[] _leftFilters;
    private readonly BiQuadFilter[] _rightFilters;

    // Zisky pásem v dB; filtr samotný je zpátky nevydá a UI je potřebuje pro posuvníky.
    private readonly float[] _gains;

    public bool IsActive { get; set; }

    /// <summary>
    ///     Počet pásem ekvalizéru.
    /// </summary>
    public int BandsCount => _gains.Length;

    public Equalizer(int sampleRate, int numberOfBands)
    {
        IsActive = true;
        _sampleRate = sampleRate;
        _leftFilters = new BiQuadFilter[numberOfBands];
        _rightFilters = new BiQuadFilter[numberOfBands];
        _gains = new float[numberOfBands];

        // Inicializace filtrů s neutrálním ziskem (0 dB)
        for (int i = 0; i < numberOfBands; i++)
        {
            SetBandFilters(i, 0f);
        }
    }

    // Nastavení zisku pro pásmo
    public void SetGain(int bandIndex, float gain)
    {
        if (bandIndex < 0 || bandIndex >= _leftFilters.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(bandIndex), "Invalid band index.");
        }

        SetBandFilters(bandIndex, gain);
    }

    /// <summary>
    ///     Zisk pásma v dB, jak byl naposledy nastaven.
    /// </summary>
    public float GetGain(int bandIndex)
    {
        if (bandIndex < 0 || bandIndex >= _gains.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(bandIndex), "Invalid band index.");
        }

        return _gains[bandIndex];
    }

    /// <summary>
    ///     Střední frekvence pásma v Hz; pásma jsou rozložená logaritmicky od 20 Hz do 20 kHz.
    /// </summary>
    public float GetBandFrequency(int bandIndex)
    {
        if (bandIndex < 0 || bandIndex >= _gains.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(bandIndex), "Invalid band index.");
        }

        return GetFrequencyForBand(bandIndex, _gains.Length);
    }

    // Filtry pásma se navrhují pro vzorkovací frekvenci přehrávače, jinak by pásmo leželo jinde, než má.
    // Vlákno zvuku čte filtry souběžně: nový filtr se proto celý sestaví a teprve pak se vymění reference.
    private void SetBandFilters(int bandIndex, float gain)
    {
        float frequency = GetFrequencyForBand(bandIndex, _leftFilters.Length);
        _leftFilters[bandIndex] = BiQuadFilter.PeakingEQ(_sampleRate, frequency, 0.7f, gain);
        _rightFilters[bandIndex] = BiQuadFilter.PeakingEQ(_sampleRate, frequency, 0.7f, gain);
        _gains[bandIndex] = gain;
    }

    // Aplikace ekvalizéru na buffer
    // public void ApplyEqualization(Span<int> leftChannelBuffer, Span<int> rightChannelBuffer, int samplesCount)
    // {
    //     if (IsActive is false)
    //     {
    //         return;
    //     }
    //
    //     for (int i = 0; i < samplesCount; i++)
    //     {
    //         float leftSample = leftChannelBuffer[i];
    //         float rightSample = rightChannelBuffer[i];
    //
    //         // Aplikace filtrů na vzorky
    //         for (int j = 0; j < _filters.Length; j++)
    //         {
    //             leftSample = _filters[j].Transform(leftSample);
    //             rightSample = _filters[j].Transform(rightSample);
    //         }
    //
    //         leftChannelBuffer[i] = (int)leftSample;
    //         rightChannelBuffer[i] = (int)rightSample;
    //     }
    // }
    public void ApplyEqualization(Span<int> leftChannelBuffer, Span<int> rightChannelBuffer, int samplesCount)
    {
        if (IsActive is false)
        {
            return;
        }

        float leftTotalGain = 1.0f;
        float rightTotalGain = 1.0f;

        // Projdeme všechny samply a aplikujeme filtry
        for (int i = 0; i < samplesCount; i++)
        {
            float leftSample = leftChannelBuffer[i];
            float rightSample = rightChannelBuffer[i];

            // Aplikace filtrů na vzorky
            for (int j = 0; j < _leftFilters.Length; j++)
            {
                leftSample = _leftFilters[j].Transform(leftSample);
                rightSample = _rightFilters[j].Transform(rightSample);
            }

            // Uložíme nový výsledek zpět do bufferu
            leftChannelBuffer[i] = (int)(leftSample * leftTotalGain);
            rightChannelBuffer[i] = (int)(rightSample * rightTotalGain);
        }

        // Kompenzace hlasitosti (možno upravit podle celkového zesílení/zeslabení)
        float gainCompensation = CalculateGainCompensation();
        for (int i = 0; i < samplesCount; i++)
        {
            leftChannelBuffer[i] = (int)(leftChannelBuffer[i] * gainCompensation);
            rightChannelBuffer[i] = (int)(rightChannelBuffer[i] * gainCompensation);
        }
    }

// Funkce pro výpočet kompenzace
    private float CalculateGainCompensation()
    {
        // Zde můžete přidat logiku, která bude měřit průměrný zisk filtru
        // a na základě toho upravit celkový gain
        // Například můžete snížit výstupní hlasitost, pokud je příliš vysoká.
        return 0.8f; // Příklad kompenzace hlasitosti, upravte podle potřeby
    }

    // Vypočítá frekvenci pro pásmo
    private float GetFrequencyForBand(int bandIndex, int numberOfBands)
    {
        float minFreq = 20f; // Dolní frekvence
        float maxFreq = 20000f; // Horní frekvence

        if (numberOfBands <= 1)
        {
            return (minFreq + maxFreq) / 2f;
        }

        return minFreq * (float)Math.Pow(maxFreq / minFreq, (float)bandIndex / (numberOfBands - 1));
    }
}
