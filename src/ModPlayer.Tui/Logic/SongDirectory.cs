namespace ModPlayer.Tui.Logic;

/// <summary>
///     Položka výběru skladby: nadřazená složka, složka nebo soubor.
/// </summary>
/// <param name="IsSupported">Přehrávač soubor umí přehrát; u složek vždy true.</param>
internal sealed record DirectoryEntry(
    string Path,
    string DisplayName,
    DirectoryEntryKind Kind,
    bool IsSupported = true);

internal enum DirectoryEntryKind
{
    Parent,
    Directory,
    File
}

/// <summary>
///     Obsah složky pro výběr skladby. Soubory se nefiltrují podle přípony: formát poznají loadery podle obsahu
///     a skladby z Amigy mají formát v předponě názvu (mod.jméno), ne v příponě. Soubor, který přehrávač neumí,
///     zůstane vidět s poznámkou (rozhodnutí R29).
/// </summary>
internal static class SongDirectory
{
    public const string UnsupportedSuffix = "  (not supported)";

    /// <summary>
    ///     Položky složky: „..“ (pokud má složka rodiče), podsložky a soubory, obojí podle abecedy bez ohledu na velikost
    ///     písmen. Skryté a systémové položky se vynechají.
    /// </summary>
    /// <param name="isSupported">Zjistí, jestli přehrávač soubor umí přehrát.</param>
    public static IReadOnlyList<DirectoryEntry> List(string directoryPath, Func<string, bool> isSupported)
    {
        var directory = new DirectoryInfo(directoryPath);
        var entries = new List<DirectoryEntry>();
        if (directory.Parent is not null)
        {
            entries.Add(new DirectoryEntry(directory.Parent.FullName, "..", DirectoryEntryKind.Parent));
        }

        entries.AddRange(directory.EnumerateDirectories()
            .Where(IsVisible)
            .OrderBy(subdirectory => subdirectory.Name, StringComparer.OrdinalIgnoreCase)
            .Select(subdirectory => new DirectoryEntry(
                subdirectory.FullName,
                subdirectory.Name + System.IO.Path.DirectorySeparatorChar,
                DirectoryEntryKind.Directory)));

        foreach (var file in directory.EnumerateFiles().Where(IsVisible).OrderBy(
                     file => file.Name,
                     StringComparer.OrdinalIgnoreCase))
        {
            var supported = isSupported(file.FullName);
            var displayName = supported
                ? file.Name
                : file.Name + UnsupportedSuffix;
            entries.Add(new DirectoryEntry(file.FullName, displayName, DirectoryEntryKind.File, supported));
        }

        return entries;
    }

    private static bool IsVisible(FileSystemInfo item)
    {
        return (item.Attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0;
    }
}
