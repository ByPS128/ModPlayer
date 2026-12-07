using Microsoft.CodeAnalysis;
using ModPlayer.Analyzers.CodeFixes;

namespace ModPlayer.Analyzers.Tests;

public sealed class ListLayoutTests
{
    // Krátký limit drží testovací zdrojáky čitelné; výchozích 120 znaků ověřují testy bez limitu.
    private const int ShortLimit = 40;

    private static readonly ListLayoutAnalyzer Analyzer = new();
    private static readonly ListLayoutCodeFix CodeFix = new();

    // Testuje, že volání s víc argumenty na řádku delším než limit hlásí MP0003. Chrání základ dohody R8.
    [Fact]
    public async Task Invocation_OnLongLine_Reports()
    {
        var ids = await IdsAsync(InMethod("Work(first: 1, second: 2, third: 3);"), ShortLimit);

        ids.Should().Equal("MP0003");
    }

    // Testuje, že stejné volání na řádku v limitu nic nehlásí. Chrání krátké seznamy před zbytečným zalamováním.
    [Fact]
    public async Task Invocation_WithinLimit_ReportsNothing()
    {
        var ids = await IdsAsync(InMethod("Work(first: 1, second: 2, third: 3);"));

        ids.Should().BeEmpty();
    }

    // Testuje, že seznam s jedinou položkou se nezalamuje ani na dlouhém řádku. Chrání pravidlo "každý argument na svém
    // řádku", které u jedné položky nemá co rozdělit.
    [Fact]
    public async Task SingleArgument_OnLongLine_ReportsNothing()
    {
        var ids = await IdsAsync(InMethod("Work(\"a message that is much longer than the limit\");"), ShortLimit);

        ids.Should().BeEmpty();
    }

    // Testuje, že seznam zalomený jen zčásti (dva argumenty na prvním řádku, třetí na dalším) hlásí MP0003 i v limitu.
    // Chrání pravidlo, že zalomený seznam má každou položku na vlastním řádku.
    [Fact]
    public async Task PartiallyWrapped_ReportsEvenWithinLimit()
    {
        var ids = await IdsAsync(InMethod("Work(1, 2,\n            3);"));

        ids.Should().Equal("MP0003");
    }

    // Testuje oba tvary správně zalomeného seznamu: zalomení za "(" i první položka na řádku se závorkou. Chrání
    // správný kód před falešným hlášením.
    [Theory]
    [InlineData("Work(\n            first: 1,\n            second: 2,\n            third: 3);")]
    [InlineData("Work(first: 1,\n            second: 2,\n            third: 3);")]
    public async Task EachItemOnOwnLine_ReportsNothing(string statement)
    {
        var ids = await IdsAsync(InMethod(statement), ShortLimit);

        ids.Should().BeEmpty();
    }

    // Testuje vnořené volání na dlouhém řádku: hlásí se jen vnější seznam, po jeho zalomení se vnitřní vejde. Chrání
    // před zalamováním seznamů, které to nepotřebují.
    [Fact]
    public async Task NestedLists_OnLongLine_ReportsOuterOnly()
    {
        var source = InMethod("Outer(1, Inner(2, 3));");

        var diagnostics = await AnalyzerHarness.AnalyzeAsync(source, Analyzer, 20);

        ReportedTexts(diagnostics).Should().Equal("(1, Inner(2, 3))");
    }

    // Testuje dohodu R9 na všech druzích seznamů: deklarace metody, konstruktor, záznam, indexer, atribut, new a index.
    // Chrání, aby žádný druh seznamu z pravidla nevypadl.
    [Theory]
    [InlineData("void Method(int first, int second, int third) { }")]
    [InlineData("C(int first, int second, int third) { }")]
    [InlineData("record R(int First, int Second, int Third);")]
    [InlineData("int this[int first, int second, int third] => 0;")]
    [InlineData("[Attr(First = 1, Second = 2, Third = 3)] void M() { }")]
    [InlineData("object M() { return new C(first: 1, second: 2, third: 3); }")]
    [InlineData("int M(int[,,] a) { return a[first + 0, second + 0, third + 0]; }")]
    public async Task EveryListKind_OnLongLine_Reports(string member)
    {
        var ids = await IdsAsync(InClass(member), ShortLimit);

        ids.Should().Equal("MP0003");
    }

