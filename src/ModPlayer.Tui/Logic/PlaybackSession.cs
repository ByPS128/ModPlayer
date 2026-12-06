using ModPlayer.Models;

namespace ModPlayer.Tui.Logic;

/// <summary>
///     Relace přehrávání: seznam skladeb (soubory složky), hraná skladba, ovládání přehrávače a přechod na další
///     skladbu po konci. Volá se jen z vlákna UI; stav přehrávání pro kreslení dává přehrávač sám
///     (<see cref="IModPlayer.GetPlaybackSnapshot" />).
/// </summary>
internal sealed class PlaybackSession
{
    public const int SampleRate = 44100;
    public const int BitsPerSample = 16;
    public const int DefaultMasterVolume = 32;
    public const int DefaultStereoPan = 50;
    public const int VolumeStep = 4;
    public const int StereoPanStep = 10;
    public const int EqualizerBands = 5;
    public const float EqualizerGainStep = 1f;
    public const float EqualizerMaxGain = 24f;

    private readonly IModPlayer _player;
    private readonly Func<string, Song> _loadSong;
    private IReadOnlyList<string> _playlist = Array.Empty<string>();
    private int _masterVolume = DefaultMasterVolume;
    private int _stereoPan = DefaultStereoPan;

    public PlaybackSession(IModPlayer player, Func<string, Song> loadSong)
    {
        _player = player;
        _loadSong = loadSong;
    }

    public IModPlayer Player => _player;

    /// <summary>
    ///     Skladby, mezi kterými se přepíná (N, P) a pokračuje po konci skladby.
    /// </summary>
    public IReadOnlyList<string> Playlist => _playlist;

    /// <summary>
    ///     Index hrané skladby v <see cref="Playlist" />, -1 když nic nehraje.
    /// </summary>
    public int CurrentIndex { get; private set; } = -1;

    public string? CurrentFile => CurrentIndex >= 0 ? _playlist[CurrentIndex] : null;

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
        _playlist = playlist;
        return PlayFrom(index, +1);
    }

    /// <summary>
    ///     Další skladba seznamu; za poslední pokračuje první.
    /// </summary>
    public bool NextSong()
    {
        return _playlist.Count > 0 && PlayFrom(CurrentIndex + 1, +1);
    }

    /// <summary>
    ///     Předchozí skladba seznamu; před první pokračuje poslední.
    /// </summary>
    public bool PreviousSong()
    {
        return _playlist.Count > 0 && PlayFrom(CurrentIndex - 1, -1);
    }

    /// <summary>
    ///     Volá se pravidelně z časovače UI. Když zvukovka dohrála konec skladby (bez opakování), spustí další.
    /// </summary>
    public void Update()
    {
        if (CurrentSong is null || _player.IsPlaying is false || _player.IsPaused)
        {
            return;
        }

        if (_player.GetPlaybackSnapshot() is { HasEnded: true })
        {
            NextSong();
        }
    }

    public void TogglePause()
    {
        if (_player.IsPaused)
        {
            _player.Resume();
        }
        else
        {
            _player.Pause();
        }
    }

    public void NextOrder()
    {
        var order = CurrentOrder();
        if (CurrentSong is not null && order + 1 < CurrentSong.Length)
        {
            _player.JumpToOrder(order + 1);
        }
    }

    /// <summary>
    ///     Předchozí order; na prvním skočí na jeho začátek.
    /// </summary>
    public void PreviousOrder()
    {
        if (CurrentSong is not null)
        {
            _player.JumpToOrder(Math.Max(0, CurrentOrder() - 1));
        }
    }

    public void ToggleChannel(int trackNumber)
    {
        if (CurrentSong is not null && trackNumber >= 0 && trackNumber < CurrentSong.NumberOfTracks)
        {
            _player.TurnOnOffChannel(trackNumber, _player.IsChannelOn(trackNumber) is false);
        }
    }

    public void TurnOnAllChannels()
    {
        if (CurrentSong is not null)
        {
            _player.TurnOnOffAllChannels(true);
        }
    }

    public void ChangeMasterVolume(int delta)
    {
        _masterVolume = Math.Clamp(_masterVolume + delta, SongConstants.VolumeMin, SongConstants.VolumeMax);
        if (CurrentSong is not null)
        {
            _player.SetMasterVolume(_masterVolume);
        }
    }

    public void ChangeStereoPan(int delta)
    {
        _stereoPan = Math.Clamp(_stereoPan + delta, 0, 100);
        if (CurrentSong is not null)
        {
            _player.SetStereoPan(_stereoPan);
        }
    }

    public void ToggleResampling()
    {
        _player.ResamplingEnabled = _player.ResamplingEnabled is false;
    }

    public void ToggleRepeat()
    {
        _player.RepeatSong = _player.RepeatSong is false;
    }

    public void ToggleEqualizer()
    {
        _player.EqualizerEnabled = _player.EqualizerEnabled is false;
    }

    public void SelectEqualizerBand(int delta)
    {
        if (_player.EqualizerBandsCount > 0)
        {
            SelectedEqualizerBand = Math.Clamp(SelectedEqualizerBand + delta, 0, _player.EqualizerBandsCount - 1);
        }
    }

    public void ChangeEqualizerGain(float delta)
    {
        if (_player.EqualizerBandsCount == 0)
        {
            return;
        }

        var gain = Math.Clamp(_player.GetEqualizerGain(SelectedEqualizerBand) + delta, -EqualizerMaxGain, EqualizerMaxGain);
        _player.SetEqualizerGain(SelectedEqualizerBand, gain);
    }

    public void ResetEqualizerGain()
    {
        if (_player.EqualizerBandsCount > 0)
        {
            _player.SetEqualizerGain(SelectedEqualizerBand, 0f);
        }
    }

    public void Stop()
    {
        _player.Stop();
        CurrentIndex = -1;
        CurrentSong = null;
    }

    private int CurrentOrder()
    {
        return _player.GetPlaybackSnapshot()?.Order ?? 0;
    }

    /// <summary>
    ///     Spustí první skladbu, kterou jde načíst, od zadaného indexu daným směrem (seznam je kruhový).
    /// </summary>
    private bool PlayFrom(int index, int direction)
    {
        // Hlášení platí pro tento pokus: když se nějaký soubor přeskočí, zůstane vidět i po spuštění dalšího.
        StatusMessage = null;
        for (var attempt = 0; attempt < _playlist.Count; attempt++)
        {
            var candidate = ((index + attempt * direction) % _playlist.Count + _playlist.Count) % _playlist.Count;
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
            song = _loadSong(_playlist[index]);
        }
        catch (Exception exception)
        {
            // Hranice UI: soubor, který není skladba nebo je poškozený, nesmí aplikaci shodit. Loadery hlásí
            // nepodporovaný formát i poškozená data různými výjimkami (NotSupportedException, ArgumentOutOfRange…).
            StatusMessage = $"Cannot play {Path.GetFileName(_playlist[index])}: {exception.Message}";
            return false;
        }

        _player.Stop();
        _player.PrepareToPlay(song, SampleRate, BitsPerSample, ChannelsVariation.StereoPan, _masterVolume);
        _player.SetStereoPan(_stereoPan);
        if (_player.EqualizerBandsCount == 0)
        {
            // Ekvalizér se zakládá až po první přípravě (potřebuje vzorkovací frekvenci výstupu) a zůstává vypnutý.
            _player.SetEqualizer(EqualizerBands);
            _player.EqualizerEnabled = false;
        }

        _player.Play();
        CurrentIndex = index;
        CurrentSong = song;
        return true;
    }
}
