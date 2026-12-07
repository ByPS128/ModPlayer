using ModPlayer.Analyzers.CodeFixes;

namespace ModPlayer.Analyzers.Tests;

public sealed class ConditionalExpressionLayoutTests
{
    private static readonly ConditionalExpressionLayoutAnalyzer Analyzer = new();
    private static readonly ConditionalExpressionLayoutCodeFix CodeFix = new();

    // Testuje všechna místa, kde má být podmíněný výraz na 3 řádcích (return, inicializace lokální proměnné, pole
    // a vlastnosti, přiřazení i složené, výraz za =>). Chrání dohodu R7, aby žádné z těch míst z pravidla nevypadlo.
    [Theory]
    [InlineData("int M(bool c) { return c ? 1 : 2; }")]
    [InlineData("int M(bool c) { var x = c ? 1 : 2; return x; }")]
    [InlineData("int field = true ? 1 : 2;")]
    [InlineData("int Property { get; } = true ? 1 : 2;")]
    [InlineData("void M(bool c, int x) { x = c ? 1 : 2; }")]
    [InlineData("void M(bool c, int x) { x += c ? 1 : 2; }")]
    [InlineData("int M(bool c) => c ? 1 : 2;")]
    [InlineData("int Property => true ? 1 : 2;")]
    public async Task WholeValue_OnOneLine_ReportsThreeLinesRule(string member)
    {
        var ids = await IdsAsync(InClass(member));

        ids.Should().Equal("MP0001");
    }

    // Testuje, že podmíněný výraz rozepsaný na 3 řádky nic nehlásí. Chrání správný kód před falešným hlášením.
    [Fact]
    public async Task WholeValue_OnThreeLines_ReportsNothing()
    {
        var source = """
            class C
            {
                int M(bool c)
                {
                    var x = c
                        ? 1
                        : 2;
                    return c
                        ? x
                        : 0;
                }
            }
            """;

        var ids = await IdsAsync(source);

        ids.Should().BeEmpty();
    }

    // Testuje výraz rozepsaný jen zčásti ("?" na vlastním řádku, ":" ne): pořád hlásí MP0001. Chrání pravidlo, že obě
    // větve jsou na samostatných řádcích.
    [Fact]
    public async Task WholeValue_ColonNotOnOwnLine_ReportsThreeLinesRule()
    {
        var source = """
            class C
            {
                int M(bool c)
                {
                    return c
                        ? 1 : 2;
                }
            }
            """;

        var ids = await IdsAsync(source);

        ids.Should().Equal("MP0001");
    }

    // Testuje výjimky R6 a R7: podmíněný výraz v argumentu, závorkách, n-tici, lambdě, interpolaci, inicializátoru
    // objektu, hlavičce for a větvi switch je na jednom řádku a nic nehlásí. Chrání dohodnuté výjimky.
    [Theory]
    [InlineData("int M(bool c) { return Math.Max(c ? 1 : 2, 3); }")]
    [InlineData("int M(bool c) { return (c ? 1 : 2) * 3; }")]
    [InlineData("(int, int) M(bool c) { return (c ? 1 : 2, 3); }")]
    [InlineData("Func<bool, int> M() { return c => c ? 1 : 2; }")]
    [InlineData("string M(bool c) { return $\"{(c ? 1 : 2)}\"; }")]
    [InlineData("C M(bool c) { return new C { F = c ? 1 : 2 }; }")]
    [InlineData("void M(bool c) { for (var i = c ? 1 : 2; i < 3; i++) { } }")]
    [InlineData("int M(int x) { return x switch { 1 => x > 0 ? 1 : 2, _ => 0 }; }")]
    public async Task InsideAnotherExpression_OnOneLine_ReportsNothing(string member)
    {
        var ids = await IdsAsync(InClass(member));

        ids.Should().BeEmpty();
    }

    // Testuje, že podmíněný výraz v argumentu rozepsaný na víc řádků hlásí MP0002. Chrání dohodu R6.
    [Fact]
    public async Task Argument_OnThreeLines_ReportsOneLineRule()
    {
        var source = """
            class C
            {
                int M(bool c)
                {
                    return Math.Max(c
                        ? 1
                        : 2, 3);
                }
            }
            """;

        var ids = await IdsAsync(source);

        ids.Should().Equal("MP0002");
    }

    // Testuje, že větev podmíněného výrazu v argumentu smí mít víc řádků (lambda s blokem), když "?" a ":" zůstávají na
    // řádcích se sousedními částmi. Chrání MP0002 před požadavkem, který nejde splnit.
    [Fact]
    public async Task Argument_WithMultiLineBranch_ReportsNothing()
    {
        var source = """
            class C
            {
                void M(bool c)
                {
                    Run(c ? () =>
                    {
                        Work();
                    } : null);
                }
            }
            """;

        var ids = await IdsAsync(source);

        ids.Should().BeEmpty();
    }

    // Testuje vnořený řetěz "a ? b : c ? d : e" na jednom řádku: hlásí se jen vnější výraz, jeho oprava rozepíše celý
    // řetěz. Chrání, aby se jeden řetěz nehlásil dvakrát.
    [Fact]
    public async Task NestedChain_OnOneLine_ReportsOuterOnly()
    {
        var ids = await IdsAsync(InClass("int M(bool a, bool b) { return a ? 1 : b ? 2 : 3; }"));

        ids.Should().Equal("MP0001");
    }