    // Testuje, že lambda s blokem jako poslední argument nevadí, když se začátek volání vejde do limitu. Chrání běžný
    // zápis Run(x, () => { ... }) před zbytečným zalamováním.
    [Fact]
    public async Task LambdaBlockAsLastArgument_WithinLimit_ReportsNothing()
    {
        var ids = await IdsAsync(InMethod("Run(1, () =>\n        {\n            Work();\n        });"), ShortLimit);

        ids.Should().BeEmpty();
    }

    // Testuje výchozí limit 120 znaků bez volby v .editorconfig: řádek se 120 znaky projde, se 121 ne. Chrání dohodu
    // R8.
    [Theory]
    [InlineData(120, false)]
    [InlineData(121, true)]
    public async Task DefaultLimit_Is120Characters(int lineLength, bool reported)
    {
        const string prefix = "        Work(1, \"";
        const string suffix = "\");";
        var statement = prefix + new string('x', lineLength - prefix.Length - suffix.Length) + suffix;

        var ids = await IdsAsync(InMethod(statement.TrimStart()));

        ids.Should().HaveCount(reported ? 1 : 0);
    }

    // Testuje seznamy argumentů, jejichž zalomení řádek nespraví, protože za nimi na řádku pokračuje další kód (člen,
    // operátor, podmíněný výraz), volání je operandem binárního výrazu (aritmetika, && a ||), nebo leží
    // v interpolovaném řetězci: nehlásí se. Chrání kód před zalomením uprostřed výrazu, které čitelnost zhorší.
    [Theory]
    [InlineData("Work(first: 1, second: 2, third: 3).Then();")]
    [InlineData("var x = Sum(first: 1, second: 2, third: 3) + 1;")]
    [InlineData("var x = Find(first: 1, second: 2, out var y) ? y : 0;")]
    [InlineData("Write($\"{Format(first: 1, second: 2, third: 3)}\");")]
    [InlineData("var x = 1 + Sum(first: 1, second: 2, third: 3);")]
    [InlineData("if (A(1) && (B || Check(first: 1, second: 2))) { }")]
    public async Task ListFollowedByCodeOrInInterpolation_ReportsNothing(string statement)
    {
        var ids = await IdsAsync(InMethod(statement), ShortLimit);

        ids.Should().BeEmpty();
    }

    // Testuje řetěz volání na dlouhém řádku: hlásí se jen poslední seznam, za kterým už nic nepokračuje. Chrání před
    // zalamováním seznamů uprostřed řetězu.
    [Fact]
    public async Task Chain_OnLongLine_ReportsLastListOnly()
    {
        var source = InMethod("A(1, 2).B(first: 1, second: 2, third: 3);");

        var diagnostics = await AnalyzerHarness.AnalyzeAsync(source, Analyzer, ShortLimit);

        ReportedTexts(diagnostics).Should().Equal("(first: 1, second: 2, third: 3)");
    }

    // Testuje, že za seznamem smí následovat inicializátor objektu ("{"). Chrání zalomení u new s inicializátorem.
    [Fact]
    public async Task ObjectCreationWithInitializer_OnLongLine_Reports()
    {
        var ids = await IdsAsync(InMethod("var c = new C(first: 1, second: 2) { F = 1 };"), ShortLimit);

        ids.Should().Equal("MP0003");
    }

    // Testuje seznam, který začíná až za limitem: jeho zalomení řádek nezkrátí pod limit, nehlásí se. Chrání před
    // zalomením, které nic nevyřeší.
    [Fact]
    public async Task ListStartingBeyondLimit_ReportsNothing()
    {
        var ids = await IdsAsync(InMethod("var someLongVariableName = Work(1, 2);"), 30);

        ids.Should().BeEmpty();
    }

    // Testuje řádek, který je dlouhý jen kvůli komentáři na konci: nehlásí se, délka se počítá bez komentáře. Chrání
    // před zalamováním seznamů kvůli komentářům.
    [Fact]
    public async Task LongOnlyBecauseOfTrailingComment_ReportsNothing()
    {
        var ids = await IdsAsync(
            InMethod("Work(1, 2); // a comment that makes the line longer than the limit"),
            ShortLimit);

        ids.Should().BeEmpty();
    }

