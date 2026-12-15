using System.Buffers;
using System.Numerics;
using ModPlayer.Models;
using NAudio.Wave;

namespace ModPlayer;

// This section contains support methods for the ModPlay class that do not need to be seen in the main implementation of the class.
public sealed partial class ModPlay
{
    /// <inheritdoc />
    public void JumpToOrder(int newOrderNumber)
    {
        if (newOrderNumber < 0 || newOrderNumber >= song.Length)
        {
            throw new ArgumentOutOfRangeException(
                nameof(newOrderNumber),
                newOrderNumber,
                $"The order has to be from 0 to {song.Length - 1}.");
        }

        // Pozici čte a mění vlákno zvuku, skok proto provede ono samo na hranici ticku (ApplyPendingCommands).
        pendingCommands.Enqueue(() =>
        {
            order = newOrderNumber;
            row = 0;
            tick = 0;
            patternDelay = 0;

            // Skok rozjede i skladbu, která už skončila, a sám konec průchodu neznamená.
            hasEnded = false;
            positionJumped = false;

            // Čas skladby je čas začátku cílového orderu, pokud ho průchod nanečisto zná.
            var position = newOrderNumber * song.RowsPerPattern;
            if (timeline is not null && double.IsNaN(timeline[position]) is false)
            {
                songTime = timeline[position];
                clockTick = timelineClockTicks![position];
                var elapsedCycles = (long) Math.Round(songTime * ITrackerClock.CyclesPerSecond);
                sampleRemainder = elapsedCycles % ITrackerClock.CyclesPerSecond * WaveFormat.SampleRate % ITrackerClock.CyclesPerSecond;
            }

            // Speed a tempo, se kterými cílový order začíná při normálním přehrávání; jinak by se hrálo tempem místa,
            // odkud se skákalo (teenagdi.mod mění speed mezi ordery 5 a 9).
            (speed, beatsPerMinute) = SpeedAndTempoAtOrderStart(newOrderNumber);
        });
    }

    /// <summary>
    ///     Speed a tempo na začátku orderu. Z průchodu nanečisto, tedy stav, se kterým order začne při normálním
    ///     přehrávání. Order, kam průchod nedošel (přeskočí ho skok), dostane výchozí hodnoty změněné příkazy Fxx
    ///     orderů před ním v pořadí (skoky se tu nesledují).
    /// </summary>
    private (int Speed, int Tempo) SpeedAndTempoAtOrderStart(int order)
    {
        var position = order * song.RowsPerPattern;
        if (timeline is not null && timelineSpeeds is not null && timelineTempos is not null && double.IsNaN(timeline[position]) is false)
        {
            return (timelineSpeeds[position], timelineTempos[position]);
        }

        var speed = DefaultSpeed;
        var tempo = DefaultTempo;
        for (var previousOrder = 0; previousOrder < order; previousOrder++)
        {
            foreach (var row in song.Patterns[song.Orders[previousOrder]].Row)
            {
                foreach (var note in row.Note)
                {
                    // F00 se přeskakuje: nulový speed by přehrávání nehrál (odložený nález 15).
                    if (note.Effect != 0x0F || note.EffectParameters == 0)
                    {
                        continue;
                    }

                    if (note.EffectParameters <= 0x20)
                    {
                        speed = note.EffectParameters;
                    }
                    else
                    {
                        tempo = note.EffectParameters;
                    }
                }
            }
        }

        return (speed, tempo);
    }

    // Strop průchodu nanečisto. Skladba, která do té doby neskončí ani se nevrátí, nemá známou délku.
    private const double MaxAnalyzedSeconds = 2 * 60 * 60;

