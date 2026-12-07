using ModPlayer.Models;

namespace ModPlayer.SongLoaders;

public static class SongLoader
{
    // Loader skládá skladbu do své instance, proto se pro každé načtení vytváří nový. Sdílená instance by druhým
    // načtením přepsala skladbu vrácenou z prvního a souběžná načtení by si skladbu navzájem rozbila.
    // Pořadí je priorita: UnicLoader nemá v souboru značku formátu, proto je poslední.
    private static readonly Func<ISongLoader>[] LoaderFactories =
    {
        () => new ModLoader(),
        () => new FastTrackerLoader(),
        () => new StarTrackerLoader(),
        () => new OctalyzerLoader(),
        () => new UnicLoader()
    };

     public static Song LoadFromFile(string songFileName)
     {
         using var stream = File.OpenRead(songFileName);
         var song = LoadFromStream(stream);
         song.SetSourceFileName(songFileName);

         return song;
     }

     public static Song LoadFromStream(FileStream stream)
     {
         var modFileData = ReadStreamToByteArray(stream);
         return LoadFromSpan(new Span<byte>(modFileData));
     }
    
    public static Song LoadFromSpan(Span<byte> songData)
    {
        return GetLoader(songData)
            .Load(songData);
    }

    private static ISongLoader GetLoader(Span<byte> songData)
    {
        foreach (var createLoader in LoaderFactories)
        {
            var loader = createLoader();
            if (loader.CanHandle(songData))
            {
                return loader;
            }
        }

        throw new NotSupportedException("The song format is not supported.");
    }

    private static byte[] ReadStreamToByteArray(Stream stream)
    {
        var buffer = new byte[stream.Length];
        var bytesReadTotal = 0;
        var bytesToRead = buffer.Length;

        while (bytesReadTotal < bytesToRead)
        {
            var bytesRead = stream.Read(buffer, bytesReadTotal, bytesToRead - bytesReadTotal);
            if (bytesRead == 0)
            {
                throw new EndOfStreamException("Could not read the stream to the end.");
            }

            bytesReadTotal += bytesRead;
        }

        return buffer;
    }

}

