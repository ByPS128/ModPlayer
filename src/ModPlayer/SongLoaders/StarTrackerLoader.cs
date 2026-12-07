using System.Text;

namespace ModPlayer.SongLoaders;

public sealed class StarTrackerLoader : ModLoader
{
    public override bool CanHandle(Span<byte> songData)
    {
        if (songData.Length < 1084)
        {
            return false;
        }

        var modKind = Encoding.ASCII.GetString(songData.Slice(1080, 4));
        if (modKind is not "FLT4" and not "FLT8")
        {
            return false;
        }

        return true;
    }

    protected override void SetupBasicProperties()
    {
        song.SourceFormat = "StarTracker";
        song.InstrumentsCount = 32;
        song.RowsPerPattern = 64;
        song.OrdersCount = 128;
        song.NumberOfTracks = song.Mark switch
        {
            "FLT4" => 4,
            "FLT8" => 8,
            _      => throw new ApplicationException($"Unsupported StarTracker file format: '{song.Mark}'.")
        };
    }
}
