using System.Buffers;
using System.Collections.Concurrent;
using ModPlayer.Models;
using NAudio.Wave;

namespace ModPlayer;

// This file contains the most important parts of the code related to playing mod files.
public sealed partial class ModPlay : IModPlayer, IWaveProvider, IDisposable
{
    /// <summary>
    ///     As a sample is being mixed into the buffer it's position pointer is updated. The position pointer
    ///     is a 32-bit integer that is used to store a fixed-point number. The following constant specifies
    ///     how many of the bits should be used for the fractional part.
    /// </summary>
    private const int FractionalBits = 10;

    private Song _song = null!; // Do PrepareToPlay null
    private int _masterVolume;
    private int _beatsPerMinute; // Beats-per-minute...controls length of each tick
    private int[] _bufferOfLeftChannel; // Used to delay the left tracks when they're played to the right channel
    private int[] _bufferOfRightChannel; // Used to delay the right tracks when they're played to the left channel
    private ChannelsVariation _channelsKind;
    private RowData _currentRow; // Pointer to the current row being played
    private int _order; // Current order being played
    private int _patternDelay; // The number of repetitions of the same row of the pattern.
    private int _row; // Current row being played
    private int _speed; // Speed of mod being played
    private int _stereoPanValue;
    private bool _isCurrentlyPlaying;
    private bool _isPaused;

    /// <summary>
    ///     Surround sound is accomplished in part by mixing each channel into the other channel with a small
    ///     delay. The DELAY constant determines how many samples long that delay should be. I keep this
    ///     delay value fixed at about 23ms. Play around with it to get different effects.
    /// </summary>
    private int _surroundSoundDelay;

    private int _tick; // Current tick number (there are "_speed" ticks between each row)
    private int _tickSamplesLeft; // Number of samples left to mix for the current tick
    private double _tickSamplesFraction; // Zlomek vzorku, který zbyl z délek předchozích ticků
    private TrackData[] _trackData = null!; // Stores info for each track being played
    private IWavePlayer? _wavePlayer; // Zvukový výstup, který přehrávání spustil; Stop ho zastaví a uvolní
    private readonly Func<IWavePlayer> _wavePlayerFactory;

    // Příkazy z jiných vláken, které mění pozici přehrávání; provede je vlákno zvuku na hranici ticku.
    private readonly ConcurrentQueue<Action> _pendingCommands = new();

    // Historie snímků přehrávání jako kruhový buffer (délka je mocnina dvou). Musí pokrýt buffer zvukového výstupu:
    // 300 ms výchozí latence NAudio je při nejrychlejším tempu (BPM 255, tick 9,8 ms) 31 ticků.
    private const int SnapshotHistoryLength = 256;
    private PlaybackSnapshot?[] _snapshots = new PlaybackSnapshot?[SnapshotHistoryLength];
    private long _snapshotsCount; // Počet snímků vydaných od PrepareToPlay
    private long _outputFrames; // Počet snímků výstupu vydaných z Read od PrepareToPlay
    private long _framesAtPlayStart; // _outputFrames ve chvíli, kdy začal hrát současný zvukový výstup
    private double _songTime; // Čas skladby v sekundách na začátku ticku, který se bude zpracovávat
    private bool _hasEnded; // Skladba skončila (jen bez opakování), vydává se ticho
    private bool _positionJumped; // Na příští pozici se jde skokem (Bxx, Dxx, konec seznamu orderů), ne dalším řádkem

    // Řádky, které opravdu hrály před hraným řádkem (pro plynulé pattern view), a jestli už nějaký řádek hraje.
    private const int PlayedRowsHistoryLength = 64;
    private PlayedRow[] _playedRows = Array.Empty<PlayedRow>();
    private bool _hasPlayedRow;
    private double[] _firstVisitTimes = Array.Empty<double>(); // Čas první návštěvy pozice (order * řádky + řádek), NaN = nehrála
    private double[]? _timeline; // Časy prvních návštěv z průchodu nanečisto: čas každé pozice v celé skladbě

    // Speed a tempo, se kterými pozice při první návštěvě začíná (před efekty jejího řádku), a totéž z průchodu
    // nanečisto: skok na order je podle nich nastaví.
    private int[] _firstVisitSpeeds = Array.Empty<int>();
    private int[] _firstVisitTempos = Array.Empty<int>();
    private int[]? _timelineSpeeds;
    private int[]? _timelineTempos;

    // Speed a tempo na začátku skladby (ProTracker).
    private const int DefaultSpeed = 6;
    private const int DefaultTempo = 125;

    // Průchod nanečisto, který počítá délku skladby: nevydává snímky a nemá zvukový výstup.
    private readonly bool _analysisOnly;

    // Vzorky jednotlivých kanálů pro UI (osciloskop, VU): kruhový buffer na kanál, index = pozice ve výstupu & maska.
    // Null, dokud nejsou zapnuté, aby mixer bez UI nic nestál.
    private bool _channelSamplesEnabled;
    private short[][]? _channelSamples;

    private int[][] _volumeTable = null!;

    internal int NumberOfBands = 0;
    internal Equalizer? Equalizer;

    public ModPlay() : this(() => new WaveOutEvent())
    {
    }

    /// <summary>
    ///     Přehrávač se zvukovým výstupem z továrny; testy tak ověří Play a Stop bez zvukové karty.
    /// </summary>
    internal ModPlay(Func<IWavePlayer> wavePlayerFactory)
    {
        _wavePlayerFactory = wavePlayerFactory;
    }

    /// <summary>
    ///     Přehrávač pro průchod skladbou nanečisto (výpočet délky).
    /// </summary>
    private ModPlay(bool analysisOnly) : this(() => throw new InvalidOperationException("The song analysis has no sound output."))
    {
        _analysisOnly = analysisOnly;
    }

    public bool ResamplingEnabled { get; set; } = false;

    /// <inheritdoc />
    public bool RepeatSong { get; set; } = true;

    /// <inheritdoc />
    public TimeSpan? SongDuration { get; private set; }

    /// <summary>
    ///     Pozice v pořadí patternů a řádek, které přehrávač naposledy načetl ke hraní (pro testy a diagnostiku).
    /// </summary>
    internal int LastPlayedOrder { get; private set; }

    internal int LastPlayedRow { get; private set; }

    public void Dispose()
    {
        Stop();
    }

