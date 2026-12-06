using System.Buffers;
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
        });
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
        _speed = 6;
        _beatsPerMinute = 125;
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
    ///     Uloží stav právě zpracovaného ticku do historie snímků. Volá se z vlákna zvuku.
    /// </summary>
    private void PublishSnapshot(long outputFrame)
    {
        var channels = new ChannelSnapshot[_song.NumberOfTracks];
        for (var track = 0; track < channels.Length; track++)
        {
            var trackData = _trackData[track];
            channels[track] = new ChannelSnapshot(trackData.InstrumentNumber, trackData.Period_tuned, trackData.MixVolume, _song.Channels[track].IsOn);
        }

        var snapshot = new PlaybackSnapshot(
            outputFrame,
            LastPlayedOrder,
            _song.Orders[LastPlayedOrder],
            LastPlayedRow,
            _tick,
            _speed,
            _beatsPerMinute,
            TimeSpan.FromSeconds(_songTime),
            _hasEnded,
            channels);

        // Nejdřív snímek, pak počet: UI, které čte souběžně, nikdy nedostane počet bez snímku.
        var index = _snapshotsCount;
        Volatile.Write(ref _snapshots[index & (SnapshotHistoryLength - 1)], snapshot);
        Volatile.Write(ref _snapshotsCount, index + 1);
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
