using ModPlayer.Models;

namespace ModPlayer.Tui.Logic;

/// <summary>
///     Informace o skladbě pro výběr skladby: název, formát, rozměry a délka, nebo chyba, proč ji nejde přehrát.
/// </summary>
internal sealed record SongInfo(
    string FileName,
    string? Title,
    string? Format,
    int Channels,
    int Orders,
    int Patterns,
    IReadOnlyList<string> Instruments,
    TimeSpan? Duration,
    string? Error)
{
    /// <summary>
    ///     Načte skladbu a spočítá její délku přehrávačem, který nikdy nehraje (zvukový výstup se nezaloží).
    /// </summary>
    public static SongInfo Load(string path, Func<string, Song> loadSong)
    {
        var fileName = Path.GetFileName(path);
        try
        {
            var song = loadSong(path);
            var analyzer = new ModPlay();
            analyzer.PrepareToPlay(
                song,
                PlaybackSession.DefaultSampleRate,
                PlaybackSession.BitsPerSample,
                ChannelsVariation.Stereo,
                SongConstants.VolumeMax);
            var instruments = Enumerable.Range(1, Math.Max(0, song.InstrumentsCount - 1))
                .Select(number => $"{number:X2} {DisplayText.Clean(song.Instruments[number]?.Name)}")
                .ToList();

            return new SongInfo(
                fileName,
                DisplayText.Clean(song.Name),
                $"{song.SourceFormat} {DisplayText.Clean(song.Mark)}".Trim(),
                song.NumberOfTracks,
                song.Length,
                song.PatternsCount,
                instruments,
                analyzer.SongDuration,
                null);
        }
        catch (Exception exception)
        {
            // Hranice UI: soubor, který není skladba nebo je poškozený, se jen ohlásí.
            return new SongInfo(fileName, null, null, 0, 0, 0, Array.Empty<string>(), null, exception.Message);
        }
    }
}
