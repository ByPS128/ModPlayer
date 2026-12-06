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
    ///     Nastaví oddělení kanálů pro režim <see cref="ChannelsVariation.StereoPan" />: 100 je plné stereo s pevným
    ///     rozložením kanálů Amigy (stopy 1 a 4 vlevo, 2 a 3 vpravo), 0 je mono. Mezi nimi se do každého kanálu
    ///     přimíchá (100 - hodnota) / 200 protějšího kanálu. Hodnota mimo rozsah se omezí na 0 až 100.
    /// </summary>
    /// <param name="newStereoPanValue">Oddělení kanálů 0 až 100.</param>
    void SetStereoPan(int newStereoPanValue);

    void JumpToOrder(int newOrderNumber);

    /// <summary>
    ///     Sets the master volume for the mod being played. The value should be from 0 (silence) to 64 (max volume).
    /// </summary>
    /// <param name="volume"></param>
    void SetMasterVolume(int volume);

    void PrepareToPlay(Song song, int playbackFrequencyInHz, int bitsPerSample, ChannelsVariation channelsKind, int volumeLevel);

    void WriteWaveData(Stream waveOut, int milliseconds);
}
