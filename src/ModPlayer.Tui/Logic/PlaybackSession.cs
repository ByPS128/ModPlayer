using ModPlayer.Models;

namespace ModPlayer.Tui.Logic;

/// <summary>
///     Relace přehrávání: seznam skladeb (soubory složky), hraná skladba, ovládání přehrávače a přechod na další
///     skladbu po konci. Volá se jen z vlákna UI; stav přehrávání pro kreslení dává přehrávač sám
///     (<see cref="IModPlayer.GetPlaybackSnapshot" />).
/// </summary>
internal sealed class PlaybackSession
{
    public const int DefaultSampleRate = 44100;
    private const int LowSampleRate = 22050;
    public const int BitsPerSample = 16;
    public const int DefaultMasterVolume = 32;
    public const int DefaultStereoPan = 50;
    public const int VolumeStep = 4;
    public const int StereoPanStep = 10;
    public const int EqualizerBands = 5;
    public const float EqualizerGainStep = 1f;
    public const float EqualizerMaxGain = 24f;

    private readonly IModPlayer player;
    private readonly Func<string, Song> loadSong;
    private IReadOnlyList<string> playlist = Array.Empty<string>();
    private int masterVolume = DefaultMasterVolume;
    private int stereoPan = DefaultStereoPan;

    public PlaybackSession(IModPlayer player, Func<string, Song> loadSong)
    {
        this.player = player;
        this.loadSong = loadSong;
    }

    public IModPlayer Player => player;

    public int SampleRate { get; private set; } = DefaultSampleRate;

    public ChannelsVariation OutputMode { get; private set; } = ChannelsVariation.StereoPan;

    /// <summary>
    ///     Skladby, mezi kterými se přepíná (N, P) a pokračuje po konci skladby.
    /// </summary>
    public IReadOnlyList<string> Playlist => playlist;

    /// <summary>
    ///     Index hrané skladby v <see cref="Playlist" />, -1 když nic nehraje.
    /// </summary>
    public int CurrentIndex { get; private set; } = -1;

    public string? CurrentFile => CurrentIndex >= 0
        ? playlist[CurrentIndex]
        : null;

    public ProTrackerExport? Export { get; private set; }

    public Song? CurrentSong { get; private set; }

    /// <summary>
    ///     Poslední hlášení pro stavový řádek (skladbu nešlo načíst), null když není co hlásit.
    /// </summary>
    public string? StatusMessage { get; private set; }

    /// <summary>
    ///     Vybrané pásmo ekvalizéru pro ovládání šipkami.
    /// </summary>
    public int SelectedEqualizerBand { get; private set; }

    /// <summary>
    ///     Začne hrát skladbu ze seznamu. Skladbu, kterou nejde načíst, přeskočí a zkusí další; když nejde načíst
    ///     žádná, přehrávání zastaví a vrátí false.
    /// </summary>
    public bool Play(IReadOnlyList<string> playlist, int index)
    {
        this.playlist = playlist;
        return PlayFrom(index, +1);
    }

    /// <summary>
    ///     Další skladba seznamu; za poslední pokračuje první.
    /// </summary>
    public bool NextSong()
    {
        return playlist.Count > 0 && PlayFrom(CurrentIndex + 1, +1);
    }

    /// <summary>
    ///     Předchozí skladba seznamu; před první pokračuje poslední.
    /// </summary>
    public bool PreviousSong()
    {
        return playlist.Count > 0 && PlayFrom(CurrentIndex - 1, -1);
    }

    /// <summary>
    ///     Volá se pravidelně z časovače UI. Když zvukovka dohrála konec skladby (bez opakování), spustí další.
    /// </summary>
    public void Update()
    {
        if (CurrentSong is null || player.IsPlaying is false || player.IsPaused)
        {
            return;
        }

        if (player.GetPlaybackSnapshot() is { HasEnded: true })
        {
            NextSong();
        }
    }

    public void TogglePause()
    {
        if (player.IsPaused)
        {
            player.Resume();
        }
        else
        {
            player.Pause();
        }
    }

    public void NextOrder()
    {
        var order = CurrentOrder();
        if (CurrentSong is not null && order + 1 < CurrentSong.Length)
        {
            player.JumpToOrder(order + 1);
        }
    }

    /// <summary>
    ///     Předchozí order; na prvním skočí na jeho začátek.
    /// </summary>
    public void PreviousOrder()
    {
        if (CurrentSong is not null)
        {
            player.JumpToOrder(Math.Max(0, CurrentOrder() - 1));
        }
    }

    public void ToggleChannel(int trackNumber)
    {
        if (CurrentSong is not null && trackNumber >= 0 && trackNumber < CurrentSong.NumberOfTracks)
        {
            player.TurnOnOffChannel(trackNumber, player.IsChannelOn(trackNumber) is false);
        }
    }

    public void TurnOnAllChannels()
    {
        if (CurrentSong is not null)
        {
            player.TurnOnOffAllChannels(true);
        }
    }