    // Testuje, že vnořený řetěz rozepsaný po úrovních nic nehlásí. Chrání tvar, který zavedl PR 6.
    [Fact]
    public async Task NestedChain_Expanded_ReportsNothing()
    {
        var source = """
            class C
            {
                int M(bool a, bool b)
                {
                    return a
                        ? 1
                        : b
                            ? 2
                            : 3;
                }
            }
            """;

        var ids = await IdsAsync(source);

        ids.Should().BeEmpty();
    }

    // Testuje, že vnořený výraz na jednom řádku pod rozepsaným vnějším hlásí MP0001. Chrání rozpis po úrovních.
    [Fact]
    public async Task NestedChain_InnerOnOneLine_ReportsInner()
    {
        var source = """
            class C
            {
                int M(bool a, bool b)
                {
                    return a
                        ? 1
                        : b ? 2 : 3;
                }
            }
            """;

        var ids = await IdsAsync(source);

        ids.Should().Equal("MP0001");
    }

    // Testuje, že analyzátor nespadne na neúplném kódu (chybí větev i středník). Chrání build před chybou AD0001.
    [Fact]
    public async Task IncompleteCode_DoesNotThrow()
    {
        var diagnostics = await AnalyzerHarness.AnalyzeAsync(InClass("int M(bool c) { return c ? 1 : }"), Analyzer);

        diagnostics.Select(diagnostic => diagnostic.Id).Should().NotContain("AD0001");
    }

    // Testuje opravu MP0001: return na jednom řádku rozepíše na 3 řádky, "?" a ":" o 4 mezery hlouběji než řádek
    // s výrazem. Chrání tvar opravy, který odpovídá formátovači Rideru.
    [Fact]
    public async Task Fix_Return_ChopsToThreeLines()
    {
        var source = """
            class C
            {
                int M(bool c)
                {
                    return c ? 1 : 2;
                }
            }
            """;
        var expected = """
            class C
            {
                int M(bool c)
                {
                    return c
                        ? 1
                        : 2;
                }
            }
            """;

        var fixedSource = await AnalyzerHarness.FixAsync(source, Analyzer, CodeFix);

        Normalize(fixedSource).Should().Be(Normalize(expected));
    }

    // Testuje opravu vnořeného řetězu: rozepíše ho po úrovních, každou o 4 mezery hlouběji. Chrání shodu s tvarem
    // formátovače Rideru (nested_ternary_style = expanded).
    [Fact]
    public async Task Fix_NestedChain_ChopsLevelByLevel()
    {
        var source = """
            class C
            {
                int M(bool a, bool b)
                {
                    return a ? 1 : b ? 2 : 3;
                }
            }
            """;
        var expected = """
            class C
            {
                int M(bool a, bool b)
                {
                    return a
                        ? 1
                        : b
                            ? 2
                            : 3;
                }
            }
            """;

        var fixedSource = await AnalyzerHarness.FixAsync(source, Analyzer, CodeFix);

        Normalize(fixedSource).Should().Be(Normalize(expected));
    }

    // Testuje, že oprava MP0001 zachová komentář za podmínkou. Chrání komentáře při rozepsání.
    [Fact]
    public async Task Fix_KeepsCommentAfterCondition()
    {
        var source = """
            class C
            {
                int M(bool c)
                {
                    var x = c /* pozor */ ? 1 : 2;
                    return x;
                }
            }
            """;
        var expected = """
            class C
            {
                int M(bool c)
                {
                    var x = c /* pozor */
                        ? 1
                        : 2;
                    return x;
                }
            }
            """;

        var fixedSource = await AnalyzerHarness.FixAsync(source, Analyzer, CodeFix);

        Normalize(fixedSource).Should().Be(Normalize(expected));
    }

    // Testuje opravu MP0002: rozepsaný podmíněný výraz v argumentu spojí na jeden řádek. Chrání tvar opravy.
    [Fact]
    public async Task Fix_Argument_JoinsToOneLine()
    {
        var source = """
            class C
            {
                int M(bool c)
                {
                    return Math.Max(c
                        ? 1
                        : 2, 3);
                }
            }
            """;
        var expected = """
            class C
            {
                int M(bool c)
                {
                    return Math.Max(c ? 1 : 2, 3);
                }
            }
            """;

        var fixedSource = await AnalyzerHarness.FixAsync(source, Analyzer, CodeFix);

        Normalize(fixedSource).Should().Be(Normalize(expected));
    }

    // Testuje, že se oprava MP0002 nenabídne, když by spojení řádků dalo kód za komentář "//". Chrání kód před
    // rozbitím.
    [Fact]
    public async Task Fix_ArgumentWithLineComment_IsNotOffered()
    {
        var source = """
            class C
            {
                int M(bool c)
                {
                    return Math.Max(c // proč
                        ? 1
                        : 2, 3);
                }
            }
            """;

        var count = await AnalyzerHarness.CountFixesAsync(source, Analyzer, CodeFix);

        count.Should().Be(0);
    }

    private static async Task<string[]> IdsAsync(string source)
    {
        var diagnostics = await AnalyzerHarness.AnalyzeAsync(source, Analyzer);
        return diagnostics.Select(diagnostic => diagnostic.Id).ToArray();
    }

    private static string InClass(string member)
    {
        return "class C\n{\n    int F;\n\n    " + member + "\n}\n";
    }

    private static string Normalize(string text)
    {
        return text.ReplaceLineEndings("\n");
    }
}