    /// <summary>
    ///     This function causes the mod to start playing. It returns true if the mod was successfully started, or false if
    ///     not.
    /// </summary>
    /// <returns></returns>
    public void Play()
    {
        // See if I'm already playing
        if (_isCurrentlyPlaying)
        {
            // Z pauzy se pokračuje stejným výstupem, nový by zahodil buffer, který už mixer napočítal.
            Resume();
            return;
        }

        // If our device is already open then close it
        Stop();

        // Nový výstup hlásí přehranou pozici od nuly; odpovídá místu, kam mixer došel teď.
        _framesAtPlayStart = Volatile.Read(ref _outputFrames);

        // Výstup se uloží, jinak by ho Stop nenašel a přehrávání by nešlo zastavit.
        _wavePlayer = _wavePlayerFactory();
        _wavePlayer.Init(this);
        _wavePlayer.Play();
        _isCurrentlyPlaying = true;
    }

    public void Stop()
    {
        _wavePlayer?.Stop();
        _wavePlayer?.Dispose();
        _wavePlayer = null;
        _isCurrentlyPlaying = false;
        _isPaused = false;
    }

    /// <inheritdoc />
    public bool IsPlaying => _isCurrentlyPlaying;

    /// <inheritdoc />
    public bool IsPaused => _isPaused;

    /// <inheritdoc />
    public void Pause()
    {
        if (_isCurrentlyPlaying is false || _isPaused || _wavePlayer is null)
        {
            return;
        }

        // Výstup se jen pozastaví: zvukovka přestane hrát hned, ne až dohraje buffer, a pozice přehrávání zůstane.
        _wavePlayer.Pause();
        _isPaused = true;
    }

    /// <inheritdoc />
    public void Resume()
    {
        if (_isPaused is false || _wavePlayer is null)
        {
            return;
        }

        // NAudio obnoví pozastavený výstup voláním Play.
        _wavePlayer.Play();
        _isPaused = false;
    }

    public WaveFormat WaveFormat { get; private set; }

    public void SetEqualizerGain(int bandIndex, float gain)
    {
        if (Equalizer is null)
        {
            return;
        }

        Equalizer.SetGain(bandIndex, gain);
    }

    /// <summary>
    ///     Počet pásem ekvalizéru; 0, dokud ho <see cref="SetEqualizer" /> nezaloží.
    /// </summary>
    public int EqualizerBandsCount => Equalizer?.BandsCount ?? 0;

    /// <summary>
    ///     Zapnutí ekvalizéru. Bez založeného ekvalizéru je vždy vypnutý a zápis se ignoruje.
    /// </summary>
    public bool EqualizerEnabled
    {
        get => Equalizer?.IsActive ?? false;
        set
        {
            if (Equalizer is not null)
            {
                Equalizer.IsActive = value;
            }
        }
    }

    /// <summary>
    ///     Zisk pásma ekvalizéru v dB.
    /// </summary>
    public float GetEqualizerGain(int bandIndex)
    {
        return GetEqualizer().GetGain(bandIndex);
    }

    /// <summary>
    ///     Střední frekvence pásma ekvalizéru v Hz.
    /// </summary>
    public float GetEqualizerBandFrequency(int bandIndex)
    {
        return GetEqualizer().GetBandFrequency(bandIndex);
    }

    private Equalizer GetEqualizer()
    {
        return Equalizer ?? throw new InvalidOperationException("The equalizer has not been set up, call SetEqualizer first.");
    }

