namespace ModPlayer.Tui.Logic;

/// <summary>
///     Položka výběru skladby: nadřazená složka, složka nebo soubor.
/// </summary>
internal sealed record DirectoryEntry(string Path, string DisplayName, DirectoryEntryKind Kind);

internal enum DirectoryEntryKind
{
    Parent,
    Directory,
    File
}

/// <summary>
///     Obsah složky pro výběr skladby. Soubory se nefiltrují podle přípony: formát poznají loadery podle obsahu
///     a skladby z Amigy mají formát v předponě názvu (mod.jméno), ne v příponě.
/// </summary>
internal static class SongDirectory
{
    /// <summary>
    ///     Položky složky: „..“ (pokud má složka rodiče), podsložky a soubory, obojí podle abecedy bez ohledu na velikost
    ///     písmen. Skryté a systémové položky se vynechají.
    /// </summary>
    public static IReadOnlyList<DirectoryEntry> List(string directoryPath)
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
            .Select(subdirectory => new DirectoryEntry(subdirectory.FullName, subdirectory.Name + System.IO.Path.DirectorySeparatorChar, DirectoryEntryKind.Directory)));

        entries.AddRange(directory.EnumerateFiles()
            .Where(IsVisible)
            .OrderBy(file => file.Name, StringComparer.OrdinalIgnoreCase)
            .Select(file => new DirectoryEntry(file.FullName, file.Name, DirectoryEntryKind.File)));

        return entries;
    }

    private static bool IsVisible(FileSystemInfo item)
    {
        return (item.Attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0;
    }
}
