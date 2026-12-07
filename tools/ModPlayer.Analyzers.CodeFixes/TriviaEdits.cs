using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace ModPlayer.Analyzers.CodeFixes;

/// <summary>
///     Úpravy mezer a konců řádků kolem tokenů, které se použijí najednou. Komentáře zůstávají. Když by úprava
///     komentář nebo direktivu ztratila, nebo by za komentář "//" dala kód, je oprava nebezpečná (IsSafe = false)
///     a nenabízí se.
/// </summary>
internal sealed class TriviaEdits
{
    /// <summary>
    ///     Odsazení jedné úrovně, stejné jako indent_size v .editorconfig repa.
    /// </summary>
    public const string IndentUnit = "    ";

    private static readonly SyntaxTrivia Space = SyntaxFactory.Space;

    private readonly Dictionary<SyntaxToken, SyntaxTriviaList> leading = new();
    private readonly Dictionary<SyntaxToken, SyntaxTriviaList> trailing = new();
    private readonly SyntaxTrivia newLine;

    public TriviaEdits(SourceText text)
    {
        newLine = SyntaxFactory.EndOfLine(NewLineOf(text));
    }

    public bool IsSafe { get; private set; } = true;

    /// <summary>
    ///     Token začne řádek s daným odsazením; konec předchozího řádku zajistí BreakLineAfter u předchozího tokenu.
    /// </summary>
    public void Indent(SyntaxToken token, string indentation)
    {
        if (HasCommentOrDirective(token.LeadingTrivia))
        {
            IsSafe = false;
            return;
        }

        leading[token] = indentation.Length == 0
            ? SyntaxFactory.TriviaList()
            : SyntaxFactory.TriviaList(SyntaxFactory.Whitespace(indentation));
    }

    /// <summary>
    ///     Za tokenem skončí řádek; komentáře za tokenem zůstanou před koncem řádku.
    /// </summary>
    public void BreakLineAfter(SyntaxToken token)
    {
        if (token.TrailingTrivia.Any(trivia => trivia.IsDirective))
        {
            IsSafe = false;
            return;
        }

        var kept = new List<SyntaxTrivia>();
        foreach (var trivia in token.TrailingTrivia.Where(IsComment))
        {
            kept.Add(Space);
            kept.Add(trivia);
        }

        kept.Add(newLine);
        trailing[token] = SyntaxFactory.TriviaList(kept);
    }

    /// <summary>
    ///     Za tokenem bude jedna mezera, nebo nic, a řádek pokračuje.
    /// </summary>
    public void JoinAfter(SyntaxToken token, bool withSpace)
    {
        if (HasCommentOrDirective(token.TrailingTrivia))
        {
            IsSafe = false;
            return;
        }

        trailing[token] = withSpace
            ? SyntaxFactory.TriviaList(Space)
            : SyntaxFactory.TriviaList();
    }

    /// <summary>
    ///     Před tokenem nebude nic, token navazuje na předchozí.
    /// </summary>
    public void StripLeading(SyntaxToken token)
    {
        if (HasCommentOrDirective(token.LeadingTrivia))
        {
            IsSafe = false;
            return;
        }

        leading[token] = SyntaxFactory.TriviaList();
    }

    /// <summary>
    ///     Posune řádky uvnitř uzlu kromě prvního o daný počet sloupců, aby se víceřádkový argument (třeba lambda
    ///     s blokem) přesunul celý. Tokeny, kterým už odsazení nastavila jiná úprava, se nemění.
    /// </summary>
    public void ShiftContinuationLines(SourceText text, SyntaxNode node, int delta)
    {
        if (delta == 0)
        {
            return;
        }

        var first = node.GetFirstToken();
        foreach (var token in node.DescendantTokens())
        {
            if (token == first || leading.ContainsKey(token))
            {
                continue;
            }

            if (Shift(token.LeadingTrivia, SourceLines.StartsLine(text, token), delta) is { } shifted)
            {
                leading[token] = shifted;
            }
        }
    }

    /// <summary>
    ///     Strom se všemi úpravami.
    /// </summary>
    public SyntaxNode Apply(SyntaxNode root)
    {
        var tokens = leading.Keys.Concat(trailing.Keys).Distinct().ToList();
        return root.ReplaceTokens(tokens, (original, _) => Edited(original));
    }

    private SyntaxToken Edited(SyntaxToken original)
    {
        var edited = original;
        if (leading.TryGetValue(original, out var newLeading))
        {
            edited = edited.WithLeadingTrivia(newLeading);
        }

        if (trailing.TryGetValue(original, out var newTrailing))
        {
            edited = edited.WithTrailingTrivia(newTrailing);
        }

        return edited;
    }

    private static SyntaxTriviaList? Shift(SyntaxTriviaList trivia, bool tokenStartsLine, int delta)
    {
        var result = new List<SyntaxTrivia>();
        var atLineStart = tokenStartsLine;
        var changed = false;
        foreach (var item in trivia)
        {
            if (atLineStart && item.IsKind(SyntaxKind.WhitespaceTrivia))
            {
                result.Add(SyntaxFactory.Whitespace(new string(' ', Math.Max(0, item.Span.Length + delta))));
                changed = true;
            }
            else if (atLineStart && delta > 0 && !item.IsKind(SyntaxKind.EndOfLineTrivia))
            {
                result.Add(SyntaxFactory.Whitespace(new string(' ', delta)));
                result.Add(item);
                changed = true;
            }
            else
            {
                result.Add(item);
            }

            atLineStart = item.IsKind(SyntaxKind.EndOfLineTrivia);
        }

        if (atLineStart && delta > 0)
        {
            result.Add(SyntaxFactory.Whitespace(new string(' ', delta)));
            changed = true;
        }

        return changed
            ? SyntaxFactory.TriviaList(result)
            : null;
    }

    private static bool HasCommentOrDirective(SyntaxTriviaList trivia)
    {
        return trivia.Any(item => IsComment(item) || item.IsDirective || item.IsKind(SyntaxKind.DisabledTextTrivia));
    }

    private static bool IsComment(SyntaxTrivia trivia)
    {
        return trivia.IsKind(SyntaxKind.SingleLineCommentTrivia)
               || trivia.IsKind(SyntaxKind.MultiLineCommentTrivia)
               || trivia.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia)
               || trivia.IsKind(SyntaxKind.MultiLineDocumentationCommentTrivia);
    }

    private static string NewLineOf(SourceText text)
    {
        foreach (var line in text.Lines)
        {
            if (line.EndIncludingLineBreak > line.End)
            {
                return text.ToString(TextSpan.FromBounds(line.End, line.EndIncludingLineBreak));
            }
        }

        // Soubor bez jediného zalomení: konec řádku podle .editorconfig repa (end_of_line = crlf).
        return "\r\n";
    }
}