    /// <summary>
    ///     NAudio will call this function when it needs more data to play
    /// </summary>
    /// <param name="buffer">Buffer into which we will write audio data</param>
    /// <param name="offset">The place from which we will record</param>
    /// <param name="count">How much will we write to</param>
    /// <returns>We return the number of bytes written</returns>
    public int Read(byte[] buffer, int offset, int count)
    {
        // Calculate the number of samples per tick
        var outputBufferSize = count - offset;
        // We will mix as many samples as will fit in the buffer (bytes per sample, 8-bit audio uses 1 byte, 16-bit 2 bytes)
        var bufferBytesPerPosition = (WaveFormat.BitsPerSample == 8 ? 1 : 2) * WaveFormat.Channels;
        var samplesCount = outputBufferSize / bufferBytesPerPosition;
        var samplesBufferSize = samplesCount;

        // We use shared memory for frequently used buffers to boost performance.
        var pool = ArrayPool<int>.Shared;

        // Set up buffers for the sound to be mixed into. We'll mix into left and right channels and merge them
        // later in dependency if we need mono, stereo or surround.
        var rentedLeftArray = pool.Rent(samplesBufferSize); // Rent() may return an array larger than I ordered.
        var left = rentedLeftArray.AsSpan(0, samplesBufferSize); // This is how I make sure I'm working with a correctly sized rented array.

        var rentedRightArray = pool.Rent(samplesBufferSize);
        var right = rentedRightArray.AsSpan(0, samplesBufferSize);

        // Keep looping until we've filled the buffer
        var currentPositionInOutputBuffer = 0;
        var samplesToMix = samplesCount;
        while (samplesToMix > 0)
        {
            // Only move on to the next tick if we finished mixing the last
            if (_tickSamplesLeft == 0)
            {
                ApplyPendingCommands();

                if (_hasEnded is false)
                {
                    // Délka ticku z aktuálního tempa; změna tempa efektem Fxx v tomto ticku platí až od dalšího.
                    _tickSamplesLeft = NextTickSamples();
                    ProcessTick(_outputFrames + currentPositionInOutputBuffer);
                }
            }

            // Po konci skladby (jen bez opakování) se vydává ticho. Tick se dál nepočítá a každé volání začíná na
            // hranici ticku, aby se prováděly příkazy: skok na order přehrávání znovu rozjede.
            if (_hasEnded)
            {
                left.Slice(currentPositionInOutputBuffer, samplesToMix).Clear();
                right.Slice(currentPositionInOutputBuffer, samplesToMix).Clear();
                for (var track = 0; track < _song.NumberOfTracks; track++)
                {
                    ClearChannelSamples(track, _outputFrames + currentPositionInOutputBuffer, samplesToMix);
                }

                currentPositionInOutputBuffer += samplesToMix;
                samplesToMix = 0;
                _tickSamplesLeft = 0;
                break;
            }

            // Ok, so we know that we gotta mix '_tickSamplesLeft' samples into this buffer, see how much room we actually got
            // We will use a smaller number of samples.
            var currentTickSamplesToMixCount = _tickSamplesLeft > samplesToMix ? samplesToMix : _tickSamplesLeft;

            // Make a note that we've added this amount
            _tickSamplesLeft -= currentTickSamplesToMixCount;
            samplesToMix -= currentTickSamplesToMixCount;

            // Now mix instruments samples into the right places in the buffers!
            MixTickChunk(left.Slice(currentPositionInOutputBuffer, currentTickSamplesToMixCount), right.Slice(currentPositionInOutputBuffer, currentTickSamplesToMixCount), currentTickSamplesToMixCount, _outputFrames + currentPositionInOutputBuffer);
            currentPositionInOutputBuffer += currentTickSamplesToMixCount;
        }

        // Kanály se skládají vždy v 16bitovém rozsahu se znaménkem, na 8 bitů bez znaménka se převádí až při zápisu
        // do výstupu (Write8bitSamplesToBuffer). Kdyby se bias 128 přičítal už tady, stereo pan by ho sečetl z obou
        // kanálů dvakrát.
        const int sampleShift = 0;
        const int bias = 0;
        const int lowClip = -0x8000;
        const int hiClip = 0x7FFF;

        var rentedMixedOutputArray = pool.Rent(currentPositionInOutputBuffer * WaveFormat.Channels); // Rent() may return an array larger than I ordered.
        var mixedOutputBuffer = rentedMixedOutputArray.AsSpan(0, currentPositionInOutputBuffer * WaveFormat.Channels); // This is how I make sure I'm working with a correctly sized rented array.
        try
        {
            int i, j, k, l, thissample;
            switch (_channelsKind)
            {
                case ChannelsVariation.Mono:
                {
                    for (i = 0; i < currentPositionInOutputBuffer; i++)
                    {
                        thissample = ((left[i] + right[i]) >> sampleShift) + bias;
                        mixedOutputBuffer[i] = Clip(thissample, lowClip, hiClip);
                    }

                    break;
                }
                case ChannelsVariation.Stereo:
                case ChannelsVariation.StereoPan:
                {
                    for (i = 0, j = 0; i < currentPositionInOutputBuffer; i++, j += 2)
                    {
                        var leftSample = (left[i] >> sampleShift) + bias;
                        var rightSample = (right[i] >> sampleShift) + bias;

                        if (_channelsKind == ChannelsVariation.StereoPan)
                        {
                            // Oddělení kanálů 100 je plné stereo Amigy, 0 je mono (oba kanály dostanou průměr).
                            // Podíl protějšího kanálu je (100 - oddělení) / 200, celková hlasitost se nemění.
                            var crossMix = 100 - _stereoPanValue;
                            var tempSample = leftSample;
                            leftSample = (leftSample * (200 - crossMix) + rightSample * crossMix) / 200;
                            rightSample = (rightSample * (200 - crossMix) + tempSample * crossMix) / 200;
                        }

                        mixedOutputBuffer[j] = Clip(leftSample, lowClip, hiClip);
                        mixedOutputBuffer[j + 1] = Clip(rightSample, lowClip, hiClip);
                    }

                    break;
                }
                case ChannelsVariation.Surround:
                {
                    for (i = 0, j = 0; i < _surroundSoundDelay; i++, j += 2)
                    {
                        thissample = ((left[i] + _bufferOfRightChannel[i]) >> sampleShift) + bias;
                        mixedOutputBuffer[j] = thissample < lowClip ? lowClip : thissample > hiClip ? hiClip : thissample;
                        thissample = ((right[i] + _bufferOfLeftChannel[i]) >> sampleShift) + bias;
                        mixedOutputBuffer[j + 1] = thissample < lowClip ? lowClip : thissample > hiClip ? hiClip : thissample;
                    }

                    for (k = 0; i < currentPositionInOutputBuffer - _surroundSoundDelay; i++, j += 2, k++)
                    {
                        thissample = ((left[i] + right[k]) >> sampleShift) + bias;
                        mixedOutputBuffer[j] = thissample < lowClip ? lowClip : thissample > hiClip ? hiClip : thissample;
                        thissample = ((right[i] + left[k]) >> sampleShift) + bias;
                        mixedOutputBuffer[j + 1] = thissample < lowClip ? lowClip : thissample > hiClip ? hiClip : thissample;
                    }

                    for (l = 0; i < currentPositionInOutputBuffer; i++, j += 2, k++, l++)
                    {
                        thissample = ((left[i] + right[k]) >> sampleShift) + bias;
                        mixedOutputBuffer[j] = thissample < lowClip ? lowClip : thissample > hiClip ? hiClip : thissample;
                        _bufferOfRightChannel[l] = right[i];
                        thissample = ((right[i] + left[k]) >> sampleShift) + bias;
                        mixedOutputBuffer[j + 1] = thissample < lowClip ? lowClip : thissample > hiClip ? hiClip : thissample;
                        _bufferOfLeftChannel[l] = left[i];
                    }

                    break;
                }
            }

            if (WaveFormat.BitsPerSample == 8)
            {
                // Délka výstupu v bajtech = snímky * kanály; samotný počet snímků by u sterea nestačil.
                Write8bitSamplesToBuffer(mixedOutputBuffer, buffer.AsSpan(offset, (samplesCount - samplesToMix) * bufferBytesPerPosition));
            }
            else
            {
                Write16bitSamplesToBuffer(mixedOutputBuffer, buffer.AsSpan(offset, outputBufferSize));
            }
        }
        finally
        {
            // Return the rented arrays to the pool
            pool.Return(rentedLeftArray);
            pool.Return(rentedRightArray);
            pool.Return(rentedMixedOutputArray);
        }

        // Pozici výstupu čte UI z jiného vlákna (GetPlaybackSnapshot).
        Volatile.Write(ref _outputFrames, _outputFrames + currentPositionInOutputBuffer);

        return (samplesCount - samplesToMix) * bufferBytesPerPosition;
    }

    /// <inheritdoc />
    public void SetMasterVolume(int volume)
    {
        volume = Math.Clamp(volume, SongConstants.VolumeMin, SongConstants.VolumeMax);

        // Tabulku čte vlákno zvuku i během přehrávání: staví se stranou a vymění se celá, jinak by mixer mohl sáhnout
        // na řádek, který ještě neexistuje.
        var volumeTable = new int[SongConstants.VolumeMax + 1][];
        for (var i = 0; i < SongConstants.VolumeMax + 1; i++)
        {
            volumeTable[i] = new int[256];
            for (var j = 0; j < 256; j++)
            {
                // Bajt vzorku je 8bitový se znaménkem (dvojkový doplněk): 128 až 255 znamená -128 až -1.
                var vol = j;
                if (vol >= 128)
                {
                    vol -= 256;
                }

                volumeTable[i][j] = volume * i * vol / SongConstants.VolumeMax;
            }
        }

        _volumeTable = volumeTable;
        _masterVolume = volume;
    }

    /// <inheritdoc />
    public int MasterVolume => _masterVolume;

