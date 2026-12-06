using ModPlayer.Tui.Logic;

namespace ModPlayer.Tui.Tests;

public sealed class SongDirectoryTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("modplayer-tui-").FullName;

    public void Dispose()
    {
        Directory.Delete(_directory, recursive: true);
    }

    // Výběr ukazuje „..“, pak složky a pak soubory, obojí podle abecedy. Chrání orientaci ve výběru skladby.
    [Fact]
    public void List_ParentThenDirectoriesThenFiles()
    {
        Directory.CreateDirectory(Path.Combine(_directory, "Zeta"));
        Directory.CreateDirectory(Path.Combine(_directory, "alpha"));
        File.WriteAllText(Path.Combine(_directory, "b.mod"), string.Empty);
        File.WriteAllText(Path.Combine(_directory, "A.s3m"), string.Empty);

        var entries = SongDirectory.List(_directory, _ => true);

        entries.Select(entry => entry.Kind).Should().Equal(
            DirectoryEntryKind.Parent, DirectoryEntryKind.Directory, DirectoryEntryKind.Directory, DirectoryEntryKind.File, DirectoryEntryKind.File);
        entries.Skip(1).Select(entry => Path.GetFileName(entry.Path)).Should().Equal("alpha", "Zeta", "A.s3m", "b.mod");
    }

    // Soubor, který přehrávač neumí, zůstane vidět s poznámkou (rozhodnutí R29). Chrání před tichým zmizením souboru
    // i před pokusem ho hrát.
    [Fact]
    public void List_UnsupportedFile_IsMarked()
    {
        File.WriteAllText(Path.Combine(_directory, "song.mod"), string.Empty);
        File.WriteAllText(Path.Combine(_directory, "song.s3m"), string.Empty);

        var entries = SongDirectory.List(_directory, path => path.EndsWith(".mod"));

        var unsupported = entries.Single(entry => entry.Path.EndsWith(".s3m"));
        unsupported.IsSupported.Should().BeFalse();
        unsupported.DisplayName.Should().Be("song.s3m  (not supported)");
        entries.Single(entry => entry.Path.EndsWith(".mod")).IsSupported.Should().BeTrue();
    }

    // Podpora souboru se zjistí načtením skladby a výsledek se pamatuje. Chrání výběr před opakovaným načítáním
    // a před pádem na souboru, který loader odmítne.
    [Fact]
    public void SongSupport_RemembersLoadResult()
    {
        var loads = 0;
        var support = new SongSupport(path =>
        {
            loads++;
            return path.EndsWith(".mod") ? TestSongs.Create() : throw new NotSupportedException("The song format is not supported.");
        });

        support.IsSupported("a.mod").Should().BeTrue();
        support.IsSupported("b.xm").Should().BeFalse();
        support.IsSupported("a.mod").Should().BeTrue();

        loads.Should().Be(2);
    }
}
