using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace ModPlayer.Analyzers;

/// <summary>
///     Kdy má seznam argumentů nebo parametrů každou položku na samostatném řádku (dohody R8 a R9, docs/ADR).
/// </summary>
internal static class ListLayout
{
    /// <summary>
    ///     Limit délky řádku, když .editorconfig neuvádí max_line_length.
    /// </summary>
    public const int DefaultMaxLineLength = 120;

    /// <summary>
    ///     Druhy seznamů: argumenty volání, new, konstruktoru a indexu, argumenty atributu, parametry deklarací
    ///     (metody, konstruktory, záznamy, lambdy, delegáti) a indexerů.
    /// </summary>
    public static readonly SyntaxKind[] ListKinds =
    {
        SyntaxKind.ArgumentList,
        SyntaxKind.BracketedArgumentList,
        SyntaxKind.AttributeArgumentList,
        SyntaxKind.ParameterList,
        SyntaxKind.BracketedParameterList,
    };

    /// <summary>
    ///     Položky seznamu; prázdný seznam pro jiný uzel.
    /// </summary>
    public static IReadOnlyList<SyntaxNode> Items(SyntaxNode list)
    {
        return list switch
        {
            BaseArgumentListSyntax arguments => arguments.Arguments,
            AttributeArgumentListSyntax arguments => arguments.Arguments,
            BaseParameterListSyntax parameters => parameters.Parameters,
            _ => Array.Empty<SyntaxNode>(),
        };
    }

    /// <summary>
    ///     Čárky mezi položkami seznamu.
    /// </summary>
    public static IReadOnlyList<SyntaxToken> Separators(SyntaxNode list)
    {
        return list switch
        {
            BaseArgumentListSyntax arguments => arguments.Arguments.GetSeparators().ToList(),
            AttributeArgumentListSyntax arguments => arguments.Arguments.GetSeparators().ToList(),
            BaseParameterListSyntax parameters => parameters.Parameters.GetSeparators().ToList(),
            _ => Array.Empty<SyntaxToken>(),
        };
    }

    /// <summary>
    ///     Limit délky řádku z .editorconfig (max_line_length), jinak 120 znaků.
    /// </summary>
    public static int MaxLineLength(AnalyzerConfigOptions options)
    {
        if (options.TryGetValue("max_line_length", out var value) && int.TryParse(value, out var parsed) && parsed > 0)
        {
            return parsed;
        }

        return DefaultMaxLineLength;
    }

    /// <summary>
    ///     Seznam porušuje pravidlo, když je zalomený jen zčásti (položky začínají na víc řádcích a některý z nich jich
    ///     má víc), nebo když na řádku delším než limit začínají dvě a víc jeho položek a zalomení řádku pomůže
    ///     (ChoppingHelps). Délka řádku se počítá bez komentáře na konci. Seznam na dlouhém řádku se nehlásí, když na
    ///     stejném řádku zaplňuje řádek i seznam, ve kterém leží: po jeho zalomení se vnitřní často vejde.
    /// </summary>
    public static bool Violates(SourceText text, SyntaxNode list, int maxLineLength)
    {
        var items = Items(list);
        if (items.Count < 2)
        {
            return false;
        }

        var itemLines = items.Select(item => SourceLines.LineOf(text, item.SpanStart)).ToList();
        var crowdedLines = itemLines
            .GroupBy(line => line)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .ToList();
        if (crowdedLines.Count == 0)
        {
            return false;
        }

        if (itemLines.Distinct().Count() > 1)
        {
            return true;
        }

        var line = crowdedLines[0];
        return CodeLength(text, list, line) > maxLineLength
               && ChoppingHelps(text, list, maxLineLength)
               && !OuterListCrowdsLine(text, list, line);
    }

    /// <summary>
    ///     Délka řádku po konec posledního tokenu, tedy bez komentáře a mezer na konci.
    /// </summary>
    private static int CodeLength(SourceText text, SyntaxNode list, int line)
    {
        var textLine = text.Lines[line];
        var token = list.SyntaxTree.GetRoot().FindToken(Math.Max(textLine.Start, textLine.End - 1));
        var end = token.Span.End >= textLine.Start && token.Span.End <= textLine.End
            ? token.Span.End
            : textLine.End;
        return end - textLine.Start;
    }

    /// <summary>
    ///     Zalomení seznamu řádek opravdu zkrátí: seznam začíná uvnitř limitu a nesedí v interpolovaném řetězci.
    ///     U argumentů navíc volání není operandem binárního výrazu (aritmetika, porovnání, && a ||) a za seznamem
    ///     na řádku nepokračuje další kód (člen, operátor, podmíněný výraz), jen závorka, středník, čárka nebo
    ///     inicializátor objektu. Parametry deklarace se zalamují vždy.
    /// </summary>
    private static bool ChoppingHelps(SourceText text, SyntaxNode list, int maxLineLength)
    {
        var open = list.GetFirstToken();
        if (text.Lines.GetLinePosition(open.SpanStart).Character >= maxLineLength
            || list.Ancestors().Any(ancestor => ancestor is InterpolationSyntax))
        {
            return false;
        }

        if (list is BaseParameterListSyntax)
        {
            return true;
        }

        if (list.Parent is { } owner && IsBinaryOperand(owner))
        {
            return false;
        }

        var close = list.GetLastToken();
        var next = close.GetNextToken();
        return next.RawKind == 0
               || SourceLines.LineOf(text, next.SpanStart) != SourceLines.LineOf(text, close.Span.End)
               || next.IsKind(SyntaxKind.CloseParenToken)
               || next.IsKind(SyntaxKind.CloseBracketToken)
               || next.IsKind(SyntaxKind.CloseBraceToken)
               || next.IsKind(SyntaxKind.SemicolonToken)
               || next.IsKind(SyntaxKind.CommaToken)
               || next.IsKind(SyntaxKind.OpenBraceToken);
    }

    /// <summary>
    ///     Volání nebo vytvoření objektu je (i přes závorky, přetypování nebo await) operandem binárního výrazu.
    ///     Hledá se jen ve výrazu, ve kterém volání leží; argument jiného volání, lambda ani příkaz už výraz nejsou.
    /// </summary>
    private static bool IsBinaryOperand(SyntaxNode owner)
    {
        for (var current = owner.Parent; current is ExpressionSyntax; current = current.Parent)
        {
            if (current is BinaryExpressionSyntax)
            {
                return true;
            }
        }

        return false;
    }

    private static bool OuterListCrowdsLine(SourceText text, SyntaxNode list, int line)
    {
        foreach (var ancestor in list.Ancestors())
        {
            var itemsOnLine = ListKinds.Any(kind => ancestor.IsKind(kind))
                ? Items(ancestor).Count(item => SourceLines.LineOf(text, item.SpanStart) == line)
                : 0;
            if (itemsOnLine > 1)
            {
                return true;
            }
        }

        return false;
    }
}
