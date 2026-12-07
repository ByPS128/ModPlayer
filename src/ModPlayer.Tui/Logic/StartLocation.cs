namespace ModPlayer.Tui.Logic;

/// <summary>
///     Kde výběr skladby začne (rozhodnutí R23): cesta z příkazové řádky (soubor nebo složka), jinak složka Mods
///     vedle aplikace, jinak aktuální složka.
/// </summary>
/// <param name="Directory">Složka, kterou výběr ukáže.</param>
/// <param name="File">Skladba, která se rovnou spustí, nebo null.</param>
internal sealed record StartLocation(string Directory, string? File)
{
    /// <summary>
    ///     Určí začátek podle argumentů. Null, když zadaná cesta neexistuje.
    /// </summary>
    public static StartLocation? Resolve(string[] args, string applicationDirectory, string currentDirectory)
    {
        if (args.Length > 0 && string.IsNullOrWhiteSpace(args[0]) is false)
        {
            var path = Path.GetFullPath(args[0], currentDirectory);
            if (System.IO.File.Exists(path))
            {
                return new StartLocation(Path.GetDirectoryName(path)!, path);
            }

            return System.IO.Directory.Exists(path)
                ? new StartLocation(path, null)
                : null;
        }

        var mods = Path.Combine(applicationDirectory, "Mods");
        return new StartLocation(System.IO.Directory.Exists(mods)
            ? mods
            : currentDirectory, null);
    }
}
