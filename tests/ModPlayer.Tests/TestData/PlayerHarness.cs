using ModPlayer.Models;

namespace ModPlayer.Tests.TestData;

/// <summary>
///     Obsluha přehrávače v testech: příprava a renderování výstupu po blocích, jak ho čte NAudio.
/// </summary>
internal static class PlayerHarness
{
    public const int SampleRate = 44100;

    /// <summary>
    ///     Délka jednoho ticku ve snímcích při výchozím tempu 125 BPM a 44 100 Hz (tick trvá 2,5 / BPM sekundy).
    /// </summary>
    public const int FramesPerTickAt125Bpm = 882;

    public static ModPlay Prepare(
        Song song,
        int sampleRate = SampleRate,
        int bitsPerSample = 16,
        ChannelsVariation channels = ChannelsVariation.Stereo,
        int masterVolume = 64)
    {
        var player = new ModPlay();
        player.PrepareToPlay(song, sampleRate, bitsPerSample, channels, masterVolume);
        return player;
    }

    /// <summary>
    ///     Vyrenderuje zadaný počet snímků (snímek = jeden vzorek všech výstupních kanálů) a vrátí bajty výstupu.
    /// </summary>
    public static byte[] RenderFrames(ModPlay player, int frames, int framesPerRead = 4410)
    {
        var bytesPerFrame = player.WaveFormat.BlockAlign;
        var output = new byte[frames * bytesPerFrame];
        var framesDone = 0;
        while (framesDone < frames)
        {
            var chunkFrames = Math.Min(framesPerRead, frames - framesDone);
            var buffer = new byte[chunkFrames * bytesPerFrame];

            var bytesRead = player.Read(buffer, 0, buffer.Length);

            bytesRead.Should().Be(buffer.Length, "the player has to fill the whole buffer");
            Buffer.BlockCopy(buffer, 0, output, framesDone * bytesPerFrame, bytesRead);
            framesDone += chunkFrames;
        }

        return output;
    }

    /// <summary>
    ///     Vyrenderuje celé ticky při výchozím tempu; po návratu jsou zpracované efekty ticků 0 až ticks - 1.
    /// </summary>
    public static byte[] RenderTicks(ModPlay player, int ticks)
    {
        return RenderFrames(player, ticks * FramesPerTickAt125Bpm, FramesPerTickAt125Bpm);
    }

    /// <summary>
    ///     Převede 16bitový výstup (little endian) na vzorky.
    /// </summary>
    public static short[] ToInt16Samples(byte[] pcm)
    {
        var samples = new short[pcm.Length / 2];
        Buffer.BlockCopy(pcm, 0, samples, 0, samples.Length * 2);
        return samples;
    }
}