    /// <summary>
    ///     Spočítá délku jednoho průchodu skladbou a čas začátku každé pozice: přehraje skladbu nanečisto (bez mixu)
    ///     stejným kódem jako přehrávání, takže tempo, Fxx, smyčky E6x i skoky odpovídají skutečnosti.
    /// </summary>
    private void AnalyzeSong()
    {
        timeline = null;
        timelineSpeeds = null;
        timelineTempos = null;
        SongDuration = null;
        try
        {
            var analyzer = new ModPlay(analysisOnly: true) { RepeatSong = false };
            analyzer.PrepareToPlay(
                CopyForAnalysis(song),
                WaveFormat.SampleRate,
                WaveFormat.BitsPerSample,
                channelsKind,
                SongConstants.VolumeMax);
            while (analyzer.hasEnded is false && analyzer.songTime < MaxAnalyzedSeconds)
            {
                analyzer.ProcessTick(0);
            }

            timelineClockTicks = analyzer.firstVisitClockTicks;
            timeline = analyzer.firstVisitTimes;
            timelineSpeeds = analyzer.firstVisitSpeeds;
            timelineTempos = analyzer.firstVisitTempos;
            SongDuration = analyzer.hasEnded
                ? ToTimeSpan(analyzer.songTime)
                : null;
        }
        catch (Exception)
        {
            // Délka je jen informace pro UI. Chyba průchodu nanečisto nesmí znemožnit přehrávání; stejná chyba by se
            // při přehrávání projevila až na svém místě ve skladbě. Skok na order pak speed a tempo dopočítá z Fxx.
            timeline = null;
            timelineSpeeds = null;
            timelineTempos = null;
            SongDuration = null;
        }
    }

    /// <summary>
    ///     Kopie skladby pro průchod nanečisto. Efekt E5x mění finetune nástroje a PrepareToPlay zapíná všechny
    ///     kanály, originál se proto měnit nesmí; patterny a data vzorků se jen čtou a sdílí se.
    /// </summary>
    private static Song CopyForAnalysis(Song song)
    {
        return song with
        {
            Instruments = song.Instruments.Select(instrument => instrument is null ? null! : instrument with { }).ToArray(),
            Channels = song.Channels.Select(_ => new ChannelData()).ToArray()
        };
    }

    /// <summary>
    ///     Provede příkazy zadané z jiných vláken (skok na order). Volá se jen na hranici ticku z vlákna zvuku.
    /// </summary>
    private void ApplyPendingCommands()
    {
        while (pendingCommands.TryDequeue(out var command))
        {
            command();
        }
    }

    /// <inheritdoc />
    public void TurnOnOffAllChannels(bool setOn)
    {
        for (var trackNumber = 0; trackNumber < song.NumberOfTracks; trackNumber++)
        {
            song.TurnOnOffChannel(trackNumber, setOn);
        }
    }

    /// <inheritdoc />
    public void SetStereoPan(int newStereoPanValue)
    {
        stereoPanValue = Math.Clamp(newStereoPanValue, 0, 100);
    }

    public void SetEqualizer(int numberOfBands)
    {
        lock (equalizerSetupLock)
        {
            if (numberOfBands <= 0)
            {
                equalizer = null;
                return;
            }

            if (WaveFormat is null)
            {
                throw new InvalidOperationException("Call PrepareToPlay before setting up the equalizer.");
            }

            equalizer = new Equalizer(WaveFormat.SampleRate, numberOfBands);
        }
    }

