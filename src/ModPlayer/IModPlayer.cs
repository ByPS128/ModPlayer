using ModPlayer.Models;
using NAudio.Wave;

namespace ModPlayer;

public interface IModPlayer
{
    bool ResamplingEnabled { get; set; }

    WaveFormat WaveFormat { get; }

    void Play();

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

    void PrepareToPlay(Song song, int playbackFrequencyInHz, int bitsPerSample, ChannelsVariation channelsKind, int volumeLevel);

    void WriteWaveData(Stream waveOut, int milliseconds);

    /// <summary>
    ///     Stav přehrávání v místě, které zvukovka právě přehrává (mixer je o buffer výstupu napřed). Bez zvukového
    ///     výstupu poslední zpracovaný tick. Null, dokud se nezpracoval žádný tick. Volat jde z libovolného vlákna.
    /// </summary>
    PlaybackSnapshot? GetPlaybackSnapshot();
}