    public void ChangeMasterVolume(int delta)
    {
        masterVolume = Math.Clamp(masterVolume + delta, SongConstants.VolumeMin, SongConstants.VolumeMax);
        if (CurrentSong is not null)
        {
            player.SetMasterVolume(masterVolume);
        }
    }

    public void ChangeStereoPan(int delta)
    {
        if (OutputMode != ChannelsVariation.StereoPan)
        {
            return;
        }

        stereoPan = Math.Clamp(stereoPan + delta, 0, 100);
        if (CurrentSong is not null)
        {
            player.SetStereoPan(stereoPan);
        }
    }

    public void ToggleResampling()
    {
        player.ResamplingEnabled = player.ResamplingEnabled is false;
    }

    public void CycleOutputMode()
    {
        var next = OutputMode switch
        {
            ChannelsVariation.Mono => ChannelsVariation.Stereo,
            ChannelsVariation.Stereo => ChannelsVariation.StereoPan,
            ChannelsVariation.StereoPan => ChannelsVariation.Surround,
            ChannelsVariation.Surround => ChannelsVariation.Mono,
            _ => throw new InvalidOperationException("Unknown output mode.")
        };
        ChangeOutput(SampleRate, next);
    }

    public void ToggleSampleRate()
    {
        ChangeOutput(SampleRate == DefaultSampleRate ? LowSampleRate : DefaultSampleRate, OutputMode);
    }

    private void ChangeOutput(int rate, ChannelsVariation mode)
    {
        if (CurrentSong is not null)
        {
            try
            {
                player.ChangeOutput(rate, mode);
            }
            catch (Exception exception)
            {
                StatusMessage = $"Cannot change audio output: {exception.Message}";
                return;
            }
        }

        SampleRate = rate;
        OutputMode = mode;
        StatusMessage = null;
    }

    public void ToggleRepeat()
    {
        player.RepeatSong = player.RepeatSong is false;
    }

    public void ToggleEqualizer()
    {
        player.EqualizerEnabled = player.EqualizerEnabled is false;
    }

    public void SelectEqualizerBand(int delta)
    {
        if (player.EqualizerBandsCount > 0)
        {
            SelectedEqualizerBand = Math.Clamp(SelectedEqualizerBand + delta, 0, player.EqualizerBandsCount - 1);
        }
    }

    public void ChangeEqualizerGain(float delta)
    {
        if (player.EqualizerBandsCount == 0)
        {
            return;
        }

        var gain = Math.Clamp(
            player.GetEqualizerGain(SelectedEqualizerBand) + delta,
            -EqualizerMaxGain,
            EqualizerMaxGain);
        player.SetEqualizerGain(SelectedEqualizerBand, gain);
    }

    public void ResetEqualizerGain()
    {
        if (player.EqualizerBandsCount > 0)
        {
            player.SetEqualizerGain(SelectedEqualizerBand, 0f);
        }
    }

    public void Stop()
    {
        player.Stop();
        CurrentIndex = -1;
        CurrentSong = null;
        Export = null;
    }

    private int CurrentOrder()
    {
        return player.GetPlaybackSnapshot()?.Order ?? 0;
    }

    /// <summary>
    ///     Spustí první skladbu, kterou jde načíst, od zadaného indexu daným směrem (seznam je kruhový).
    /// </summary>
    private bool PlayFrom(int index, int direction)
    {
        // Hlášení platí pro tento pokus: když se nějaký soubor přeskočí, zůstane vidět i po spuštění dalšího.
        StatusMessage = null;
        for (var attempt = 0; attempt < playlist.Count; attempt++)
        {
            var candidate = ((index + attempt * direction) % playlist.Count + playlist.Count) % playlist.Count;
            if (TryStart(candidate))
            {
                return true;
            }
        }

        Stop();
        return false;
    }

    private bool TryStart(int index)
    {
        Song song;
        try
        {
            song = loadSong(playlist[index]);
        }
        catch (Exception exception)
        {
            // Hranice UI: soubor, který není skladba nebo je poškozený, nesmí aplikaci shodit. Loadery hlásí
            // nepodporovaný formát i poškozená data různými výjimkami (NotSupportedException, ArgumentOutOfRange…).
            StatusMessage = $"Cannot play {Path.GetFileName(playlist[index])}: {exception.Message}";
            return false;
        }

        player.Stop();
        Export = song.SourceFormat == SongLoaders.UnicLoader.FormatName
            ? new ProTrackerExport(song)
            : null;
        player.PrepareToPlay(song, SampleRate, BitsPerSample, OutputMode, masterVolume);
        player.SetStereoPan(stereoPan);
        if (player.EqualizerBandsCount == 0)
        {
            // Ekvalizér se zakládá až po první přípravě (potřebuje vzorkovací frekvenci výstupu) a zůstává vypnutý.
            player.SetEqualizer(EqualizerBands);
            player.EqualizerEnabled = false;
        }

        player.Play();
        CurrentIndex = index;
        CurrentSong = song;
        return true;
    }
}