    /// <inheritdoc />
    public int StereoPan => _stereoPanValue;

    /// <inheritdoc />
    public ChannelsVariation ChannelsKind => _channelsKind;

    /// <inheritdoc />
    public Song? CurrentSong => _song;

    /// <inheritdoc />
    public bool IsChannelOn(int trackNumber)
    {
        return GetPreparedSong().Channels[ValidTrack(trackNumber)].IsOn;
    }

    /// <inheritdoc />
    public void TurnOnOffChannel(int trackNumber, bool setOn)
    {
        GetPreparedSong().TurnOnOffChannel(trackNumber, setOn);
    }

    private Song GetPreparedSong()
    {
        return _song ?? throw new InvalidOperationException("No song has been prepared, call PrepareToPlay first.");
    }

    private int ValidTrack(int trackNumber)
    {
        if (trackNumber < 0 || trackNumber >= GetPreparedSong().NumberOfTracks)
        {
            throw new ArgumentOutOfRangeException(nameof(trackNumber), trackNumber, "Invalid track number.");
        }

        return trackNumber;
    }

    /// <summary>
    ///     Zpracuje jeden tick: na ticku 0 začne další řádek (nebo odpočítá pattern delay), na ostatních provádí efekty.
    ///     Stejnou cestou jde přehrávání i průchod nanečisto, který počítá délku skladby.
    /// </summary>
    /// <param name="outputFrame">Pozice ve výstupu, kde tick začíná (do snímku přehrávání).</param>
    private void ProcessTick(long outputFrame)
    {
        // Délka ticku podle tempa před zpracováním; Fxx v tomto ticku platí až od dalšího.
        var tickSeconds = TickSeconds();

        // If we're on tick 0 then update the row
        if (_tick == 0)
        {
            if (_patternDelay > 0)
            {
                _patternDelay--;
            }
            else
            {
                StartNextRow();
            }
        }

        // Otherwise, all we gotta do is update the effects
        else
        {
            UpdateEffects();
        }

        if (_analysisOnly is false)
        {
            PublishSnapshot(outputFrame);
        }

        // Tick, ve kterém skladba skončila, už nehraje: čas skladby zůstane na její délce.
        if (_hasEnded)
        {
            return;
        }

        _songTime += tickSeconds;

        // Move on to next tick
        _tick++;
        if (_tick >= _speed)
        {
            _tick = 0;
        }
    }

    /// <summary>
    ///     Načte řádek na aktuální pozici a nastaví jeho efekty. Pozná přitom konec průchodu skladbou: skok (Bxx, Dxx,
    ///     konec seznamu orderů) na pozici, která už hrála. Návraty smyčky E6x patří ke skladbě a nepočítají se.
    /// </summary>
    private void StartNextRow()
    {
        var position = _order * _song.RowsPerPattern + _row;
        var isVisited = double.IsNaN(_firstVisitTimes[position]) is false;
        if (_positionJumped && isVisited)
        {
            _positionJumped = false;
            if (RepeatSong is false)
            {
                _hasEnded = true;
                return;
            }

            // Skladba se cyklí: čas pokračuje od času místa, kam se skočilo, ne dál od konce průchodu.
            _songTime = _firstVisitTimes[position];
        }

        _positionJumped = false;
        if (isVisited is false)
        {
            _firstVisitTimes[position] = _songTime;
            _firstVisitSpeeds[position] = _speed;
            _firstVisitTempos[position] = _beatsPerMinute;
        }

        // Dosud hraný řádek patří do historie; řádek zopakovaný zpožděním patternu sem nevede, ten se nenačítá znovu.
        if (_hasPlayedRow && _analysisOnly is false)
        {
            RememberPlayedRow(LastPlayedOrder, LastPlayedRow);
        }

        _hasPlayedRow = true;

        // Get this row
        _currentRow = _song.Patterns[_song.Orders[_order]].Row[_row];
        LastPlayedOrder = _order;
        LastPlayedRow = _row;

        // Set up for next row (effect might change these values later)
        _row++;
        if (_row >= _song.RowsPerPattern)
        {
            _row = 0;
            _order++;
            if (_order >= _song.Length)
            {
                _order = 0;
                _positionJumped = true;
            }
        }

        // Now update this row and set up effects
        UpdateRow();
    }

