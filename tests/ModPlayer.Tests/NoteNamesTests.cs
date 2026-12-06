namespace ModPlayer.Tests;

public sealed class NoteNamesTests
{
    // Periody tabulky s finetune 0 dávají názvy not jako ProTracker (856 = C-1, 428 = C-2, 214 = C-3). Chrání
    // názvy not v pattern view.
    [Theory]
    [InlineData(856, "C-1")]
    [InlineData(808, "C#1")]
    [InlineData(453, "B-1")]
    [InlineData(428, "C-2")]
    [InlineData(214, "C-3")]
    [InlineData(113, "B-3")]
    [InlineData(1712, "C-0")]
    [InlineData(107, "C-4")]
    public void FromPeriod_FineTuneZeroPeriod_ReturnsProTrackerName(int period, string expected)
    {
        NoteNames.FromPeriod(period).Should().Be(expected);
    }

    // Perioda nástroje s jiným finetune je stejná nota. Chrání názvy not u skladeb, které periody ukládají už
    // posunuté o finetune.
    [Theory]
    [InlineData(431, "C-2")] // finetune -1
    [InlineData(424, "C-2")] // finetune +1
    [InlineData(453, "B-1")] // finetune 0, i když stejnou periodu má finetune -8 jako C-2
    public void FromPeriod_FineTunedPeriod_ReturnsSameNote(int period, string expected)
    {
        NoteNames.FromPeriod(period).Should().Be(expected);
    }

    // Perioda mimo tabulku dostane nejbližší notu. Chrání skladby z jiných trackerů s nestandardními periodami.
    [Fact]
    public void FromPeriod_PeriodOutsideTable_ReturnsNearestNote()
    {
        NoteNames.FromPeriod(429).Should().Be("C-2");
    }

    // Žádná nota (perioda 0 nebo -1 u prázdné buňky) se ukazuje jako pomlčky.
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void FromPeriod_NoNote_ReturnsDashes(int period)
    {
        NoteNames.FromPeriod(period).Should().Be(NoteNames.NoNote);
    }
}
