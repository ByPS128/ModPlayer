using ModPlayer.Models;
using ModPlayer.Tui.Logic;

namespace ModPlayer.Tui.Tests;

public sealed class DisplayLogicTests
{
    // Buňka patternu má tvar „C-2 01 C40“ s nástrojem šestnáctkově jako ProTracker. Chrání čitelnost patternu.
    [Fact]
    public void PatternCell_NoteWithInstrumentAndEffect()
    {
        var note = new NoteData { Period = 428, InstrumentNumber = 0x1A, Effect = 0x0C, EffectParameters = 0x40 };

        PatternCellFormatter.Format(note).Should().Be("C-2 1A C40");
    }

    // Prázdné části buňky jsou tečky a pomlčky, arpeggio (efekt 0 s parametrem) se ukazuje. Chrání odlišení
    // prázdné buňky od efektu 000 s parametrem.
    [Fact]
    public void PatternCell_EmptyPartsAndArpeggio()
    {
        PatternCellFormatter.Format(new NoteData { Period = -1 }).Should().Be("--- .. ...");
        PatternCellFormatter.Format(new NoteData { Period = -1, EffectParameters = 0x37 }).Should().Be("--- .. 037");
    }

    // VU ukazuje špičku jako podíl plného rozsahu kanálu (hlavní hlasitost × 128). Chrání výšku sloupců VU.
    [Fact]
    public void PeakLevel_IsShareOfFullScale()
    {
        short[] samples = { 100, -2048, 512 };

        ChannelScope.PeakLevel(samples, ChannelScope.FullScale(32)).Should().BeApproximately(0.5, 1e-9);
    }

    // Ticho kreslí osciloskop jako vodorovnou čáru uprostřed. Chrání orientaci osciloskopu.
    [Fact]
    public void ScopeRender_Silence_DrawsMiddleLine()
    {
        var lines = ChannelScope.Render(new short[64], widthInCells: 4, heightInCells: 2, fullScale: 1000);

        // 8 řádků bodů, ticho je na řádku round(7 / 2) = 4: první řádek bodů druhého znaku (body 1 a 4 = 0x09).
        lines[0].Should().Be(new string('⠀', 4));
        lines[1].Should().Be(new string('⠉', 4));
    }

    // Plná kladná výchylka je nahoře, plná záporná dole. Chrání převrácený osciloskop.
    [Fact]
    public void ScopeRender_FullScale_TopAndBottom()
    {
        var positive = ChannelScope.Render(Enumerable.Repeat((short) 1000, 8).ToArray(), 1, 1, 1000);
        var negative = ChannelScope.Render(Enumerable.Repeat((short) -1000, 8).ToArray(), 1, 1, 1000);

        positive[0].Should().Be("⠉");
        negative[0].Should().Be("⣀");
    }

    // Čas je minuty:sekundy i přes hodinu, neznámá délka pomlčky.
    [Fact]
    public void Time_FormatsMinutesAndUnknown()
    {
        DisplayText.Time(TimeSpan.FromSeconds(3725)).Should().Be("62:05");
        DisplayText.Time(null).Should().Be("--:--");
    }

    // Ukazatel úrovně má plné dílky podle podílu z maxima a zbytek teček, takže je vidět hodnota i rozsah.
    // Chrání ukazatele hlasitosti (0 až 64, dílek = krok 4) a panu (0 až 100, dílek = krok 10).
    [Theory]
    [InlineData(32, 64, 16, "■■■■■■■■········")]
    [InlineData(0, 64, 16, "················")]
    [InlineData(64, 64, 16, "■■■■■■■■■■■■■■■■")]
    [InlineData(50, 100, 10, "■■■■■·····")]
    [InlineData(4, 64, 16, "■···············")]
    public void LevelBar_ShowsShareOfMaximum(int value, int maximum, int width, string expected)
    {
        DisplayText.LevelBar(value, maximum, width).Should().Be(expected);
    }

    // Název skladby z MOD souboru je doplněný nulovými bajty; ty se v terminálu nesmí vypsat.
    [Fact]
    public void Clean_RemovesControlCharacters()
    {
        DisplayText.Clean("klisje\0\0\0").Should().Be("klisje");
    }

    // Číslice i znaky české klávesnice v horní řadě dávají stejný kanál (Petr programuje s českou klávesnicí).
    [Theory]
    [InlineData('1', 1)]
    [InlineData('+', 1)]
    [InlineData('ě', 2)]
    [InlineData('í', 9)]
    [InlineData('0', 0)]
    [InlineData('é', 0)]
    public void DigitOf_DigitsAndCzechTopRow(char character, int expected)
    {
        PlayerKeys.DigitOf(character).Should().Be(expected);
    }

    // Jiný znak není číslo kanálu.
    [Fact]
    public void DigitOf_OtherCharacter_IsNull()
    {
        PlayerKeys.DigitOf('r').Should().BeNull();
    }
}