    private void UpdateRow()
    {
        var neworder = _order;
        var newrow = _row;
        var positionJumpOnRow = false; // Řádek má skok Bxx nebo Dxx

        // Loop through each track
        for (var track = 0; track < _song.NumberOfTracks; track++)
        {
            // Get note data
            var note = _currentRow.Note[track];

            // Make a copy of each value in the NoteData structure so they'll be easier to work with (less typing)
            var instrumentNumber = note.InstrumentNumber;
            var period = note.Period;
            var effect = note.Effect;
            var effectParameters = note.EffectParameters;
            var effectParameterX = note.EffectParameterX;
            var effectParameterY = note.EffectParameterY;

            // Are we changing the instrument being played?
            if (instrumentNumber > 0)
            {
                _trackData[track].InstrumentNumber = instrumentNumber;
                _trackData[track].Volume = _song.Instruments[instrumentNumber].Volume;
                _trackData[track].MixVolume = _trackData[track].Volume;
                if (effect != 3 && effect != 5)
                {
                    if (period > 0)
                    {
                        _trackData[track].InInstrumentPosition = 0;
                    }
                }
            }
            else
            {
                instrumentNumber = _trackData[track].InstrumentNumber;
            }

            // Are we changing the frequency being played?
            if (period >= 0)
            {
                if (effect != 3 && effect != 5)
                {
                    _trackData[track].InInstrumentPosition = 0;
                }

                // If not a porta effect, then set the channels frequency to the
                // looked up amiga value + or - any finetune
                if (effect != 3 && effect != 5)
                {
                    // TOOD - is this if necessary?
                    if (_trackData[track].InstrumentNumber > 0)
                    {
                        // Remember the note
                        _trackData[track].PeriodIndex = note.PeriodIndex;
                        var periodIndex = _trackData[track].PeriodIndex + _song.Instruments[_trackData[track].InstrumentNumber].FineTune * 84;
                        if (periodIndex >= 0 && periodIndex < SongConstants.ProTrackerPeriods.Length)
                        {
                            _trackData[track].Period_tuned = SongConstants.ProTrackerPeriods[periodIndex];
                        }
                        else
                        {
                            _trackData[track].Period_tuned = 0;
                        }
                    }
                    else
                    {
                        _trackData[track].PeriodIndex = -1;
                        _trackData[track].Period_tuned = 0;
                    }
                }

                // If there is no instrument number or effect then we reset the position
                if (instrumentNumber == 0 && effect == 0)
                {
                    _trackData[track].InInstrumentPosition = 0;
                }

                // Now reset a few things
                _trackData[track].TremoloSpeed = 0;
                _trackData[track].TremoloDepth = 0;
                _trackData[track].SinePosition = 0;
                _trackData[track].SineNegativeFlag = 0;
                _trackData[track].VibratoSlideUp = 0;
                _trackData[track].VibratoSlideDown = 0;
            }

            // Process any effects - need to include 1, 2, 3, 4 and A
            switch (note.Effect)
            {
                // Arpeggio
                case 0x00:
                    break; // tick effect

                // Porta Up
                case 0x01:
                    break; // tick effect

                // Porta Down
                case 0x02:
                    break; // tick effect

                // Porta to Note (3) and Porta + Vol Slide (5)
                case 0x03:
                case 0x05:
                    if (instrumentNumber == 0)
                    {
                        break;
                    }

                    if (note.Period > 0)
                    {
                        _trackData[track].Porta = note.Period;
                    }

                    if (effectParameters > 0 && effect == 0x3)
                    {
                        _trackData[track].PortaSpeed = effectParameters;
                    }

                    break;

                // Vibrato
                case 0x04:
                    if (effectParameterX > 0)
                    {
                        _trackData[track].VibratoSpeed = effectParameterX;
                    }

                    if (effectParameterY > 0)
                    {
                        _trackData[track].VibratoDepth = effectParameterY;
                    }

                    break;

                // Vibrato + Vol Slide
                case 0x06:
                    break; // tick effect

                // Tremolo
                case 0x07:
                    if (effectParameterX > 0)
                    {
                        _trackData[track].TremoloSpeed = effectParameterX;
                    }

                    if (effectParameterY > 0)
                    {
                        _trackData[track].TremoloDepth = effectParameterY;
                    }

                    break;

                // Pan - I make note of this for a future version, although it's not supported in the mixing yet
                case 0x08:
                    if (effectParameters == 0xa4)
                    {
                        _trackData[track].PanValue = 7;
                    }
                    else
                    {
                        _trackData[track].PanValue = (effectParameters >> 3) - 1;
                    }

                    if (_trackData[track].PanValue < 0)
                    {
                        _trackData[track].PanValue = 0;
                    }

                    break;

                // Instrument offset
                case 0x09:
                    _trackData[track].InInstrumentPosition = note.EffectParameters << (FractionalBits + 8);
                    break;

                // Volume Slide
                case 0x0A:
                    break; // tick effect

                // Jump To Pattern
                case 0x0B:
                    neworder = note.EffectParameters;
                    if (neworder >= _song.Length)
                    {
                        neworder = 0;
                    }

                    newrow = 0;
                    _positionJumped = true;
                    positionJumpOnRow = true;

                    // // převzato z 0x0C efektu níže.
                    // _trackData[track].Volume = note.EffectParameters;
                    // _trackData[track].MixVolume = _trackData[track].Volume;
                    break;

                // Set Volume
                case 0x0C:
                    // ProTracker hlasitost nad 64 omezí. Skladby s takovou hodnotou existují (C91 ve space_debris.mod)
                    // a vyšší hlasitost by indexovala mimo tabulku hlasitostí.
                    _trackData[track].Volume = Math.Min(note.EffectParameters, SongConstants.VolumeMax);
                    _trackData[track].MixVolume = _trackData[track].Volume;
                    break;

                // Break from current pattern
                case 0x0D:
                    newrow = effectParameterX * 10 + effectParameterY;
                    if (newrow >= _song.RowsPerPattern) // 63
                    {
                        newrow = 0;
                    }

                    // Další order za tím, jehož řádek se hraje. _order už může být posunutý koncem patternu (Dxx na
                    // řádku 63), od něj by se jeden order přeskočil.
                    neworder = LastPlayedOrder + 1;
                    if (neworder >= _song.Length)
                    {
                        neworder = 0;
                    }

                    _positionJumped = true;
                    positionJumpOnRow = true;
                    break;

                // Extended effects
                case 0x0E:
                    switch (effectParameterX)
                    {
                        // Set filter
                        case 0x00:
                            break; // not supported

                        // Fine porta up
                        case 0x01:
                            _trackData[track].Period_tuned -= effectParameterY;
                            break;

                        // Fine porta down
                        case 0x02:
                            _trackData[track].Period_tuned += effectParameterY;
                            break;

                        // Glissando 
                        case 0x03:
                            break; // not supported


                        // Set vibrato waveform
                        case 0x04:
                            _trackData[track].VibratoWaveForm = effectParameterY;
                            break; // not supported

                        // Set finetune
                        case 0x05:
                            _song.Instruments[instrumentNumber].FineTune = effectParameterY;
                            if (_song.Instruments[instrumentNumber].FineTune > 7)
                            {
                                _song.Instruments[instrumentNumber].FineTune -= 16;
                            }

                            break;

                        // Pattern loop
                        case 0x6:
                            if (effectParameterY == 0)
                            {
                                // Nastavení znaèky kam skákat provedu jen pøi prvním prùchodu.

                                if (_trackData[track].PatternLoopCount < 0)
                                {
                                    _trackData[track].PatternLoopLabel = _row - 1;
                                    _trackData[track].PatternLoopCount = -1;
                                }
                            }
                            else
                            {
                                // Nastavím poèet skoku, pokud je znaèka známá.
                                if (effectParameterY > 0 && _trackData[track].PatternLoopLabel >= 0)
                                {
                                    // Nastavím počet skokù.
                                    if (_trackData[track].PatternLoopCount < 0)
                                    {
                                        _trackData[track].PatternLoopCount = effectParameterY;
                                    }

                                    // Pokud nejsou všechny skoky provedeny, vratím se zpìt na znaèku.
                                    if (_trackData[track].PatternLoopCount > 0)
                                    {
                                        _trackData[track].PatternLoopCount = _trackData[track].PatternLoopCount - 1;
                                        newrow = _trackData[track].PatternLoopLabel;

                                        // Návrat smyčky patří ke skladbě, konec průchodu to není.
                                        _positionJumped = false;
                                        // Pokudj e efekt $E6x na poslení øádce, mechanizmus skákal ma øádku znaèky ale v novém paternu.
                                        // Takto se to ošetøí.
                                        if (_row == 0)
                                        {
                                            neworder = _order - 1;
                                            _order = neworder;
                                        }
                                    }
                                    else
                                        // Reset po dokonèení všech skokù.
                                    if (_trackData[track].PatternLoopCount == 0)
                                    {
                                        // Neresetuji značku, zapamatuju si její poslení hodnotu.
                                        // Resetuji jen poèet skokù.
                                        _trackData[track].PatternLoopCount = -1;
                                    }
                                }
                            }

                            break;

                        // Set tremolo waveform
                        case 0x07:
                            _trackData[track].TremoloWaveForm = effectParameterY;
                            break;

                        // Pos panning -  I make note of this for a future version, 
                        // although it's not supported in the mixing yet
                        case 0x08:
                            _trackData[track].PanValue = effectParameterY;
                            break;

                        // Retrig Note
                        case 0x09:
                            break; // tick effect

                        // Fine volside up
                        case 0x0A:
                            SlideVolume(track, effectParameterY);
                            _trackData[track].MixVolume = _trackData[track].Volume;
                            break;

                        // Fine volside down
                        case 0xB:
                            SlideVolume(track, -effectParameterY);
                            _trackData[track].MixVolume = _trackData[track].Volume;
                            break;

                        // Cut note
                        case 0x0C:
                            // Ořez v ticku 0 (EC0) se musí provést tady, efekty ticku se v ticku 0 nevolají.
                            // Ostatní ticky řeší UpdateEffects.
                            if (effectParameterY == 0)
                            {
                                _trackData[track].Volume = 0;
                                _trackData[track].MixVolume = 0;
                            }

                            break;

                        // Delay note
                        case 0x0D:
                            // ED0 notu nezpožďuje; ztlumení by v ticku 0 už nikdo neodblokoval.
                            if (effectParameterY > 0)
                            {
                                _trackData[track].MixVolume = 0;
                            }

                            break;

                        // Pattern delay
                        case 0x0E:
                            _patternDelay = effectParameterY;
                            break;

                        // Invert loop
                        case 0x0F:
                            break; // not supported
                    }

                    break;

                // Set Speed
                case 0x0F:
                    // Hranice speed a tempa je 0x20 včetně jako v Impulse Trackeru a ModPlugu (ProTracker 2 bere F20
                    // jako 32 BPM). Starší skladby používají F20 jako pomlku na jeden řádek; s tempem 32 BPM by zbytek
                    // skladby hrál 3,9× pomaleji (klisje.mod, rozhodnutí R34 podle nahrávky z Impulse Trackeru).
                    if (effectParameters <= 0x20)
                    {
                        _speed = note.EffectParameters;
                    }
                    else
                    {
                        _beatsPerMinute = note.EffectParameters;
                    }

                    break;

                // If anything makes it this far then we have a problem
                default:
                    // Knihovna nepíše do konzole aplikace (konzolové UI by to rozbilo); hlášení vidí jen debugger.
                    System.Diagnostics.Debug.WriteLine($"Oh oh! Weird effect code {note.Effect:X} at pattern {_song.Orders[_order]} row {_row} track {track}");
                    break;
            }

            // If we have something playing then set the frequency
            if (_trackData[track].Period_tuned > 0)
            {
                _trackData[track].FrequencyInHz = Period2Frequency(_trackData[track].Period_tuned);
            }
        }

        // Skok (Bxx, Dxx) na řádku se zpožděním patternu (EEx, x > 0): ProTracker cílový řádek nehraje a pokračuje
        // řádkem za ním. Stejně OpenMPT (test DelayBreak.mod vyrobený z cndmcrrp.mod), potvrzeno nahrávkou verze SOTA.
        if (positionJumpOnRow && _patternDelay > 0)
        {
            newrow++;
            if (newrow >= _song.RowsPerPattern)
            {
                newrow = 0;
                neworder++;
                if (neworder >= _song.Length)
                {
                    neworder = 0;
                }
            }
        }

        // Update our row and orders
        _row = newrow;
        _order = neworder;
    }

