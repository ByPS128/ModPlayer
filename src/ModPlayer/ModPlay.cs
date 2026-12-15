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

    private Song song = null!; // Do PrepareToPlay null
    private int masterVolume;
    private int beatsPerMinute; // Beats-per-minute...controls length of each tick
    private int[] bufferOfLeftChannel; // Used to delay the left tracks when they're played to the right channel
    private int[] bufferOfRightChannel; // Used to delay the right tracks when they're played to the left channel
    private ChannelsVariation channelsKind;
    private RowData currentRow; // Pointer to the current row being played
    private int order; // Current order being played
    private int? extendedRowTicks; // Laxity EEx extends the current countdown.
    private int patternDelay; // The number of repetitions of the same row of the pattern.
    private int row; // Current row being played
    private int speed; // Speed of mod being played
    private int stereoPanValue;
    private bool isCurrentlyPlaying;
    private bool isPaused;

    /// <summary>
    ///     Surround sound is accomplished in part by mixing each channel into the other channel with a small
    ///     delay. The DELAY constant determines how many samples long that delay should be. I keep this
    ///     delay value fixed at about 23ms. Play around with it to get different effects.
    /// </summary>
    private int surroundSoundDelay;

    private int tick; // Current tick number (there are "speed" ticks between each row)
    private int tickSamplesLeft; // Number of samples left to mix for the current tick
    private long sampleRemainder;
    private long clockTick;
    private ITrackerClock clock = new ProTrackerClock();
    private long[] firstVisitClockTicks = Array.Empty<long>();
    private long[]? timelineClockTicks;
    private TrackData[] trackData = null!; // Stores info for each track being played
    private IWavePlayer? wavePlayer; // Zvukový výstup, který přehrávání spustil; Stop ho zastaví a uvolní
    private readonly Func<IWavePlayer> wavePlayerFactory;

    // Příkazy z jiných vláken, které mění pozici přehrávání; provede je vlákno zvuku na hranici ticku.
    private readonly ConcurrentQueue<Action> pendingCommands = new();

    // Historie snímků přehrávání jako kruhový buffer (délka je mocnina dvou). Musí pokrýt buffer zvukového výstupu:
    // 300 ms výchozí latence NAudio je při nejrychlejším tempu (BPM 255, tick 9,8 ms) 31 ticků.
    private const int SnapshotHistoryLength = 256;
    private PlaybackSnapshot?[] snapshots = new PlaybackSnapshot?[SnapshotHistoryLength];
    private long snapshotsCount; // Počet snímků vydaných od PrepareToPlay
    private long outputFrames; // Počet snímků výstupu vydaných z Read od PrepareToPlay
    private long framesAtPlayStart; // outputFrames ve chvíli, kdy začal hrát současný zvukový výstup
    private double songTime; // Čas skladby v sekundách na začátku ticku, který se bude zpracovávat
    private bool hasEnded; // Skladba skončila (jen bez opakování), vydává se ticho
    private bool positionJumped; // Na příští pozici se jde skokem (Bxx, Dxx, konec seznamu orderů), ne dalším řádkem

    // Řádky, které opravdu hrály před hraným řádkem (pro plynulé pattern view), a jestli už nějaký řádek hraje.
    private const int PlayedRowsHistoryLength = 64;
    private PlayedRow[] playedRows = Array.Empty<PlayedRow>();
    private bool hasPlayedRow;
    private double[] firstVisitTimes = Array.Empty<double>(); // Čas první návštěvy pozice (order * řádky + řádek), NaN = nehrála
    private double[]? timeline; // Časy prvních návštěv z průchodu nanečisto: čas každé pozice v celé skladbě

    // Speed a tempo, se kterými pozice při první návštěvě začíná (před efekty jejího řádku), a totéž z průchodu
    // nanečisto: skok na order je podle nich nastaví.
    private int[] firstVisitSpeeds = Array.Empty<int>();
    private int[] firstVisitTempos = Array.Empty<int>();
    private int[]? timelineSpeeds;
    private int[]? timelineTempos;

    // Speed a tempo na začátku skladby (ProTracker).
    private const int DefaultSpeed = 6;
    private const int DefaultTempo = 125;

    // Průchod nanečisto, který počítá délku skladby: nevydává snímky a nemá zvukový výstup.
    private readonly bool analysisOnly;

    // Vzorky jednotlivých kanálů pro UI (osciloskop, VU): kruhový buffer na kanál, index = pozice ve výstupu & maska.
    // Null, dokud nejsou zapnuté, aby mixer bez UI nic nestál.
    private bool channelSamplesEnabled;
    private short[][]? channelSamples;

    private int[][] volumeTable = null!;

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
        this.wavePlayerFactory = wavePlayerFactory;
    }

    /// <summary>
    ///     Přehrávač pro průchod skladbou nanečisto (výpočet délky).
    /// </summary>
    private ModPlay(bool analysisOnly) : this(() => throw new InvalidOperationException("The song analysis has no sound output."))
    {
        this.analysisOnly = analysisOnly;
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
        if (isCurrentlyPlaying)
        {
            // Z pauzy se pokračuje stejným výstupem, nový by zahodil buffer, který už mixer napočítal.
            Resume();
            return;
        }

        // If our device is already open then close it
        Stop();

        // Nový výstup hlásí přehranou pozici od nuly; odpovídá místu, kam mixer došel teď.
        framesAtPlayStart = Volatile.Read(ref outputFrames);

        // Výstup se uloží, jinak by ho Stop nenašel a přehrávání by nešlo zastavit.
        wavePlayer = wavePlayerFactory();
        wavePlayer.Init(this);
        wavePlayer.Play();
        isCurrentlyPlaying = true;
    }

    public void Stop()
    {
        wavePlayer?.Stop();
        wavePlayer?.Dispose();
        wavePlayer = null;
        isCurrentlyPlaying = false;
        isPaused = false;
    }

    /// <inheritdoc />
    public bool IsPlaying => isCurrentlyPlaying;

    /// <inheritdoc />
    public bool IsPaused => isPaused;

    /// <inheritdoc />
    public void Pause()
    {
        if (isCurrentlyPlaying is false || isPaused || wavePlayer is null)
        {
            return;
        }

        // Výstup se jen pozastaví: zvukovka přestane hrát hned, ne až dohraje buffer, a pozice přehrávání zůstane.
        wavePlayer.Pause();
        isPaused = true;
    }

    /// <inheritdoc />
    public void Resume()
    {
        if (isPaused is false || wavePlayer is null)
        {
            return;
        }

        // NAudio obnoví pozastavený výstup voláním Play.
        wavePlayer.Play();
        isPaused = false;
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
            if (tickSamplesLeft == 0)
            {
                ApplyPendingCommands();

                if (hasEnded is false)
                {
                    // Délka ticku z aktuálního tempa; změna tempa efektem Fxx v tomto ticku platí až od dalšího.
                    ProcessTick(outputFrames + currentPositionInOutputBuffer);
                }
            }

            // Po konci skladby (jen bez opakování) se vydává ticho. Tick se dál nepočítá a každé volání začíná na
            // hranici ticku, aby se prováděly příkazy: skok na order přehrávání znovu rozjede.
            if (hasEnded)
            {
                left.Slice(currentPositionInOutputBuffer, samplesToMix).Clear();
                right.Slice(currentPositionInOutputBuffer, samplesToMix).Clear();
                for (var track = 0; track < song.NumberOfTracks; track++)
                {
                    ClearChannelSamples(track, outputFrames + currentPositionInOutputBuffer, samplesToMix);
                }

                currentPositionInOutputBuffer += samplesToMix;
                samplesToMix = 0;
                tickSamplesLeft = 0;
                break;
            }

            // Ok, so we know that we gotta mix 'tickSamplesLeft' samples into this buffer, see how much room we actually got
            // We will use a smaller number of samples.
            var currentTickSamplesToMixCount = tickSamplesLeft > samplesToMix
                ? samplesToMix
                : tickSamplesLeft;

            // Make a note that we've added this amount
            tickSamplesLeft -= currentTickSamplesToMixCount;
            samplesToMix -= currentTickSamplesToMixCount;

            // Now mix instruments samples into the right places in the buffers!
            MixTickChunk(
                left.Slice(currentPositionInOutputBuffer, currentTickSamplesToMixCount),
                right.Slice(currentPositionInOutputBuffer, currentTickSamplesToMixCount),
                currentTickSamplesToMixCount,
                outputFrames + currentPositionInOutputBuffer);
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
            switch (channelsKind)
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

                        if (channelsKind == ChannelsVariation.StereoPan)
                        {
                            // Oddělení kanálů 100 je plné stereo Amigy, 0 je mono (oba kanály dostanou průměr).
                            // Podíl protějšího kanálu je (100 - oddělení) / 200, celková hlasitost se nemění.
                            var crossMix = 100 - stereoPanValue;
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
                    for (i = 0, j = 0; i < surroundSoundDelay; i++, j += 2)
                    {
                        thissample = ((left[i] + bufferOfRightChannel[i]) >> sampleShift) + bias;
                        mixedOutputBuffer[j] = thissample < lowClip
                            ? lowClip
                            : thissample > hiClip
                                ? hiClip
                                : thissample;
                        thissample = ((right[i] + bufferOfLeftChannel[i]) >> sampleShift) + bias;
                        mixedOutputBuffer[j + 1] = thissample < lowClip
                            ? lowClip
                            : thissample > hiClip
                                ? hiClip
                                : thissample;
                    }

                    for (k = 0; i < currentPositionInOutputBuffer - surroundSoundDelay; i++, j += 2, k++)
                    {
                        thissample = ((left[i] + right[k]) >> sampleShift) + bias;
                        mixedOutputBuffer[j] = thissample < lowClip
                            ? lowClip
                            : thissample > hiClip
                                ? hiClip
                                : thissample;
                        thissample = ((right[i] + left[k]) >> sampleShift) + bias;
                        mixedOutputBuffer[j + 1] = thissample < lowClip
                            ? lowClip
                            : thissample > hiClip
                                ? hiClip
                                : thissample;
                    }

                    for (l = 0; i < currentPositionInOutputBuffer; i++, j += 2, k++, l++)
                    {
                        thissample = ((left[i] + right[k]) >> sampleShift) + bias;
                        mixedOutputBuffer[j] = thissample < lowClip
                            ? lowClip
                            : thissample > hiClip
                                ? hiClip
                                : thissample;
                        bufferOfRightChannel[l] = right[i];
                        thissample = ((right[i] + left[k]) >> sampleShift) + bias;
                        mixedOutputBuffer[j + 1] = thissample < lowClip
                            ? lowClip
                            : thissample > hiClip
                                ? hiClip
                                : thissample;
                        bufferOfLeftChannel[l] = left[i];
                    }

                    break;
                }
            }

            if (WaveFormat.BitsPerSample == 8)
            {
                // Délka výstupu v bajtech = snímky * kanály; samotný počet snímků by u sterea nestačil.
                Write8bitSamplesToBuffer(
                    mixedOutputBuffer,
                    buffer.AsSpan(offset, (samplesCount - samplesToMix) * bufferBytesPerPosition));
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
        Volatile.Write(ref outputFrames, outputFrames + currentPositionInOutputBuffer);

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

        this.volumeTable = volumeTable;
        masterVolume = volume;
    }

    /// <inheritdoc />
    public int MasterVolume => masterVolume;

    /// <inheritdoc />
    public int StereoPan => stereoPanValue;

    /// <inheritdoc />
    public ChannelsVariation ChannelsKind => channelsKind;

    /// <inheritdoc />
    public Song? CurrentSong => song;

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
        return song ?? throw new InvalidOperationException("No song has been prepared, call PrepareToPlay first.");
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
        var tempoAtTickStart = beatsPerMinute;

        // If we're on tick 0 then update the row
        if (tick == 0)
        {
            if (patternDelay > 0)
            {
                patternDelay--;
                if (song.UsesProTrackerReplay)
                {
                    UpdateEffects();
                }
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

        if (analysisOnly is false)
        {
            PublishSnapshot(outputFrame);
        }

        // Tick, ve kterém skladba skončila, už nehraje: čas skladby zůstane na její délce.
        if (hasEnded)
        {
            return;
        }

        var cycles = clock.GetTickCycles(tempoAtTickStart, clockTick++);
        songTime += (double) cycles / ITrackerClock.CyclesPerSecond;
        // Stejný interval pro čas skladby i zvuk. Celočíselný zbytek zabrání kumulaci zaokrouhlení.
        sampleRemainder += (long) WaveFormat.SampleRate * cycles;
        tickSamplesLeft = (int) (sampleRemainder / ITrackerClock.CyclesPerSecond);
        sampleRemainder %= ITrackerClock.CyclesPerSecond;

        // Move on to next tick
        tick++;
        if (tick >= (extendedRowTicks ?? speed))
        {
            tick = 0;
        }
    }

    /// <summary>
    ///     Načte řádek na aktuální pozici a nastaví jeho efekty. Pozná přitom konec průchodu skladbou: skok (Bxx, Dxx,
    ///     konec seznamu orderů) na pozici, která už hrála. Návraty smyčky E6x patří ke skladbě a nepočítají se.
    /// </summary>
    private void StartNextRow()
    {
        var position = order * song.RowsPerPattern + row;
        var isVisited = double.IsNaN(firstVisitTimes[position]) is false;
        if (positionJumped && isVisited)
        {
            positionJumped = false;
            if (RepeatSong is false)
            {
                hasEnded = true;
                return;
            }

            // Skladba se cyklí: čas pokračuje od času místa, kam se skočilo, ne dál od konce průchodu.
            songTime = firstVisitTimes[position];
        }

        positionJumped = false;
        if (isVisited is false)
        {
            firstVisitClockTicks[position] = clockTick;
            firstVisitTimes[position] = songTime;
            firstVisitSpeeds[position] = speed;
            firstVisitTempos[position] = beatsPerMinute;
        }

        // Dosud hraný řádek patří do historie; řádek zopakovaný zpožděním patternu sem nevede, ten se nenačítá znovu.
        if (hasPlayedRow && analysisOnly is false)
        {
            RememberPlayedRow(LastPlayedOrder, LastPlayedRow);
        }

        hasPlayedRow = true;

        // Get this row
        currentRow = song.Patterns[song.Orders[order]].Row[row];
        LastPlayedOrder = order;
        LastPlayedRow = row;

        // Set up for next row (effect might change these values later)
        row++;
        if (row >= song.RowsPerPattern)
        {
            row = 0;
            order++;
            if (order >= song.Length)
            {
                order = 0;
                positionJumped = true;
            }
        }

        // Now update this row and set up effects
        UpdateRow();
    }

    private void UpdateRow()
    {
        extendedRowTicks = null;
        var neworder = order;
        var newrow = row;
        var positionJumpOnRow = false; // Řádek má skok Bxx nebo Dxx

        // Loop through each track
        for (var track = 0; track < song.NumberOfTracks; track++)
        {
            // Get note data
            var note = currentRow.Note[track];

            // Make a copy of each value in the NoteData structure so they'll be easier to work with (less typing)
            var instrumentNumber = note.InstrumentNumber;
            var period = note.Period;
            var effect = note.Effect;
            var effectParameters = note.EffectParameters;
            var effectParameterX = note.EffectParameterX;
            var effectParameterY = note.EffectParameterY;

            var delayNote = effect == 0xE && effectParameterX == 0xD;
            var deferTrigger = delayNote && song.Timing.DeferNoteStart(effectParameterY, period > 0);

            // Are we changing the instrument being played?
            if (instrumentNumber > 0)
            {
                trackData[track].InstrumentNumber = instrumentNumber;
                trackData[track].Volume = song.Instruments[instrumentNumber].Volume;
                trackData[track].MixVolume = trackData[track].Volume;
                if (!deferTrigger)
                {
                    trackData[track].PlayingInstrumentNumber = instrumentNumber;
                }
            }
            else
            {
                instrumentNumber = trackData[track].InstrumentNumber;
            }

            // Are we changing the frequency being played?
            if (period >= 0)
            {
                if (!deferTrigger && effect != 3 && effect != 5)
                {
                    trackData[track].RestartSample();
                    if ((trackData[track].VibratoWaveForm & 4) == 0)
                    {
                        trackData[track].VibratoPhase = 0;
                    }
                }

                // If not a porta effect, then set the channels frequency to the
                // looked up amiga value + or - any finetune
                if (effect != 3 && effect != 5)
                {
                    // TOOD - is this if necessary?
                    if (trackData[track].InstrumentNumber > 0)
                    {
                        // Remember the note
                        trackData[track].PeriodIndex = note.PeriodIndex;
                        var periodIndex = trackData[track].PeriodIndex + song.Instruments[trackData[track].InstrumentNumber].FineTune * 84;
                        if (note.LaxityTuningStep > 0)
                        {
                            trackData[track].Period_tuned = period - note.LaxityTuningStep * song.Instruments[instrumentNumber].FineTune;
                        }
                        else if (periodIndex >= 0 && periodIndex < SongConstants.ProTrackerPeriods.Length)
                        {
                            trackData[track].Period_tuned = SongConstants.ProTrackerPeriods[periodIndex];
                        }
                        else
                        {
                            trackData[track].Period_tuned = 0;
                        }
                    }
                    else
                    {
                        trackData[track].PeriodIndex = -1;
                        trackData[track].Period_tuned = 0;
                    }
                }

                // If there is no instrument number or effect then we reset the position
                if (instrumentNumber == 0 && effect == 0)
                {
                    trackData[track].RestartSample();
                }

                // Now reset a few things
                trackData[track].TremoloSpeed = 0;
                trackData[track].TremoloDepth = 0;
                trackData[track].SinePosition = 0;
                trackData[track].SineNegativeFlag = 0;
                trackData[track].VibratoSlideUp = 0;
                trackData[track].VibratoSlideDown = 0;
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
                        var fineTune = song.Instruments[instrumentNumber].FineTune;
                        trackData[track].Porta = song.UsesProTrackerReplay && note.Period is >= 113 and <= 856
                            ? SongConstants.TonePortamentoTarget(note.Period, fineTune)
                            : note.Period - note.LaxityTuningStep * fineTune;
                        trackData[track].PortaSlidesUp = trackData[track].Period_tuned > trackData[track].Porta;
                        if (song.UsesProTrackerReplay && trackData[track].Period_tuned == trackData[track].Porta)
                        {
                            trackData[track].Porta = 0;
                        }
                    }

                    if (effectParameters > 0 && effect == 0x3)
                    {
                        trackData[track].PortaSpeed = effectParameters;
                    }

                    break;

                // Vibrato
                case 0x04:
                    if (effectParameterX > 0)
                    {
                        trackData[track].VibratoSpeed = effectParameterX;
                    }

                    if (effectParameterY > 0)
                    {
                        trackData[track].VibratoDepth = effectParameterY;
                    }

                    break;

                // Vibrato + Vol Slide
                case 0x06:
                    break; // tick effect

                // Tremolo
                case 0x07:
                    if (effectParameterX > 0)
                    {
                        trackData[track].TremoloSpeed = effectParameterX;
                    }

                    if (effectParameterY > 0)
                    {
                        trackData[track].TremoloDepth = effectParameterY;
                    }

                    break;

                // Pan - I make note of this for a future version, although it's not supported in the mixing yet
                case 0x08:
                    if (effectParameters == 0xa4)
                    {
                        trackData[track].PanValue = 7;
                    }
                    else
                    {
                        trackData[track].PanValue = (effectParameters >> 3) - 1;
                    }

                    if (trackData[track].PanValue < 0)
                    {
                        trackData[track].PanValue = 0;
                    }

                    break;

                // Instrument offset
                case 0x09:
                    trackData[track].RestartSample(note.EffectParameters << (FractionalBits + 8));
                    break;

                // Volume Slide
                case 0x0A:
                    break; // tick effect

                // Jump To Pattern
                case 0x0B:
                    neworder = note.EffectParameters;
                    if (neworder >= song.Length)
                    {
                        neworder = 0;
                    }

                    newrow = 0;
                    positionJumped = true;
                    positionJumpOnRow = true;

                    // // převzato z 0x0C efektu níže.
                    // trackData[track].Volume = note.EffectParameters;
                    // trackData[track].MixVolume = trackData[track].Volume;
                    break;

                // Set Volume
                case 0x0C:
                    // ProTracker hlasitost nad 64 omezí. Skladby s takovou hodnotou existují (C91 ve space_debris.mod)
                    // a vyšší hlasitost by indexovala mimo tabulku hlasitostí.
                    trackData[track].Volume = Math.Min(note.EffectParameters, SongConstants.VolumeMax);
                    trackData[track].MixVolume = trackData[track].Volume;
                    break;

                // Break from current pattern
                case 0x0D:
                    newrow = effectParameterX * 10 + effectParameterY;
                    if (newrow >= song.RowsPerPattern) // 63
                    {
                        newrow = 0;
                    }

                    // Další order za tím, jehož řádek se hraje. order už může být posunutý koncem patternu (Dxx na
                    // řádku 63), od něj by se jeden order přeskočil.
                    neworder = LastPlayedOrder + 1;
                    if (neworder >= song.Length)
                    {
                        neworder = 0;
                    }

                    positionJumped = true;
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
                            SlidePeriod(track, effectParameterY, up: true);
                            break;

                        // Fine porta down
                        case 0x02:
                            SlidePeriod(track, effectParameterY, up: false);
                            break;

                        // Glissando 
                        case 0x03:
                            break; // not supported


                        // Set vibrato waveform
                        case 0x04:
                            trackData[track].VibratoWaveForm = effectParameterY;
                            break; // not supported

                        // Set finetune
                        case 0x05:
                            song.Instruments[instrumentNumber].FineTune = effectParameterY;
                            if (song.Instruments[instrumentNumber].FineTune > 7)
                            {
                                song.Instruments[instrumentNumber].FineTune -= 16;
                            }

                            break;

                        // Pattern loop
                        case 0x6:
                            if (effectParameterY == 0)
                            {
                                // Nastavení znaèky kam skákat provedu jen pøi prvním prùchodu.

                                if (trackData[track].PatternLoopCount < 0)
                                {
                                    trackData[track].PatternLoopLabel = row - 1;
                                    trackData[track].PatternLoopCount = -1;
                                }
                            }
                            else
                            {
                                // Nastavím poèet skoku, pokud je znaèka známá.
                                if (effectParameterY > 0 && trackData[track].PatternLoopLabel >= 0)
                                {
                                    // Nastavím počet skokù.
                                    if (trackData[track].PatternLoopCount < 0)
                                    {
                                        trackData[track].PatternLoopCount = effectParameterY;
                                    }

                                    // Pokud nejsou všechny skoky provedeny, vratím se zpìt na znaèku.
                                    if (trackData[track].PatternLoopCount > 0)
                                    {
                                        trackData[track].PatternLoopCount = trackData[track].PatternLoopCount - 1;
                                        newrow = trackData[track].PatternLoopLabel;

                                        // Návrat smyčky patří ke skladbě, konec průchodu to není.
                                        positionJumped = false;
                                        // Pokudj e efekt $E6x na poslení øádce, mechanizmus skákal ma øádku znaèky ale v novém paternu.
                                        // Takto se to ošetøí.
                                        if (row == 0)
                                        {
                                            neworder = order - 1;
                                            order = neworder;
                                        }
                                    }
                                    else
                                        // Reset po dokonèení všech skokù.
                                    if (trackData[track].PatternLoopCount == 0)
                                    {
                                        // Neresetuji značku, zapamatuju si její poslení hodnotu.
                                        // Resetuji jen poèet skokù.
                                        trackData[track].PatternLoopCount = -1;
                                    }
                                }
                            }

                            break;

                        // Set tremolo waveform
                        case 0x07:
                            trackData[track].TremoloWaveForm = effectParameterY;
                            break;

                        // Pos panning -  I make note of this for a future version, 
                        // although it's not supported in the mixing yet
                        case 0x08:
                            trackData[track].PanValue = effectParameterY;
                            break;

                        // Retrig Note
                        case 0x09:
                            if (song.Timing.Retrigger(effectParameterY, 0, speed, period > 0))
                            {
                                trackData[track].RestartSample();
                            }

                            break;

                        // Fine volside up
                        case 0x0A:
                            SlideVolume(track, effectParameterY);
                            trackData[track].MixVolume = trackData[track].Volume;
                            break;

                        // Fine volside down
                        case 0xB:
                            SlideVolume(track, -effectParameterY);
                            trackData[track].MixVolume = trackData[track].Volume;
                            break;

                        // Cut note
                        case 0x0C:
                            // Ořez v ticku 0 (EC0) se musí provést tady, efekty ticku se v ticku 0 nevolají.
                            // Ostatní ticky řeší UpdateEffects.
                            if (effectParameterY == 0)
                            {
                                trackData[track].Volume = 0;
                                trackData[track].MixVolume = 0;
                            }

                            break;

                        // Pattern delay
                        case 0x0E:
                            if (song.Timing == EffectTiming.Laxity)
                            {
                                var duration = speed * effectParameterY;
                                extendedRowTicks = duration == 0
                                    ? 65536
                                    : duration;
                            }
                            else
                            {
                                patternDelay = effectParameterY;
                            }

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
                    if (effectParameters == 0 && song.UsesProTrackerReplay)
                    {
                        hasEnded = true;
                        return;
                    }

                    if (effectParameters <= 0x20)
                    {
                        speed = note.EffectParameters;
                    }
                    else
                    {
                        beatsPerMinute = note.EffectParameters;
                    }

                    break;

                // If anything makes it this far then we have a problem
                default:
                    // Knihovna nepíše do konzole aplikace (konzolové UI by to rozbilo); hlášení vidí jen debugger.
                    System.Diagnostics.Debug.WriteLine($"Oh oh! Weird effect code {note.Effect:X} at pattern {song.Orders[order]} row {row} track {track}");
                    break;
            }

            // If we have something playing then set the frequency
            var writePeriod = song.Timing == EffectTiming.Laxity
                ? period > 0 && effect is not (3 or 5)
                : !song.UsesProTrackerReplay || period > 0 || effect != 0xC;
            if (writePeriod && !deferTrigger && trackData[track].Period_tuned > 0)
            {
                trackData[track].FrequencyInHz = Period2Frequency(trackData[track].Period_tuned);
            }
        }

        // Skok (Bxx, Dxx) na řádku se zpožděním patternu (EEx, x > 0): ProTracker cílový řádek nehraje a pokračuje
        // řádkem za ním. Stejně OpenMPT (test DelayBreak.mod vyrobený z cndmcrrp.mod), potvrzeno nahrávkou verze SOTA.
        if (positionJumpOnRow && patternDelay > 0)
        {
            newrow++;
            if (newrow >= song.RowsPerPattern)
            {
                newrow = 0;
                neworder++;
                if (neworder >= song.Length)
                {
                    neworder = 0;
                }
            }
        }

        // Update our row and orders
        row = newrow;
        order = neworder;
    }

    private void UpdateEffects()
    {
        // Loop through each channel
        for (var track = 0; track < song.NumberOfTracks; track++)
        {
            // Get note data
            var note = currentRow.Note[track];

            // Parse it
            var effect = note.Effect; // grab the effect number
            var effectParameters = note.EffectParameters; // grab the effect parameter
            var effectParameterX = note.EffectParameterX;
            var effectParameterY = note.EffectParameterY;

            // The Kefrens replay restores the channel period on ordinary effect ticks.
            if (song.Timing == EffectTiming.Laxity && trackData[track].Period_tuned > 0
                && (effect == 0 && effectParameters == 0 || effect is 0xA or 0xC))
            {
                trackData[track].FrequencyInHz = Period2Frequency(trackData[track].Period_tuned);
            }

            // Process it
            switch (effect)
            {
                // Arpeggio
                case 0x00:
                    if (effectParameters > 0)
                    {
                        var period = trackData[track].Period_tuned;
                        var step = song.Timing == EffectTiming.Laxity
                            ? (((extendedRowTicks ?? speed) - tick) & 31) % 3
                            : tick % 3;
                        if (step != 0)
                        {
                            var offset = step == 1
                                ? effectParameterX
                                : effectParameterY;
                            var fineTune = song.Instruments[trackData[track].InstrumentNumber].FineTune;
                            if (song.UsesProTrackerReplay && period is >= 113 and <= 907)
                            {
                                period = SongConstants.ArpeggioPeriod(period, fineTune, offset);
                            }
                            else
                            {
                                var index = trackData[track].PeriodIndex + offset + fineTune * 84;
                                if (index >= 0 && index < SongConstants.ProTrackerPeriods.Length)
                                {
                                    period = SongConstants.ProTrackerPeriods[index];
                                }
                            }
                        }

                        trackData[track].FrequencyInHz = Period2Frequency(period);
                    }

                    break;

                // Porta up
                case 0x01:
                    SlidePeriod(track, effectParameters, up: true);
                    trackData[track].FrequencyInHz = Period2Frequency(trackData[track].Period_tuned);
                    break;

                // Porta down
                case 0x02:
                    SlidePeriod(track, effectParameters, up: false);
                    trackData[track].FrequencyInHz = Period2Frequency(trackData[track].Period_tuned);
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
                    SlideVolume(track, effectParameterX != 0 ? effectParameterX : -effectParameterY);
                    trackData[track].MixVolume = trackData[track].Volume;
                    break;

                // Vibrato + Vol Slide
                case 0x06:
                    DoVibrato(track);
                    SlideVolume(track, effectParameterX != 0 ? effectParameterX : -effectParameterY);
                    trackData[track].MixVolume = trackData[track].Volume;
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
                    SlideVolume(track, effectParameterX != 0 ? effectParameterX : -effectParameterY);
                    trackData[track].MixVolume = trackData[track].Volume;
                    break;

                // Jump To Pattern
                case 0x0B:
                    break; // note effect

                // Set Volume
                case 0x0C:
                    if (song.UsesProTrackerReplay && trackData[track].Period_tuned > 0)
                    {
                        trackData[track].FrequencyInHz = Period2Frequency(trackData[track].Period_tuned);
                    }

                    break;

                // Pattern Break
                case 0x0D:
                    break; // note effect

                // Extended effects
                case 0x0E:
                    switch (effectParameterX)
                    {
                        // Při EEx se v opakované skupině provádějí efekty i v kroku nula.
                        case 0xA when tick == 0:
                            SlideVolume(track, effectParameterY);
                            trackData[track].MixVolume = trackData[track].Volume;
                            break;

                        case 0xB when tick == 0:
                            SlideVolume(track, -effectParameterY);
                            trackData[track].MixVolume = trackData[track].Volume;
                            break;

                        // Retrig note
                        case 0x9:
                            // E90 notu nikdy znovu nespouští; bez této kontroly by modulo dělilo nulou.
                            var rowTicks = extendedRowTicks ?? speed;
                            if (song.Timing.Retrigger(effectParameterY, tick, rowTicks, note.Period > 0))
                            {
                                trackData[track].RestartSample();
                            }

                            break;

                        // Cut note
                        case 0xC:
                            if (tick == effectParameterY)
                            {
                                trackData[track].Volume = 0;
                                trackData[track].MixVolume = trackData[track].Volume;
                                trackData[track].RestartSample();
                            }

                            break;

                        // Delay note
                        case 0xD:
                            var triggerTick = (extendedRowTicks ?? speed) - speed + effectParameterY;
                            if ((!song.UsesProTrackerReplay || tick == triggerTick) && trackData[track].Period_tuned > 0)
                            {
                                trackData[track].FrequencyInHz = Period2Frequency(trackData[track].Period_tuned);
                            }

                            if (tick == triggerTick && song.Timing.TriggerDelayedNote(note.Period > 0))
                            {
                                trackData[track].MixVolume = trackData[track].Volume;
                                trackData[track].RestartSample();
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
        if (trackData[track].TremoloSpeed == 0)
        {
            return;
        }

        // Pozice se maskuje na 64 kroků tabulky (0 až 63); celá perioda tremola trvá 64 / rychlost ticků.
        var sine = SongConstants.SineTable64[trackData[track].SinePosition & (SongConstants.SineTable64.Length - 1)];

        // Jako v ProTrackeru: odchylka |sinus| * hloubka / 64 se přičte k hlasitosti nástroje, v záporné půlvlně odečte.
        var volumeAdjustment = Math.Sign(sine) * ((Math.Abs(sine) * trackData[track].TremoloDepth) >> 6);
        trackData[track].MixVolume = Clip(
            trackData[track].Volume + volumeAdjustment,
            SongConstants.VolumeMin,
            SongConstants.VolumeMax);
        trackData[track].SinePosition += trackData[track].TremoloSpeed;
    }

    private void DoVibrato(int track)
    {
        var channel = trackData[track];
        var phase = channel.VibratoPhase;
        var index = phase & 31;
        var amplitude = (channel.VibratoWaveForm & 3) switch
        {
            0 => SongConstants.SineTable32[index],
            1 => phase < 32 ? index << 3 : 255 - (index << 3),
            _ => 255
        };
        var delta = amplitude * channel.VibratoDepth >> 7;
        var period = channel.Period_tuned + (phase < 32 ? delta : -delta);
        if (period > 0)
        {
            channel.FrequencyInHz = Period2Frequency(period);
        }

        channel.VibratoPhase = (phase + channel.VibratoSpeed) & 63;
    }

    private void SlidePeriod(int track, int amount, bool up)
    {
        var channel = trackData[track];
        var period = channel.Period_tuned + (up ? -amount : amount);
        if (song.UsesProTrackerReplay)
        {
            // 2.3D porovnává spodních 12 bitů a omezuje jen mez ve směru skluzu.
            period = up
                ? Math.Max(113, period & 0xFFF)
                : Math.Min(856, period & 0xFFF);
        }

        channel.Period_tuned = period;
    }

    private void DoPorta(int track)
    {
        if (trackData[track].Porta <= 0 || trackData[track].Period_tuned == trackData[track].Porta)
        {
            return;
        }

        var slidesUp = !song.UsesProTrackerReplay
            ? trackData[track].Period_tuned > trackData[track].Porta
            : trackData[track].PortaSlidesUp;
        if (!slidesUp)
        {
            trackData[track].Period_tuned += trackData[track].PortaSpeed;
            if (trackData[track].Period_tuned > trackData[track].Porta)
            {
                trackData[track].Period_tuned = trackData[track].Porta;
            }
        }
        else
        {
            trackData[track].Period_tuned -= trackData[track].PortaSpeed;
            if (trackData[track].Period_tuned < trackData[track].Porta)
            {
                trackData[track].Period_tuned = trackData[track].Porta;
            }
        }

        trackData[track].FrequencyInHz = Period2Frequency(trackData[track].Period_tuned);
        if (song.UsesProTrackerReplay && trackData[track].Period_tuned == trackData[track].Porta)
        {
            trackData[track].Porta = 0;
        }
    }

    private void SlideVolume(int track, int amount)
    {
        if (amount == 0)
        {
            return;
        }

        trackData[track].Volume = Clip(
            trackData[track].Volume + amount,
            SongConstants.VolumeMin,
            SongConstants.VolumeMax);
    }

    /// <param name="chunkStartFrame">Pozice úseku ve výstupu (snímky od PrepareToPlay), kam se ukládají vzorky kanálů.</param>
    private void MixTickChunk(
        Span<int> leftChannelBuffer,
        Span<int> rightChannelBuffer,
        int samplesCount,
        long chunkStartFrame)
    {
        // Vzorky kanálů pro UI (osciloskop, VU); null, když nejsou zapnuté. Lokální kopie: UI je může vypnout.
        var channelSamples = this.channelSamples;
        var channelSamplesMask = channelSamples is null
            ? 0
            : channelSamples[0].Length - 1;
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
        for (var track = 0; track < song.NumberOfTracks; track++)
        {
            // Úsek se nejdřív vynuluje: kanál, který nehraje nebo je vypnutý, se dál přeskočí a ticho v něm musí být.
            var trackSamples = channelSamples?[track];
            if (trackSamples is not null)
            {
                ClearRing(trackSamples, chunkStartFrame, samplesCount);
            }

            if (song.Channels[track].IsOn is false)
            {
                continue;
            }

            // Make sure I'm actually playing something
            var playingInstrument = trackData[track].PlayingInstrumentNumber;
            if (playingInstrument <= 0 || playingInstrument >= song.Instruments.Length)
            {
                continue;
            }

            var instrumentPlayingFrequencyInHz = trackData[track].FrequencyInHz;
            if (instrumentPlayingFrequencyInHz == 0)
            {
                continue;
            }

            // Make sure this instrument actually contains sound data
            var instrument = song.Instruments[playingInstrument];
            if (instrument.Data is null || instrument.Data.Length == 0)
            {
                continue;
            }

            // ATTENTION here, Delta tells how many samples I will move in the instrument.                                                            
            // One output channel sample does not necessarily mean one instrument sample.
            // The desired output frequency, for example 44100 Hz, and the note's pitch frequency are combined here.
            // The axiom is that the instruments are sampled at a frequency of 22KHz.
            // One sample of the instrument can thus be repeated several times, or some
            // samples of the instrument can be completely omitted.
            var deltapos = (int) (instrumentPlayingFrequencyInHz * (1 << FractionalBits) / WaveFormat.SampleRate);
            if (deltapos == 0)
            {
                continue;
            }

            var instrumentLength = instrument.Length << FractionalBits;
            var instrumentLoopStart = instrument.LoopStart << FractionalBits;
            var instrumentLoopEnd = (instrument.LoopStart + instrument.LoopLength) << FractionalBits;
            if (instrumentLoopEnd > instrumentLength)
            {
                instrumentLoopEnd = instrumentLength;
            }

            var hasLoop = instrument.LoopLength > 2 && instrumentLoopEnd > instrumentLoopStart;
            var cycleEnd = instrument.PlayFullSampleBeforeLoop && !trackData[track].InRepeat
                ? instrumentLength
                : instrumentLoopEnd;
            var inInstrumentPosition = trackData[track].InInstrumentPosition;
            var trackVolumeTable = volumeTable[trackData[track].MixVolume];
            var mixPosition = 0;

            var mixed = (track & 3) == 0 || (track & 3) == 3
                ? leftChannelBuffer
                : rightChannelBuffer;

            // Remaining samples to mix
            var remainingSamplesToMix = samplesCount;
            while (remainingSamplesToMix > 0)
            {
                // How many samples can we mix before we need to loop?
                int cycleSamplesToMix;

                // If I'm a looping instrument then I need to check if it's time to loop back. I also need to figure out
                // how many samples I can mix before I need to loop again
                if (hasLoop)
                {
                    if (inInstrumentPosition >= cycleEnd)
                    {
                        var overshoot = inInstrumentPosition - cycleEnd;
                        inInstrumentPosition = instrumentLoopStart + overshoot % (instrumentLoopEnd - instrumentLoopStart);
                        cycleEnd = instrumentLoopEnd;
                        trackData[track].InRepeat = true;
                    }

                    cycleSamplesToMix = Math.Min(
                        remainingSamplesToMix,
                        (cycleEnd - inInstrumentPosition - 1) / deltapos + 1);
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
                        cycleSamplesToMix = Math.Min(
                            samplesCount,
                            (instrumentLength - inInstrumentPosition - 1) / deltapos + 1);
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
                        var sample1 = trackVolumeTable[instrument.Data[inInstrumentPosition >> FractionalBits]];
                        // Bounds check for the next sample to prevent IndexOutOfRangeException
                        var nextPosition = (inInstrumentPosition >> FractionalBits) + 1;
                        if (hasLoop && nextPosition == cycleEnd >> FractionalBits)
                        {
                            nextPosition = instrument.LoopStart;
                        }

                        if (nextPosition < instrument.Data.Length)
                        {
                            var sample2 = trackVolumeTable[instrument.Data[nextPosition]];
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
            trackData[track].InInstrumentPosition = inInstrumentPosition;
        }

        // Aplikace ekvalizéru na smíchané vzorky
        if (Equalizer is not null)
        {
            Equalizer.ApplyEqualization(leftChannelBuffer, rightChannelBuffer, samplesCount);
        }
    }
}
