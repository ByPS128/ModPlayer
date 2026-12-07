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
        if (newOrderNumber < 0 || newOrderNumber >= _song.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(newOrderNumber), newOrderNumber, $"The order has to be from 0 to {_song.Length - 1}.");
        }

        // Pozici čte a mění vlákno zvuku, skok proto provede ono samo na hranici ticku (ApplyPendingCommands).
        _pendingCommands.Enqueue(() =>
        {
            _order = newOrderNumber;
            _row = 0;
            _tick = 0;
            _patternDelay = 0;

            // Skok rozjede i skladbu, která už skončila, a sám konec průchodu neznamená.
            _hasEnded = false;
            _positionJumped = false;

            // Čas skladby je čas začátku cílového orderu, pokud ho průchod nanečisto zná.
            var position = newOrderNumber * _song.RowsPerPattern;
            if (_timeline is not null && double.IsNaN(_timeline[position]) is false)
            {
                _songTime = _timeline[position];
            }

            // Speed a tempo, se kterými cílový order začíná při normálním přehrávání; jinak by se hrálo tempem místa,
            // odkud se skákalo (teenagdi.mod mění speed mezi ordery 5 a 9).
            (_speed, _beatsPerMinute) = SpeedAndTempoAtOrderStart(newOrderNumber);
        });
    }

    /// <summary>
    ///     Speed a tempo na začátku orderu. Z průchodu nanečisto, tedy stav, se kterým order začne při normálním
    ///     přehrávání. Order, kam průchod nedošel (přeskočí ho skok), dostane výchozí hodnoty změněné příkazy Fxx
    ///     orderů před ním v pořadí (skoky se tu nesledují).
    /// </summary>
    private (int Speed, int Tempo) SpeedAndTempoAtOrderStart(int order)
    {
        var position = order * _song.RowsPerPattern;
        if (_timeline is not null && _timelineSpeeds is not null && _timelineTempos is not null && double.IsNaN(_timeline[position]) is false)
        {
            return (_timelineSpeeds[position], _timelineTempos[position]);
        }

        var speed = DefaultSpeed;
        var tempo = DefaultTempo;
        for (var previousOrder = 0; previousOrder < order; previousOrder++)
        {
            foreach (var row in _song.Patterns[_song.Orders[previousOrder]].Row)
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
        _timeline = null;
        _timelineSpeeds = null;
        _timelineTempos = null;
        SongDuration = null;
        try
        {
            var analyzer = new ModPlay(analysisOnly: true) { RepeatSong = false };
            analyzer.PrepareToPlay(CopyForAnalysis(_song), WaveFormat.SampleRate, WaveFormat.BitsPerSample, _channelsKind, SongConstants.VolumeMax);
            while (analyzer._hasEnded is false && analyzer._songTime < MaxAnalyzedSeconds)
            {
                analyzer.ProcessTick(0);
            }

            _timeline = analyzer._firstVisitTimes;
            _timelineSpeeds = analyzer._firstVisitSpeeds;
            _timelineTempos = analyzer._firstVisitTempos;
            SongDuration = analyzer._hasEnded ? ToTimeSpan(analyzer._songTime) : null;
        }
        catch (Exception)
        {
            // Délka je jen informace pro UI. Chyba průchodu nanečisto nesmí znemožnit přehrávání; stejná chyba by se
            // při přehrávání projevila až na svém místě ve skladbě. Skok na order pak speed a tempo dopočítá z Fxx.
            _timeline = null;
            _timelineSpeeds = null;
            _timelineTempos = null;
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
        while (_pendingCommands.TryDequeue(out var command))
        {
            command();
        }
    }

    /// <inheritdoc />
    public void TurnOnOffAllChannels(bool setOn)
    {
        for (var trackNumber = 0; trackNumber < _song.NumberOfTracks; trackNumber++)
        {
            _song.TurnOnOffChannel(trackNumber, setOn);
        }
    }

    /// <inheritdoc />
    public void SetStereoPan(int newStereoPanValue)
    {
        _stereoPanValue = Math.Clamp(newStereoPanValue, 0, 100);
    }

    public void SetEqualizer(int numberOfBands)
    {
        if (numberOfBands <= 0)
        {
            NumberOfBands = 0;
            Equalizer = null;

            return;
        }

        NumberOfBands = numberOfBands;
        Equalizer = new Equalizer(WaveFormat.SampleRate, numberOfBands);
    }
    
    /// <inheritdoc />
    public void PrepareToPlay(Song song, int playbackFrequencyInHz, int bitsPerSample, ChannelsVariation channelsKind, int volumeLevel)
    {
        _song = song;
        _channelsKind = channelsKind;
        var numberOfChannels = channelsKind == ChannelsVariation.Mono ? 1 : 2;

        // Set up the kind of waveform data we want
        WaveFormat = WaveFormat.CreateCustomFormat(
            WaveFormatEncoding.Pcm,
            playbackFrequencyInHz,
            numberOfChannels,
            numberOfChannels * playbackFrequencyInHz * bitsPerSample / 8,
            numberOfChannels * bitsPerSample / 8,
            bitsPerSample);

        _surroundSoundDelay = playbackFrequencyInHz / 44;

        SetMasterVolume(volumeLevel);
        TurnOnOffAllChannels(true);

        // Reset all track data
        _trackData = new TrackData[_song.NumberOfTracks];
        for (var track = 0; track < _song.NumberOfTracks; track++)
        {
            _trackData[track] = new TrackData();
        }

        // Get ready to play
        _speed = DefaultSpeed;
        _beatsPerMinute = DefaultTempo;
        _tickSamplesLeft = 0;
        _tickSamplesFraction = 0;
        _order = 0;
        _row = 0;
        _currentRow = _song.Patterns[_song.Orders[_order]].Row[_row];
        _tick = 0;
        _patternDelay = 0; // Effect EEx

        // Příkazy zadané pro předchozí skladbu už neplatí.
        _pendingCommands.Clear();

        // Snímky a pozice ve výstupu patří předchozí skladbě. Nejdřív nové pole, pak počet: UI, které čte souběžně,
        // tak dostane buď prázdnou historii, nebo starou celou.
        _snapshots = new PlaybackSnapshot?[SnapshotHistoryLength];
        Volatile.Write(ref _snapshotsCount, 0);
        Volatile.Write(ref _outputFrames, 0);
        _framesAtPlayStart = 0;
        _songTime = 0;
        _hasEnded = false;
        _positionJumped = false;
        _playedRows = Array.Empty<PlayedRow>();
        _hasPlayedRow = false;
        _firstVisitTimes = new double[_song.Length * _song.RowsPerPattern];
        Array.Fill(_firstVisitTimes, double.NaN);
        _firstVisitSpeeds = new int[_firstVisitTimes.Length];
        _firstVisitTempos = new int[_firstVisitTimes.Length];
        _channelSamples = _channelSamplesEnabled ? CreateChannelSamples() : null;

        if (_analysisOnly is false)
        {
            AnalyzeSong();
        }

        // If we're playying in surround then clear the delay buffers
        if (_channelsKind == ChannelsVariation.Surround)
        {
            _bufferOfLeftChannel = new int[_surroundSoundDelay];
            _bufferOfRightChannel = new int[_surroundSoundDelay];
            for (var i = 0; i < _surroundSoundDelay; i++)
            {
                _bufferOfLeftChannel[i] = 0;
                _bufferOfRightChannel[i] = 0;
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
        get => _channelSamplesEnabled;
        set
        {
            _channelSamplesEnabled = value;
            if (value is false)
            {
                _channelSamples = null;
            }
            else if (_channelSamples is null && _song is not null)
            {
                _channelSamples = CreateChannelSamples();
            }
        }
    }

    /// <inheritdoc />
    public bool CopyChannelSamples(int trackNumber, Span<short> destination)
    {
        ValidTrack(trackNumber);
        var channelSamples = _channelSamples;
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
            destination[i] = frame < 0 ? (short) 0 : samples[frame & mask];
        }

        return true;
    }

    /// <summary>
    ///     Kruhové buffery vzorků kanálů pro aktuální skladbu. Délka je mocnina dvou, nejméně 1 s výstupu.
    /// </summary>
    private short[][] CreateChannelSamples()
    {
        var length = (int) BitOperations.RoundUpToPowerOf2((uint) WaveFormat.SampleRate);
        var channelSamples = new short[_song.NumberOfTracks][];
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
        var channelSamples = _channelSamples;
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
        var snapshots = _snapshots;
        var count = Volatile.Read(ref _snapshotsCount);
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
        var renderedFrames = Volatile.Read(ref _outputFrames);
        if (_wavePlayer is not IWavePosition position)
        {
            return renderedFrames;
        }

        var blockAlign = position.OutputWaveFormat?.BlockAlign ?? WaveFormat.BlockAlign;
        var playedFrames = _framesAtPlayStart + position.GetPosition() / blockAlign;
        return Math.Min(playedFrames, renderedFrames);
    }

    /// <summary>
    ///     Přidá řádek do historie přehraných řádků. Historie je neměnné pole posledních nejvýš 64 řádků: nové pole
    ///     vzniká jednou za řádek a snímky na něj jen odkazují, UI ho proto čte bez zámků.
    /// </summary>
    private void RememberPlayedRow(int order, int row)
    {
        var keep = Math.Min(_playedRows.Length, PlayedRowsHistoryLength - 1);
        var history = new PlayedRow[keep + 1];
        Array.Copy(_playedRows, _playedRows.Length - keep, history, 0, keep);
        history[keep] = new PlayedRow(order, row);
        _playedRows = history;
    }

    /// <summary>
    ///     Uloží stav právě zpracovaného ticku do historie snímků. Volá se z vlákna zvuku.
    /// </summary>
    private void PublishSnapshot(long outputFrame)
    {
        var channels = new ChannelSnapshot[_song.NumberOfTracks];
        for (var track = 0; track < channels.Length; track++)
        {
            var trackData = _trackData[track];
            channels[track] = new ChannelSnapshot(
                trackData.InstrumentNumber,
                trackData.Period_tuned,
                trackData.MixVolume,
                _song.Channels[track].IsOn,
                trackData.PatternLoopLabel,
                trackData.PatternLoopCount);
        }

        // _order a _row jsou po zpracování řádku už pozice, kterou přehrávač zahraje jako další (skoky, smyčky
        // i zpoždění patternu jsou v nich započtené).
        var snapshot = new PlaybackSnapshot(
            outputFrame,
            LastPlayedOrder,
            _song.Orders[LastPlayedOrder],
            LastPlayedRow,
            _tick,
            _speed,
            _beatsPerMinute,
            ToTimeSpan(_songTime),
            _hasEnded,
            channels,
            _order,
            _row,
            _playedRows);

        // Nejdřív snímek, pak počet: UI, které čte souběžně, nikdy nedostane počet bez snímku.
        var index = _snapshotsCount;
        Volatile.Write(ref _snapshots[index & (SnapshotHistoryLength - 1)], snapshot);
        Volatile.Write(ref _snapshotsCount, index + 1);
    }

    /// <summary>
    ///     Sekundy na TimeSpan zaokrouhlené na celých 100 ns. TimeSpan.FromSeconds zlomek ořezává, takže součet ticků
    ///     15,359 999 999 s by ukázal o 100 ns méně.
    /// </summary>
    private static TimeSpan ToTimeSpan(double seconds)
    {
        return TimeSpan.FromTicks((long) Math.Round(seconds * TimeSpan.TicksPerSecond));
    }

    /// <summary>
    ///     Délka dalšího ticku v sekundách: 2,5 / BPM (časování ProTrackeru přes časovač CIA).
    /// </summary>
    private double TickSeconds()
    {
        return 2.5 / _beatsPerMinute;
    }

    /// <summary>
    ///     Počet vzorků dalšího ticku. Tick trvá 2,5 / BPM sekundy (časování ProTrackeru přes časovač CIA), při BPM 125
    ///     a 44 100 Hz přesně 882 vzorků. Obecně to celé číslo není, zlomek se proto přenáší do dalšího ticku, aby
    ///     skladba tempem neujížděla.
    /// </summary>
    private int NextTickSamples()
    {
        _tickSamplesFraction += WaveFormat.SampleRate * 5.0 / (_beatsPerMinute * 2);
        var samples = (int) _tickSamplesFraction;
        _tickSamplesFraction -= samples;
        return samples;
    }

    private int Clip(int value, int lowClip, int hiClip)
    {
        return value < lowClip ? lowClip : value > hiClip ? hiClip : value;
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