    private void UpdateEffects()
    {
        // Loop through each channel
        for (var track = 0; track < _song.NumberOfTracks; track++)
        {
            // Get note data
            var note = _currentRow.Note[track];

            // Parse it
            var effect = note.Effect; // grab the effect number
            var effectParameters = note.EffectParameters; // grab the effect parameter
            var effectParameterX = note.EffectParameterX;
            var effectParameterY = note.EffectParameterY;

            // Process it
            switch (effect)
            {
                // Arpeggio
                case 0x00:
                    if (effectParameters > 0)
                    {
                        var period = _trackData[track].Period_tuned;
                        switch (_tick % 3)
                        {
                            case 0:
                                period = _trackData[track].Period_tuned;
                                break;
                            case 1:
                                var periodIndex1 = _trackData[track].PeriodIndex + effectParameterX + _song.Instruments[_trackData[track].InstrumentNumber].FineTune * 84;
                                if (periodIndex1 >= 0 && periodIndex1 < SongConstants.ProTrackerPeriods.Length)
                                {
                                    period = SongConstants.ProTrackerPeriods[periodIndex1];
                                }

                                break;
                            case 2:
                                var periodIndex2 = _trackData[track].PeriodIndex + effectParameterY + _song.Instruments[_trackData[track].InstrumentNumber].FineTune * 84;
                                if (periodIndex2 >= 0 && periodIndex2 < SongConstants.ProTrackerPeriods.Length)
                                {
                                    period = SongConstants.ProTrackerPeriods[periodIndex2];
                                }

                                break;
                        }

                        _trackData[track].FrequencyInHz = Period2Frequency(period);
                    }

                    break;

                // Porta up
                case 0x01:
                    _trackData[track].Period_tuned -= effectParameters; // subtract freq
                    _trackData[track].FrequencyInHz = Period2Frequency(_trackData[track].Period_tuned);
                    break;

                // Porta down
                case 0x02:
                    _trackData[track].Period_tuned += effectParameters; // add freq
                    _trackData[track].FrequencyInHz = Period2Frequency(_trackData[track].Period_tuned);
                    break;

                // Porta to note
                case 0x03:
                    DoPorta(track);
                    break;

                // Vibrato
                case 0x04:
                    DoVibrato(track);
                    break;

                // Porta + Vol Slide
                case 0x05:
                    DoPorta(track);
                    SlideVolume(track, effectParameterX - effectParameterY);
                    _trackData[track].MixVolume = _trackData[track].Volume;
                    break;

                // Vibrato + Vol Slide
                case 0x06:
                    DoVibrato(track);
                    _trackData[track].VibratoSlideUp = effectParameterX;
                    _trackData[track].VibratoSlideDown = effectParameterY;
                    SlideVolume(track);
                    _trackData[track].MixVolume = _trackData[track].Volume;
                    break;

                // Tremolo
                case 0x07:
                    DoTremolo(track);
                    break;

                // Pan
                case 0x08:
                    break; // note effect

                // Instrument offset
                case 0x09:
                    break; // note effect

                // Volume slide
                case 0x0A:
                    SlideVolume(track, effectParameterX - effectParameterY);
                    _trackData[track].MixVolume = _trackData[track].Volume;
                    break;

                // Jump To Pattern
                case 0x0B:
                    break; // note effect

                // Set Volume
                case 0x0C:
                    break; // note effect

                // Pattern Break
                case 0x0D:
                    break; // note effect

                // Extended effects
                case 0x0E:
                    switch (effectParameterX)
                    {
                        // Retrig note
                        case 0x9:
                            // E90 notu nikdy znovu nespouští; bez této kontroly by modulo dělilo nulou.
                            if (effectParameterY > 0 && _tick % effectParameterY == effectParameterY - 1)
                            {
                                _trackData[track].InInstrumentPosition = 0;
                            }

                            break;

                        // Cut note
                        case 0xC:
                            if (_tick == effectParameterY)
                            {
                                _trackData[track].Volume = 0;
                                _trackData[track].MixVolume = _trackData[track].Volume;
                                _trackData[track].InInstrumentPosition = 0;
                            }

                            break;

                        // Delay note
                        case 0xD:
                            if (_tick == effectParameterY)
                            {
                                _trackData[track].MixVolume = _trackData[track].Volume;
                                _trackData[track].InInstrumentPosition = 0;
                            }

                            break;

                        // All other Exy effects are note effects
                    }

                    break;

                // Set Speed
                case 0x0F:
                    break; // note effect
            }
        }
    }

