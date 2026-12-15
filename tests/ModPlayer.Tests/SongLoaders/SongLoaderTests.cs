using ModPlayer.SongLoaders;
using ModPlayer.Tests.TestData;

namespace ModPlayer.Tests.SongLoaders;

public sealed class SongLoaderTests
{
    // Obě značky MODu přijmou úplný soubor i přídavná data. Chybějící bajt vzorku musí odhalit už rozpoznání.
    [Theory]
    [InlineData("M.K.")]
    [InlineData("M!K!")]
    public void CanHandle_ModSignatureRequiresCompletePatternsAndSamples(string mark)
    {
        var file = ModFileBuilder.Create(mark: mark);
        var loader = new ModLoader();

        loader.CanHandle(file).Should().BeTrue();
        loader.CanHandle([.. file, 0]).Should().BeTrue();
        loader.CanHandle(file.AsSpan(0, file.Length - 1)).Should().BeFalse();

        file[1079] = 1; // Poslední položka pořadí odkazuje na druhý vzor, který se do souboru nevejde.
        loader.CanHandle(file).Should().BeFalse();
    }

    // Druhé načtení nesmí přepsat skladbu vrácenou prvním načtením. Chrání aplikaci, která drží víc skladeb naráz
    // (playlist, příprava další skladby během přehrávání).
    [Fact]
    public void LoadFromSpan_TwoSongs_ReturnsIndependentSongs()
    {
        var first = SongLoader.LoadFromSpan(ModFileBuilder.Create(name: "first song"));
        var second = SongLoader.LoadFromSpan(ModFileBuilder.Create(name: "second song"));

        first.Should().NotBeSameAs(second);
        first.Name.Should().StartWith("first song");
        second.Name.Should().StartWith("second song");
    }

    // Souběžné načítání z více vláken musí vrátit každému volajícímu jeho skladbu. Chrání proti sdílenému stavu
    // v loaderech, které SongLoader drží staticky.
    [Fact]
    public void LoadFromSpan_ParallelLoads_EachCallerGetsItsOwnSong()
    {
        var names = Enumerable.Range(0, 64).Select(i => $"song {i:D2}").ToArray();

        var songs = names.AsParallel().Select(name => (name, song: SongLoader.LoadFromSpan(ModFileBuilder.Create(name: name)))).ToArray();

        songs.Should().OnlyContain(pair => pair.song.Name.StartsWith(pair.name));
    }
}