    // Testuje, že parametry deklarace se zalamují i tehdy, když za nimi pokračuje kód (výraz za =>). Chrání dohodu R9
    // pro deklarace.
    [Fact]
    public async Task ParameterListFollowedByExpressionBody_Reports()
    {
        var ids = await IdsAsync(
            InClass("int Method(int first, int second, int third) => first + second;"),
            ShortLimit);

        ids.Should().Equal("MP0003");
    }

    // Testuje, že analyzátor nespadne na neúplném kódu (chybí závorka). Chrání build před chybou AD0001.
    [Fact]
    public async Task IncompleteCode_DoesNotThrow()
    {
        var diagnostics = await AnalyzerHarness.AnalyzeAsync(
            InMethod("Work(first: 1, second: 2,"),
            Analyzer,
            ShortLimit);

        diagnostics.Select(diagnostic => diagnostic.Id).Should().NotContain("AD0001");
    }

    // Testuje opravu: zalomí za "(", každou položku dá na vlastní řádek o 4 mezery hlouběji a ")" nechá za poslední.
    // Chrání tvar opravy podle precedentu repa (WaveFormat.CreateCustomFormat).
    [Fact]
    public async Task Fix_Invocation_ChopsAfterParenthesis()
    {
        var source = InMethod("Work(first: 1, second: 2, third: 3);");
        var expected = InMethod("Work(\n            first: 1,\n            second: 2,\n            third: 3);");

        var fixedSource = await AnalyzerHarness.FixAsync(source, Analyzer, CodeFix, ShortLimit);

        Normalize(fixedSource).Should().Be(Normalize(expected));
    }

    // Testuje opravu seznamu parametrů deklarace. Chrání opravu i pro deklarace (R9).
    [Fact]
    public async Task Fix_ParameterList_ChopsAfterParenthesis()
    {
        var source = InClass("void Method(int first, int second, int third) { }");
        var expected = InClass("void Method(\n        int first,\n        int second,\n        int third) { }");

        var fixedSource = await AnalyzerHarness.FixAsync(source, Analyzer, CodeFix, ShortLimit);

        Normalize(fixedSource).Should().Be(Normalize(expected));
    }

    // Testuje opravu seznamu s lambdou s blokem uprostřed: tělo lambdy se posune spolu s ní. Chrání odsazení
    // víceřádkových argumentů.
    [Fact]
    public async Task Fix_MultiLineLambdaItem_ShiftsLambdaBody()
    {
        var source = InMethod("Run(first: 1, () =>\n        {\n            Work();\n        }, last: 4);");
        var expected = InMethod(
            "Run(\n            first: 1,\n            () =>\n            {\n                Work();\n            },\n"
            + "            last: 4);");

        var fixedSource = await AnalyzerHarness.FixAsync(source, Analyzer, CodeFix, ShortLimit);

        Normalize(fixedSource).Should().Be(Normalize(expected));
    }

    // Testuje, že oprava zachová komentář za čárkou. Chrání komentáře při zalamování.
    [Fact]
    public async Task Fix_KeepsCommentAfterSeparator()
    {
        var source = InMethod("Work(1, // první\n            2, 3);");
        var expected = InMethod("Work(\n            1, // první\n            2,\n            3);");

        var fixedSource = await AnalyzerHarness.FixAsync(source, Analyzer, CodeFix, ShortLimit);

        Normalize(fixedSource).Should().Be(Normalize(expected));
    }

    private static async Task<string[]> IdsAsync(string source, int? maxLineLength = null)
    {
        var diagnostics = await AnalyzerHarness.AnalyzeAsync(source, Analyzer, maxLineLength);
        return diagnostics.Select(diagnostic => diagnostic.Id).ToArray();
    }

    private static IEnumerable<string> ReportedTexts(IEnumerable<Diagnostic> diagnostics)
    {
        return diagnostics
            .Select(diagnostic => diagnostic.Location.SourceTree!.GetText().ToString(diagnostic.Location.SourceSpan));
    }

    private static string InClass(string member)
    {
        return "class C\n{\n    " + member + "\n}\n";
    }

    private static string InMethod(string statement)
    {
        return "class C\n{\n    void M()\n    {\n        " + statement + "\n    }\n}\n";
    }

    private static string Normalize(string text)
    {
        return text.ReplaceLineEndings("\n");
    }
}
