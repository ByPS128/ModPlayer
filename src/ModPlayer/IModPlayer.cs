using ModPlayer.Models;
using NAudio.Wave;

namespace ModPlayer;

public interface IModPlayer
{
    bool ResamplingEnabled { get; set; }

    WaveFormat WaveFormat { get; }

    void Play();

    /// <summary>
    ///     Změní frekvenci a režim výstupu od aktuální pozice mixéru. Zachová pauzu, stav kanálů a nastavení efektů.
    /// </summary>
    void ChangeOutput(int sampleRate, ChannelsVariation mode);

    void Stop();

    /// <summary>
    ///     Opakovat skladbu dokola (výchozí). Bez opakování přehrávač na konci jednoho průchodu ohlásí konec
    ///     (<see cref="PlaybackSnapshot.HasEnded" />) a vydává ticho, dokud se nezavolá <see cref="JumpToOrder" />.
    /// </summary>
    bool RepeatSong { get; set; }

    /// <summary>
    ///     Délka jednoho průchodu skladbou, spočítaná v <see cref="PrepareToPlay" /> přehráním nanečisto. Průchod končí
    ///     skokem (Bxx, Dxx, konec seznamu orderů) na už hranou pozici, smyčky E6x se počítají do délky. Null, když
    ///     skladba do dvou hodin neskončí nebo se průchod nepovede.
    /// </summary>
    TimeSpan? SongDuration { get; }

    /// <summary>
    ///     Pozastaví přehrávání; <see cref="Resume" /> nebo <see cref="Play" /> pokračuje tam, kde se přestalo. Bez
    ///     přehrávání nedělá nic.
    /// </summary>
    void Pause();

    /// <summary>
    ///     Pokračuje v pozastaveném přehrávání.
    /// </summary>
    void Resume();

    /// <summary>
    ///     Přehrávání je pozastavené.
    /// </summary>
    bool IsPaused { get; }

    /// <summary>
    ///     Nastaví oddělení kanálů pro režim <see cref="ChannelsVariation.StereoPan" />: 100 je plné stereo s pevným
    ///     rozložením kanálů Amigy (stopy 1 a 4 vlevo, 2 a 3 vpravo), 0 je mono. Mezi nimi se do každého kanálu
    ///     přimíchá (100 - hodnota) / 200 protějšího kanálu. Hodnota mimo rozsah se omezí na 0 až 100.
    /// </summary>
    /// <param name="newStereoPanValue">Oddělení kanálů 0 až 100.</param>
    void SetStereoPan(int newStereoPanValue);

    /// <summary>
    ///     Přeskočí na začátek (řádek 0) zadané pozice v pořadí patternů. Skok se provede na konci právě hraného ticku.
    /// </summary>
    /// <param name="newOrderNumber">Pozice od 0 do délky skladby - 1, jinak <see cref="ArgumentOutOfRangeException" />.</param>
    void JumpToOrder(int newOrderNumber);

    /// <summary>
    ///     Sets the master volume for the mod being played. The value should be from 0 (silence) to 64 (max volume).
    /// </summary>
    /// <param name="volume"></param>
    void SetMasterVolume(int volume);

    void PrepareToPlay(
        Song song,
        int playbackFrequencyInHz,
        int bitsPerSample,
        ChannelsVariation channelsKind,
        int volumeLevel);

    void WriteWaveData(Stream waveOut, int milliseconds);

    /// <summary>
    ///     Přehrávání běží (případně pozastavené), od <see cref="Play" /> do <see cref="Stop" />.
    /// </summary>
    bool IsPlaying { get; }

    /// <summary>
    ///     Skladba připravená v <see cref="PrepareToPlay" />, null před první přípravou.
    /// </summary>
    Song? CurrentSong { get; }

    /// <summary>
    ///     Hlavní hlasitost 0 až 64.
    /// </summary>
    int MasterVolume { get; }

    /// <summary>
    ///     Oddělení kanálů 0 až 100 pro <see cref="ChannelsVariation.StereoPan" />.
    /// </summary>
    int StereoPan { get; }

    /// <summary>
    ///     Aktuální způsob skládání kanálů do výstupu.
    /// </summary>
    ChannelsVariation ChannelsKind { get; }

    /// <summary>
    ///     Kanál (stopa) skladby se mixuje.
    /// </summary>
    bool IsChannelOn(int trackNumber);

    /// <summary>
    ///     Zapne nebo vypne mixování kanálu (stopy) skladby.
    /// </summary>
    void TurnOnOffChannel(int trackNumber, bool setOn);

    /// <summary>
    ///     Zapne nebo vypne mixování všech kanálů skladby.
    /// </summary>
    void TurnOnOffAllChannels(bool setOn);

    /// <summary>
    ///     Mixer ukládá vzorky jednotlivých kanálů pro <see cref="CopyChannelSamples" /> (osciloskop, VU). Vypnuté
    ///     nic nestojí; zapnuté platí i pro další skladby.
    /// </summary>
    bool ChannelSamplesEnabled { get; set; }

    /// <summary>
    ///     Zkopíruje vzorky kanálu končící místem, které zvukovka právě přehrává (nejstarší první). Hodnoty jsou po
    ///     hlasitosti kanálu i hlavní hlasitosti, v rozsahu ±<see cref="MasterVolume" /> × 128. Bez zapnutých
    ///     <see cref="ChannelSamplesEnabled" /> vrátí false a ticho. Okno má být nejvýš 0,5 s.
    /// </summary>
    bool CopyChannelSamples(int trackNumber, Span<short> destination);

    /// <summary>
    ///     Po přípravě skladby založí nový ekvalizér se zadaným počtem pásem. Nula ho zruší i během přehrávání.
    ///     Zisky a zapnutí se přenášejí mezi skladbami, filtry se při přípravě skladby nastaví pro její výstup.
    /// </summary>
    void SetEqualizer(int numberOfBands);

    /// <summary>
    ///     Počet pásem ekvalizéru; 0, dokud ho <see cref="SetEqualizer" /> nezaloží.
    /// </summary>
    int EqualizerBandsCount { get; }

    /// <summary>
    ///     Zapnutí ekvalizéru; bez založeného ekvalizéru vždy vypnutý.
    /// </summary>
    bool EqualizerEnabled { get; set; }

    /// <summary>
    ///     Nastaví zisk pásma v dB. Hodnota musí být konečné číslo. Pásmo se středem na polovině vzorkovací
    ///     frekvence nebo nad ní si zisk uchová pro výstup, na kterém jej lze přehrát.
    /// </summary>
    void SetEqualizerGain(int bandIndex, float gain);

    /// <summary>
    ///     Zisk pásma ekvalizéru v dB.
    /// </summary>
    float GetEqualizerGain(int bandIndex);

    /// <summary>
    ///     Střední frekvence pásma ekvalizéru v Hz.
    /// </summary>
    float GetEqualizerBandFrequency(int bandIndex);

    /// <summary>
    ///     Stav přehrávání v místě, které zvukovka právě přehrává (mixer je o buffer výstupu napřed). Bez zvukového
    ///     výstupu poslední zpracovaný tick. Null, dokud se nezpracoval žádný tick. Volat jde z libovolného vlákna.
    /// </summary>
    PlaybackSnapshot? GetPlaybackSnapshot();
}
