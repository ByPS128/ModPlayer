using System.Security.Cryptography;
using ModPlayer.SongLoaders;
using ModPlayer.Tests.TestData;

namespace ModPlayer.Tests.SongLoaders;

public sealed class UnicDetectionTests
{
    private const string UnicFormat = "Laxity Tracker (Kefrens)";

    // Skutečné soubory UNIC Tracker 2 z repa (i ty s příponou .lax) se rozpoznají a načtou jako UNIC. Chrání proti
    // tomu, aby kontrola struktury odmítla platné skladby.
    [Theory]
    [InlineData("TestFiles/LaxityTracker2/HiddenPart.unic")]
    [InlineData("TestFiles/LaxityTracker2/checknobankh.unic")]
    [InlineData("TestFiles/LaxityTracker1/Kefrens - Desert Dream/Kefrens - Desert Dream - Intro.lax")]
    public void LoadFromFile_UnicTracker2File_IsLoadedAsUnic(string relativePath)
    {
        var song = SongLoader.LoadFromFile(SongFiles.PathOf(relativePath));

        song.SourceFormat.Should().Be(UnicFormat);
    }

    // Kontrolní součet obou úseků diskety A chrání i data vzorků. Chybný souvislý výřez měl platnou hlavičku i noty.
    [Fact]
    public void Part2_ContainsBothDiskExtents()
    {
        var path = SongFiles.PathOf("TestFiles/LaxityTracker2/Part2.unic");
        using var module = File.OpenRead(path);
        var digest = Convert.ToHexString(SHA256.HashData(module));
        digest.Should().Be("2E62F139DDF4BCA2DD11EC6550E575DE24791BB01B1618A4AB0D1FB651DA5E88");
    }

    [Theory]
    [InlineData(0x0A, 4820, 1084, 3724)]
    [InlineData(0x19, 2352, 1840, 510)]
    public void Checknobankh_UsesOriginalPaulaAddresses(int number, int length, int start, int repeatLength)
    {
        var song = SongLoader.LoadFromFile(SongFiles.PathOf("TestFiles/LaxityTracker2/checknobankh.unic"));
        var instrument = song.Instruments[number];
        instrument.Length.Should().Be(length);
        instrument.LoopStart.Should().Be(start);
        instrument.LoopLength.Should().Be(repeatLength);
        instrument.PlayFullSampleBeforeLoop.Should().BeTrue();
    }

    // Formáty, které přehrávač neumí, skončí NotSupportedException. Chrání proti UnicLoaderu, který dřív přijal
    // jakýkoli soubor a z cizích dat skládal šum nebo padal na indexech mimo soubor.
    [Theory]
    [InlineData("TestFiles/LaxityTracker1/take-no-fab by s.l.l.unic")]
    [InlineData("TestFiles/FastTracker2/petit_chose.xm")]
    [InlineData("TestFiles/ScreamTracker3/2nd_pm.s3m")]
    [InlineData("TestFiles/heaven_v4.00.ptm")]
    [InlineData("TestFiles/neverendingstory.sng")]
    public void LoadFromFile_UnsupportedFormat_ThrowsNotSupported(string relativePath)
    {
        var load = () => SongLoader.LoadFromFile(SongFiles.PathOf(relativePath));

        load.Should().Throw<NotSupportedException>();
    }

    // Syntetický soubor UNIC projde; jednotlivé porušené části ho vyřadí. Chrání každou z kontrol struktury zvlášť.
    [Fact]
    public void CanHandle_ValidUnicFile_ReturnsTrue()
    {
        new UnicLoader().CanHandle(UnicFileBuilder.Create()).Should().BeTrue();
    }

    [Fact]
    public void CanHandle_TooShortForHeader_ReturnsFalse()
    {
        new UnicLoader().CanHandle(new byte[UnicFileBuilder.HeaderSize - 1]).Should().BeFalse();
    }

    [Fact]
    public void CanHandle_ZeroSongLength_ReturnsFalse()
    {
        var file = UnicFileBuilder.Create();
        file[930] = 0;

        new UnicLoader().CanHandle(file).Should().BeFalse();
    }

    [Fact]
    public void CanHandle_InstrumentVolumeAboveMaximum_ReturnsFalse()
    {
        new UnicLoader().CanHandle(UnicFileBuilder.Create(instrumentVolume: 65)).Should().BeFalse();
    }

    [Fact]
    public void CanHandle_LoopBeyondInstrument_ReturnsFalse()
    {
        var file = UnicFileBuilder.Create(instrumentLength: 64);
        file[28] = 0;
        file[29] = 40; // délka smyčky 80 bajtů u nástroje dlouhého 64 bajtů

        new UnicLoader().CanHandle(file).Should().BeFalse();
    }

    [Fact]
    public void CanHandle_TruncatedInstrumentData_ReturnsFalse()
    {
        var file = UnicFileBuilder.Create(instrumentLength: 64);

        new UnicLoader().CanHandle(file.AsSpan(0, file.Length - 1)).Should().BeFalse();
    }

    [Theory]
    [InlineData(61)]
    [InlineData(0x80 | 13)]
    public void CanHandle_InvalidNoteByte_ReturnsFalse(int noteByte)
    {
        var file = UnicFileBuilder.Create();
        file[UnicFileBuilder.HeaderSize] = (byte) noteByte;

        new UnicLoader().CanHandle(file).Should().BeFalse();
    }
}