    /// <inheritdoc />
    public void PrepareToPlay(
        Song song,
        int playbackFrequencyInHz,
        int bitsPerSample,
        ChannelsVariation channelsKind,
        int volumeLevel)
    {
        this.song = song;
        this.channelsKind = channelsKind;
        var numberOfChannels = channelsKind == ChannelsVariation.Mono
            ? 1
            : 2;

        // Set up the kind of waveform data we want
        var waveFormat = WaveFormat.CreateCustomFormat(
            WaveFormatEncoding.Pcm,
            playbackFrequencyInHz,
            numberOfChannels,
            numberOfChannels * playbackFrequencyInHz * bitsPerSample / 8,
            numberOfChannels * bitsPerSample / 8,
            bitsPerSample);

        lock (equalizerSetupLock)
        {
            WaveFormat = waveFormat;
            equalizer?.PrepareForSong(playbackFrequencyInHz);
        }

        surroundSoundDelay = playbackFrequencyInHz / 44;

        SetMasterVolume(volumeLevel);
        TurnOnOffAllChannels(true);

        // Reset all track data
        // Rutina Kefrens po vypnutí DMA naprogramuje CIA B na $137 cyklů a teprve
        // při tomto přerušení povolí čtení nového vzorku. Při 44,1 kHz jde o 19 snímků.
        var dmaStartDelay = song.Timing == EffectTiming.Laxity
            ? (int) Math.Round(0x137 * (double) playbackFrequencyInHz / ITrackerClock.CyclesPerSecond)
            : 0;
        trackData = new TrackData[this.song.NumberOfTracks];
        for (var track = 0; track < this.song.NumberOfTracks; track++)
        {
            trackData[track] = new TrackData { DmaStartDelayFrames = dmaStartDelay };
        }

        // Get ready to play
        speed = DefaultSpeed;
        beatsPerMinute = DefaultTempo;
        tickSamplesLeft = 0;
        clock = song.Timing == EffectTiming.Laxity
            ? new LaxityClock()
            : new ProTrackerClock();
        clockTick = 0;
        sampleRemainder = 0;
        order = 0;
        row = 0;
        currentRow = this.song.Patterns[this.song.Orders[order]].Row[row];
        tick = 0;
        patternDelay = 0; // Effect EEx

        // Příkazy zadané pro předchozí skladbu už neplatí.
        pendingCommands.Clear();

        // Snímky a pozice ve výstupu patří předchozí skladbě. Nejdřív nové pole, pak počet: UI, které čte souběžně,
        // tak dostane buď prázdnou historii, nebo starou celou.
        snapshots = new PlaybackSnapshot?[SnapshotHistoryLength];
        Volatile.Write(ref snapshotsCount, 0);
        Volatile.Write(ref outputFrames, 0);
        framesAtPlayStart = 0;
        songTime = 0;
        hasEnded = false;
        positionJumped = false;
        playedRows = Array.Empty<PlayedRow>();
        hasPlayedRow = false;
        firstVisitTimes = new double[this.song.Length * this.song.RowsPerPattern];
        Array.Fill(firstVisitTimes, double.NaN);
        firstVisitClockTicks = new long[firstVisitTimes.Length];
        firstVisitSpeeds = new int[firstVisitTimes.Length];
        firstVisitTempos = new int[firstVisitTimes.Length];
        channelSamples = channelSamplesEnabled
            ? CreateChannelSamples()
            : null;

        if (analysisOnly is false)
        {
            AnalyzeSong();
        }

        // If we're playying in surround then clear the delay buffers
        if (this.channelsKind == ChannelsVariation.Surround)
        {
            bufferOfLeftChannel = new int[surroundSoundDelay];
            bufferOfRightChannel = new int[surroundSoundDelay];
            for (var i = 0; i < surroundSoundDelay; i++)
            {
                bufferOfLeftChannel[i] = 0;
                bufferOfRightChannel[i] = 0;
            }
        }
    }

    /// <inheritdoc />
    public void WriteWaveData(Stream waveOut, int milliseconds)
    {
        var bufferBytesPerPosition = (WaveFormat.BitsPerSample == 8 ? 1 : 2) * WaveFormat.Channels;
        // Počet snímků = frekvence * ms / 1000; v long, protože už 44 100 * 120 000 se do int nevejde.
        var totalBytesNeeded = (long) WaveFormat.SampleRate * milliseconds / 1000 * bufferBytesPerPosition;

        var bufferLength = WaveFormat.SampleRate / 8; // Buffer size for 1/8 second of audio
        var doubleBufferLength = bufferLength * WaveFormat.Channels;
        var pool = ArrayPool<byte>.Shared;
        var buffer = pool.Rent(doubleBufferLength); // 2 bytes per sample
        try
        {
            // Blok zarovnaný na celé snímky, jinak by Read vrátil méně bajtů, než se čeká.
            var chunkBytes = buffer.Length - buffer.Length % bufferBytesPerPosition;
            var bytesGenerated = 0L;
            while (bytesGenerated < totalBytesNeeded)
            {
                var bytesToGenerate = (int) Math.Min(chunkBytes, totalBytesNeeded - bytesGenerated);
                var bytesRead = Read(buffer, 0, bytesToGenerate);
                waveOut.Write(buffer, 0, bytesRead);
                bytesGenerated += bytesRead;
            }
        }
        finally
        {
            pool.Return(buffer);
        }
    }

    /// <inheritdoc />
    public bool ChannelSamplesEnabled
    {
        get => channelSamplesEnabled;
        set
        {
            channelSamplesEnabled = value;
            if (value is false)
            {
                channelSamples = null;
            }
            else if (channelSamples is null && song is not null)
            {
                channelSamples = CreateChannelSamples();
            }
        }
    }

