using System.Text;

namespace ModPlayer.SongLoaders;

public sealed class OctalyzerLoader : ModLoader
{
    public override bool CanHandle(Span<byte> songData)
    {
        if (songData.Length < 1084)
        {
            return false;
        }

        var modKind = Encoding.ASCII.GetString(songData.Slice(1080, 4));
        if (modKind is not "OKTA" and not "CD81")
        {
            return false;
        }

        return true;
    }

    protected override void SetupBasicProperties()
    {
        song.SourceFormat = "Octalyzer";
        if (song.Mark is not ("OKTA" or "CD81"))
        {
            return;
        }

        song.InstrumentsCount = 32;
        song.NumberOfTracks = 8;
        song.RowsPerPattern = 64;
        song.OrdersCount = 128;
    }
}
