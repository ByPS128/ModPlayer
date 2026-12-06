namespace ModPlayer.Tests.TestData;

/// <summary>
///     Skladby z repa. Čtou se přímo ze zdrojové složky projektu, ne z výstupu buildu: do výstupu se kopírují jen
///     některé.
/// </summary>
internal static class SongFiles
{
    public static string ModsDirectory()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, "src", "ModPlayer", "Mods");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new DirectoryNotFoundException($"Directory 'src/ModPlayer/Mods' was not found above '{AppContext.BaseDirectory}'.");
    }

    public static string PathOf(string relativePath)
    {
        return Path.Combine(ModsDirectory(), relativePath);
    }
}