    /// <inheritdoc />
    public bool CopyChannelSamples(int trackNumber, Span<short> destination)
    {
        ValidTrack(trackNumber);
        var channelSamples = this.channelSamples;
        if (channelSamples is null)
        {
            destination.Clear();
            return false;
        }

        // Okno končí místem, které zvukovka právě přehrává. Buffer pokrývá aspoň 1 s, mixer je napřed o buffer
        // výstupu (300 ms), okno do 0,5 s se tedy nepřekryje se vzorky, které mixer právě zapisuje.
        var samples = channelSamples[trackNumber];
        var mask = samples.Length - 1;
        var endFrame = GetPlayedFrame();
        var startFrame = endFrame - destination.Length;
        for (var i = 0; i < destination.Length; i++)
        {
            var frame = startFrame + i;
            destination[i] = frame < 0
                ? (short) 0
                : samples[frame & mask];
        }

        return true;
    }

    /// <summary>
    ///     Kruhové buffery vzorků kanálů pro aktuální skladbu. Délka je mocnina dvou, nejméně 1 s výstupu.
    /// </summary>
    private short[][] CreateChannelSamples()
    {
        var length = (int) BitOperations.RoundUpToPowerOf2((uint) WaveFormat.SampleRate);
        var channelSamples = new short[song.NumberOfTracks][];
        for (var track = 0; track < channelSamples.Length; track++)
        {
            channelSamples[track] = new short[length];
        }

        return channelSamples;
    }

    /// <summary>
    ///     Vynuluje vzorky kanálu v úseku výstupu (kanál v něm nehraje).
    /// </summary>
    private void ClearChannelSamples(int trackNumber, long startFrame, int count)
    {
        var channelSamples = this.channelSamples;
        if (channelSamples is not null)
        {
            ClearRing(channelSamples[trackNumber], startFrame, count);
        }
    }

    /// <summary>
    ///     Vynuluje úsek kruhového bufferu, i když přetéká přes jeho konec.
    /// </summary>
    private static void ClearRing(short[] ring, long startFrame, int count)
    {
        var start = (int) (startFrame & (ring.Length - 1));
        var firstPart = Math.Min(count, ring.Length - start);
        ring.AsSpan(start, firstPart).Clear();
        ring.AsSpan(0, Math.Min(count - firstPart, ring.Length)).Clear();
    }

    /// <inheritdoc />
    public PlaybackSnapshot? GetPlaybackSnapshot()
    {
        // Pole se lokálně zkopíruje: PrepareToPlay ho může vyměnit.
        var snapshots = this.snapshots;
        var count = Volatile.Read(ref snapshotsCount);
        if (count == 0)
        {
            return null;
        }

        // Nejnovější snímek, který už zvukovka začala hrát. Kdyby hlásila místo starší než celá historie, vrátí se
        // nejstarší uložený.
        var playedFrame = GetPlayedFrame();
        PlaybackSnapshot? oldest = null;
        for (var index = count - 1; index >= Math.Max(0, count - SnapshotHistoryLength); index--)
        {
            var snapshot = Volatile.Read(ref snapshots[index & (SnapshotHistoryLength - 1)]);
            if (snapshot is null)
            {
                continue;
            }

            if (snapshot.OutputFrame <= playedFrame)
            {
                return snapshot;
            }

            oldest = snapshot;
        }

        return oldest;
    }

    /// <summary>
    ///     Pozice ve výstupu (snímky od PrepareToPlay), kterou zvukovka právě přehrává. Bez zvukového výstupu, který
    ///     pozici hlásí, je to místo, kam došel mixer.
    /// </summary>
    private long GetPlayedFrame()
    {
        var renderedFrames = Volatile.Read(ref outputFrames);
        if (wavePlayer is not IWavePosition position)
        {
            return renderedFrames;
        }

        var blockAlign = position.OutputWaveFormat?.BlockAlign ?? WaveFormat.BlockAlign;
        var playedFrames = framesAtPlayStart + position.GetPosition() / blockAlign;
        return Math.Min(playedFrames, renderedFrames);
    }