    private void DoTremolo(int track)
    {
        if (_trackData[track].TremoloSpeed == 0)
        {
            return;
        }

        // Pozice se maskuje na 64 kroků tabulky (0 až 63); celá perioda tremola trvá 64 / rychlost ticků.
        var sine = SongConstants.SineTable64[_trackData[track].SinePosition & (SongConstants.SineTable64.Length - 1)];

        // Jako v ProTrackeru: odchylka |sinus| * hloubka / 64 se přičte k hlasitosti nástroje, v záporné půlvlně odečte.
        var volumeAdjustment = Math.Sign(sine) * ((Math.Abs(sine) * _trackData[track].TremoloDepth) >> 6);
        _trackData[track].MixVolume = Clip(_trackData[track].Volume + volumeAdjustment, SongConstants.VolumeMin, SongConstants.VolumeMax);
        _trackData[track].SinePosition += _trackData[track].TremoloSpeed;
    }

    private void DoVibrato(int track)
    {
        if (_trackData[track].VibratoSpeed == 0)
        {
            return;
        }

        var vibratoValue = 0;
        var sineIndex = (_trackData[track].SinePosition & 62) - 31;
        switch (_trackData[track].VibratoWaveForm)
        {
            case 0: // sine (default)                                       //   /\    /\     (2 cycles shown)
                vibratoValue = SongConstants.SineTable32[Math.Abs(sineIndex) + /*1*/ +0]; //     \/    \/
                break;

            case 1: // ramp down                      //   | \   | \
                sineIndex = Math.Abs(sineIndex) << 3; //       \ |   \ |
                if (sineIndex < 0) // ramp down
                {
                    sineIndex = 0;
                }

                if (_trackData[track].SinePosition < 0)
                {
                    sineIndex = 255 - sineIndex;
                }

                vibratoValue = sineIndex;
                break;

            case 2: // square       //    ,--,  ,--,
                vibratoValue = 255; //       '--'  '--' 
                break;

            default:
                // warning (variable might not have been initialized)
                vibratoValue = SongConstants.SineTable32[Math.Abs(sineIndex) + 1];
                break;
        }

        vibratoValue *= _trackData[track].VibratoDepth;
        vibratoValue >>= 7;
        if (sineIndex > 0)
        {
            // Checking due to division by zero.
            if (_trackData[track].Period_tuned + vibratoValue > 0)
            {
                _trackData[track].FrequencyInHz = Period2Frequency(_trackData[track].Period_tuned + vibratoValue);
            }
        }
        else
        {
            // Checking due to division by zero.
            if (_trackData[track].Period_tuned - vibratoValue > 0)
            {
                _trackData[track].FrequencyInHz = Period2Frequency(_trackData[track].Period_tuned - vibratoValue);
            }
        }

        // I remember the course of the vibrato.
        _trackData[track].SinePosition = _trackData[track].SinePosition % 62 + _trackData[track].VibratoSpeed;
    }

    private void DoPorta(int track)
    {
        if (_trackData[track].Porta <= 0 || _trackData[track].Period_tuned == _trackData[track].Porta)
        {
            return;
        }

        if (_trackData[track].Period_tuned < _trackData[track].Porta)
        {
            _trackData[track].Period_tuned += _trackData[track].PortaSpeed;
            if (_trackData[track].Period_tuned > _trackData[track].Porta)
            {
                _trackData[track].Period_tuned = _trackData[track].Porta;
            }
        }
        else if (_trackData[track].Period_tuned > _trackData[track].Porta)
        {
            _trackData[track].Period_tuned -= _trackData[track].PortaSpeed;
            if (_trackData[track].Period_tuned < _trackData[track].Porta)
            {
                _trackData[track].Period_tuned = _trackData[track].Porta;
            }
        }

        _trackData[track].FrequencyInHz = Period2Frequency(_trackData[track].Period_tuned);
    }

    private void SlideVolume(int track, int amount)
    {
        if (amount == 0)
        {
            return;
        }

        _trackData[track].Volume = Clip(_trackData[track].Volume + amount + amount, SongConstants.VolumeMin, SongConstants.VolumeMax);
    }

    private void SlideVolume(int track)
    {
        var slideAmount = _trackData[track].VibratoSlideUp - _trackData[track].VibratoSlideDown;
        if (slideAmount == 0)
        {
            return;
        }

        SlideVolume(track, slideAmount);
    }

