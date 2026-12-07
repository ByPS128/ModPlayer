using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace ModPlayer.Analyzers;

/// <summary>
///     Řádky zdrojáku pro pravidla rozložení: na kterém řádku leží pozice a jestli token začíná řádek.
/// </summary>
internal static class SourceLines
{
    /// <summary>
    ///     Číslo řádku (od 0), na kterém leží pozice v souboru.
    /// </summary>
    public static int LineOf(SourceText text, int position)
    {
        return text.Lines.GetLineFromPosition(position).LineNumber;
    }

    /// <summary>
    ///     Konec prvního tokenu a začátek druhého leží na stejném řádku.
    /// </summary>
    public static bool AreOnSameLine(SourceText text, SyntaxToken first, SyntaxToken second)
    {
        return LineOf(text, first.Span.End) == LineOf(text, second.SpanStart);
    }

    /// <summary>
    ///     Před tokenem na jeho řádku není jiný token (komentáře se nepočítají).
    /// </summary>
    public static bool StartsLine(SourceText text, SyntaxToken token)
    {
        var previous = token.GetPreviousToken();
        return previous.RawKind == 0 || LineOf(text, previous.Span.End) < LineOf(text, token.SpanStart);
    }

    /// <summary>
    ///     Mezery na začátku řádku, na kterém leží pozice.
    /// </summary>
    public static string IndentationOf(SourceText text, int position)
    {
        var line = text.Lines.GetLineFromPosition(position);
        var end = line.Start;
        while (end < line.End && text[end] is ' ' or '\t')
        {
            end++;
        }

        return text.ToString(TextSpan.FromBounds(line.Start, end));
    }
}