    /// <summary>
    ///     Přidá řádek do historie přehraných řádků. Historie je neměnné pole posledních nejvýš 64 řádků: nové pole
    ///     vzniká jednou za řádek a snímky na něj jen odkazují, UI ho proto čte bez zámků.
    /// </summary>
    private void RememberPlayedRow(int order, int row)
    {
        var keep = Math.Min(playedRows.Length, PlayedRowsHistoryLength - 1);
        var history = new PlayedRow[keep + 1];
        Array.Copy(playedRows, playedRows.Length - keep, history, 0, keep);
        history[keep] = new PlayedRow(order, row);
        playedRows = history;
    }

    /// <summary>
    ///     Uloží stav právě zpracovaného ticku do historie snímků. Volá se z vlákna zvuku.
    /// </summary>
    private void PublishSnapshot(long outputFrame)
    {
        var channels = new ChannelSnapshot[song.NumberOfTracks];
        for (var track = 0; track < channels.Length; track++)
        {
            var trackData = this.trackData[track];
            channels[track] = new ChannelSnapshot(
                trackData.InstrumentNumber,
                trackData.OutputPeriod,
                trackData.MixVolume,
                song.Channels[track].IsOn,
                trackData.PatternLoopLabel,
                trackData.PatternLoopCount) { BasePeriod = trackData.Period_tuned };
        }

        // order a row jsou po zpracování řádku už pozice, kterou přehrávač zahraje jako další (skoky, smyčky
        // i zpoždění patternu jsou v nich započtené).
        var snapshot = new PlaybackSnapshot(
            outputFrame,
            LastPlayedOrder,
            song.Orders[LastPlayedOrder],
            LastPlayedRow,
            tick,
            speed,
            beatsPerMinute,
            ToTimeSpan(songTime),
            hasEnded,
            channels,
            order,
            row,
            playedRows);

        // Nejdřív snímek, pak počet: UI, které čte souběžně, nikdy nedostane počet bez snímku.
        var index = snapshotsCount;
        Volatile.Write(ref snapshots[index & (SnapshotHistoryLength - 1)], snapshot);
        Volatile.Write(ref snapshotsCount, index + 1);
    }

    /// <summary>
    ///     Sekundy na TimeSpan zaokrouhlené na celých 100 ns. TimeSpan.FromSeconds zlomek ořezává, takže součet ticků
    ///     15,359 999 999 s by ukázal o 100 ns méně.
    /// </summary>
    private static TimeSpan ToTimeSpan(double seconds)
    {
        return TimeSpan.FromTicks((long) Math.Round(seconds * TimeSpan.TicksPerSecond));
    }

    private int Clip(int value, int lowClip, int hiClip)
    {
        return value < lowClip
            ? lowClip
            : value > hiClip
                ? hiClip
                : value;
    }

    private void Write8bitSamplesToBuffer(Span<int> local16BitBuffer, Span<byte> outputWaveBuffer)
    {
        // 8bitový PCM je bez znaménka: horní bajt 16bitového vzorku posunutý o 128 (ticho = 128).
        for (var i = 0; i < local16BitBuffer.Length; i++)
        {
            outputWaveBuffer[i] = (byte) ((local16BitBuffer[i] >> 8) + 128);
        }
    }

    private void Write16bitSamplesToBuffer(Span<int> local16BitBuffer, Span<byte> outputWaveBuffer)
    {
        // I will convert the int samples to 16-bit integers and then to bytes
        for (var i = 0; i < local16BitBuffer.Length; i++)
        {
            var sample = Convert.ToInt16(local16BitBuffer[i]);
            outputWaveBuffer[2 * i] = (byte) (sample & 0xFF);
            outputWaveBuffer[2 * i + 1] = (byte) ((sample >> 8) & 0xFF);
        }
    }

    /// <summary>
    ///     This method converts Amiga frequency (period) to frequency in Hz
    /// </summary>
    internal static float Period2Frequency(float period)
    {
        if (period == 0)
        {
            return 0;
        }

        // Hodiny PAL Amigy 7 093 789,2 Hz; Paula přehrává vzorek rychlostí (hodiny / 2) / perioda, stejně jako
        // referenční ProTracker a Bassoon Tracker.
        return 7093789.2f / (period * 2);
    }
}