    /// <param name="chunkStartFrame">Pozice úseku ve výstupu (snímky od PrepareToPlay), kam se ukládají vzorky kanálů.</param>
    private void MixTickChunk(Span<int> leftChannelBuffer, Span<int> rightChannelBuffer, int samplesCount, long chunkStartFrame)
    {
        // Vzorky kanálů pro UI (osciloskop, VU); null, když nejsou zapnuté. Lokální kopie: UI je může vypnout.
        var channelSamples = _channelSamples;
        var channelSamplesMask = channelSamples is null ? 0 : channelSamples[0].Length - 1;
        var channelSamplesStart = (int) (chunkStartFrame & channelSamplesMask);

        // Set up a mixing buffer and clear it,
        // Because the mixed part of non-repeating samples can be shorter than samplesCount
        // and in order to hear the silence, we have to write the silence into the buffers now.
        // The mix loop only writes the samples of the instruments that are actually being played.
        for (var i = 0; i < samplesCount; i++)
        {
            leftChannelBuffer[i] = 0;
            rightChannelBuffer[i] = 0;
        }

        // Loop through each channel and process note data
        for (var track = 0; track < _song.NumberOfTracks; track++)
        {
            // Úsek se nejdřív vynuluje: kanál, který nehraje nebo je vypnutý, se dál přeskočí a ticho v něm musí být.
            var trackSamples = channelSamples?[track];
            if (trackSamples is not null)
            {
                ClearRing(trackSamples, chunkStartFrame, samplesCount);
            }

            if (_song.Channels[track].IsOn is false)
            {
                continue;
            }

            // Make sure I'm actually playing something
            if (_trackData[track].InstrumentNumber <= 0 || _trackData[track].InstrumentNumber > _song.InstrumentsCount)
            {
                continue;
            }

            var instrumentPlayingFrequencyInHz = _trackData[track].FrequencyInHz;
            if (instrumentPlayingFrequencyInHz == 0)
            {
                continue;
            }

            // Make sure this instrument actually contains sound data
            if (_song.Instruments[_trackData[track].InstrumentNumber].Data == null ||
                _song.Instruments[_trackData[track].InstrumentNumber].Data.Length == 0)
            {
                continue;
            }

            // ATTENTION here, Delta tells how many samples I will move in the instrument.                                                            
            // One output channel sample does not necessarily mean one instrument sample.
            // The desired output frequency, for example 44100 Hz, and the note's pitch frequency are combined here.
            // The axiom is that the instruments are sampled at a frequency of 22KHz.
            // One sample of the instrument can thus be repeated several times, or some
            // samples of the instrument can be completely omitted.
            var deltapos = (int)(instrumentPlayingFrequencyInHz * (1 << FractionalBits) / WaveFormat.SampleRate);
            if (deltapos == 0)
            {
                continue;
            }

            var instrument = _song.Instruments[_trackData[track].InstrumentNumber];
            var instrumentLength = instrument.Length << FractionalBits;
            var instrumentLoopStart = instrument.LoopStart << FractionalBits;
            var instrumentLoopEnd = (instrument.LoopStart + instrument.LoopLength) << FractionalBits;
            if (instrumentLoopEnd > instrumentLength)
            {
                instrumentLoopEnd = instrumentLength;
            }

            var inInstrumentPosition = _trackData[track].InInstrumentPosition;
            var trackVolumeTable = _volumeTable[_trackData[track].MixVolume];
            var mixPosition = 0;

            var mixed = (track & 3) == 0 || (track & 3) == 3 ? leftChannelBuffer : rightChannelBuffer;

            // Remaining samples to mix
            var remainingSamplesToMix = samplesCount;
            while (remainingSamplesToMix > 0)
            {
                // How many samples can we mix before we need to loop?
                int cycleSamplesToMix;

                // If I'm a looping instrument then I need to check if it's time to loop back. I also need to figure out
                // how many samples I can mix before I need to loop again
                if (instrumentLoopEnd > 2 << FractionalBits)
                {
                    if (inInstrumentPosition >= instrumentLoopEnd)
                    {
                        //position -= instrumentLoopLength;
                        inInstrumentPosition = instrumentLoopStart;
                    }

                    cycleSamplesToMix = Math.Min(remainingSamplesToMix, (instrumentLoopEnd - inInstrumentPosition - 1) / deltapos + 1);
                    if (cycleSamplesToMix < 0)
                    {
                        cycleSamplesToMix = 0;
                    }

                    remainingSamplesToMix -= cycleSamplesToMix;
                }

                // If I'm not a looping instrument then mix until I'm done playing the entire instrument
                else
                {
                    // If we've already reached the end of the instrument then forget it
                    if (inInstrumentPosition >= instrumentLength)
                    {
                        cycleSamplesToMix = 0;
                    }
                    else
                    {
                        cycleSamplesToMix = Math.Min(samplesCount, (instrumentLength - inInstrumentPosition - 1) / deltapos + 1);
                    }

                    remainingSamplesToMix = 0;
                }

                for (var i = 0; i < cycleSamplesToMix; i++)
                {
                    // Mix this sample in and update our position
                    var realInstrumentPosition = inInstrumentPosition >> FractionalBits;
                    int volumeAdjustedSampleValue;
                    if (ResamplingEnabled)
                    {
                        var sample1 = trackVolumeTable[_song.Instruments[_trackData[track].InstrumentNumber].Data[inInstrumentPosition >> FractionalBits]];
                        // Bounds check for the next sample to prevent IndexOutOfRangeException
                        var nextPosition = (inInstrumentPosition >> FractionalBits) + 1;
                        if (nextPosition < instrument.Data.Length)
                        {
                            var sample2 = trackVolumeTable[_song.Instruments[_trackData[track].InstrumentNumber].Data[nextPosition]];
                            var frac1 = inInstrumentPosition & ((1 << FractionalBits) - 1);
                            var frac2 = (1 << FractionalBits) - frac1;
                            volumeAdjustedSampleValue = (sample1 * frac2 + sample2 * frac1) >> FractionalBits;
                        }
                        else
                        {
                            volumeAdjustedSampleValue = sample1;
                        }
                    }
                    else
                    {
                        var realSampleData = instrument.Data[realInstrumentPosition];
                        volumeAdjustedSampleValue = trackVolumeTable[realSampleData];
                    }

                    if (trackSamples is not null)
                    {
                        // Hodnota se vejde do short: nejvýš 64 × 64 × 128 / 64 = 8 192.
                        trackSamples[(channelSamplesStart + mixPosition) & channelSamplesMask] = (short) volumeAdjustedSampleValue;
                    }

                    mixed[mixPosition++] += volumeAdjustedSampleValue;
                    inInstrumentPosition += deltapos;
                }
            }

            // Save current position
            _trackData[track].InInstrumentPosition = inInstrumentPosition;
        }

        // Aplikace ekvalizéru na smíchané vzorky
        if (Equalizer is not null)
        {
            Equalizer.ApplyEqualization(leftChannelBuffer, rightChannelBuffer, samplesCount);
        }
    }
}
