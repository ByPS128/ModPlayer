using ModPlayer.Models;
using NAudio.Wave;

namespace ModPlayer;

public sealed partial class ModPlay
{
    private readonly object outputLock = new();
    private DeviceInput? deviceInput;

    // Každé zařízení čte jen svůj formát. Opožděný požadavek vyřazeného zařízení už neposune skladbu.
    private sealed class DeviceInput(ModPlay player, WaveFormat format) : IWaveProvider
    {
        public WaveFormat WaveFormat => format;

        public int Read(byte[] buffer, int offset, int count)
        {
            lock (player.outputLock)
            {
                return player.deviceInput == this
                    ? player.Mix(buffer, offset, count)
                    : 0;
            }
        }
    }

    /// <inheritdoc />
    public void ChangeOutput(int sampleRate, ChannelsVariation mode)
    {
        GetPreparedSong();
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sampleRate);
        if (Enum.IsDefined(mode) is false)
        {
            throw new ArgumentOutOfRangeException(nameof(mode));
        }

        var format = CreateOutputFormat(sampleRate, WaveFormat.BitsPerSample, mode);
        if (wavePlayer is not null && format.Equals(WaveFormat) is false)
        {
            OpenOutput(format, mode);
            return;
        }

        lock (outputLock)
        {
            ApplyOutput(format, mode);
        }
    }

    private static WaveFormat CreateOutputFormat(int rate, int bits, ChannelsVariation mode)
    {
        return new WaveFormat(rate, bits, mode == ChannelsVariation.Mono ? 1 : 2);
    }

    private void OpenOutput(WaveFormat format, ChannelsVariation mode)
    {
        var previous = wavePlayer;
        var next = wavePlayerFactory();
        var input = new DeviceInput(this, format);
        try
        {
            // Původní výstup zůstává funkční, dokud zvukovka nepotvrdí nový formát.
            next.Init(input);
            lock (outputLock)
            {
                if (isPaused is false)
                {
                    next.Play();
                }

                ApplyOutput(format, mode);
                framesAtPlayStart = outputFrames;
                deviceInput = input;
                wavePlayer = next;
                isCurrentlyPlaying = true;
            }
        }
        catch
        {
            next.Dispose();
            throw;
        }

        previous?.Stop();
        previous?.Dispose();
    }

    private void ApplyOutput(WaveFormat format, ChannelsVariation mode)
    {
        var oldRate = WaveFormat.SampleRate;
        var newRate = format.SampleRate;
        if (oldRate != newRate)
        {
            // Zbytek aktuálního kroku včetně zlomku snímku převádíme na stejnou délku v novém výstupu.
            var remaining = (tickSamplesLeft * (long) ITrackerClock.CyclesPerSecond + sampleRemainder) * (newRate / (double) oldRate);
            var scaled = (long) Math.Round(remaining);
            tickSamplesLeft = (int) (scaled / ITrackerClock.CyclesPerSecond);
            sampleRemainder = scaled % ITrackerClock.CyclesPerSecond;
            var startDelay = DmaStartDelay(newRate);
            foreach (var track in trackData)
            {
                track.DmaStartDelayFrames = startDelay;
                track.PendingDmaFrames = (int) Math.Round(track.PendingDmaFrames * (double) newRate / oldRate);
            }
        }

        if (oldRate != newRate || channelsKind != mode)
        {
            SetMixMode(mode, newRate);
        }

        lock (equalizerSetupLock)
        {
            WaveFormat = format;
            if (oldRate != newRate)
            {
                equalizer?.PrepareForSong(newRate);
            }
        }

        if (oldRate != newRate && channelSamplesEnabled)
        {
            channelSamples = CreateChannelSamples();
        }
    }

    private void SetMixMode(ChannelsVariation mode, int sampleRate)
    {
        channelsKind = mode;
        if (mode == ChannelsVariation.Surround)
        {
            var delay = Math.Max(1, sampleRate / 44);
            bufferOfLeftChannel = new int[delay];
            bufferOfRightChannel = new int[delay];
            surroundDelayIndex = 0;
        }
    }

    // Rutina Kefrens po vypnutí DMA čeká 0x137 cyklů CIA před spuštěním dalšího vzorku.
    private int DmaStartDelay(int sampleRate)
    {
        return song.Timing == EffectTiming.Laxity
            ? (int) Math.Round(0x137 * (double) sampleRate / ITrackerClock.CyclesPerSecond)
            : 0;
    }
}
