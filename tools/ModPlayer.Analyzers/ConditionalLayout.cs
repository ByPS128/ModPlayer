using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace ModPlayer.Analyzers;

/// <summary>
///     Kde má být podmíněný výraz na 3 řádcích a kde na jednom (dohody R6 a R7, docs/ADR).
/// </summary>
internal static class ConditionalLayout
{
    /// <summary>
    ///     Výraz je celou hodnotou přiřazení, inicializace lokální proměnné, pole nebo vlastnosti, return nebo členu za
    ///     =>, nebo je přímou větví takového výrazu (vnořený řetěz se rozepisuje po úrovních).
    /// </summary>
    public static bool MustBeChopped(ConditionalExpressionSyntax expression)
    {
        return ChainParent(expression) is { } outer
            ? MustBeChopped(outer)
            : IsWholeValue(expression);
    }

    /// <summary>
    ///     Podmíněný výraz, jehož přímou větví výraz je (bez závorek); null, když výraz není článkem řetězu.
    /// </summary>
    public static ConditionalExpressionSyntax? ChainParent(ConditionalExpressionSyntax expression)
    {
        if (expression.Parent is ConditionalExpressionSyntax parent
            && (parent.WhenTrue == expression || parent.WhenFalse == expression))
        {
            return parent;
        }

        return null;
    }

    /// <summary>
    ///     "?" i ":" začínají vlastní řádek.
    /// </summary>
    public static bool IsChopped(SourceText text, ConditionalExpressionSyntax expression)
    {
        return SourceLines.StartsLine(text, expression.QuestionToken)
               && SourceLines.StartsLine(text, expression.ColonToken);
    }

    /// <summary>
    ///     "?" a ":" leží na stejném řádku jako sousední části výrazu. Větev sama smí mít víc řádků (lambda s blokem).
    /// </summary>
    public static bool IsOnOneLine(SourceText text, ConditionalExpressionSyntax expression)
    {
        return SourceLines.AreOnSameLine(text, expression.Condition.GetLastToken(), expression.QuestionToken)
               && SourceLines.AreOnSameLine(text, expression.QuestionToken, expression.WhenTrue.GetFirstToken())
               && SourceLines.AreOnSameLine(text, expression.WhenTrue.GetLastToken(), expression.ColonToken)
               && SourceLines.AreOnSameLine(text, expression.ColonToken, expression.WhenFalse.GetFirstToken());
    }

    private static bool IsWholeValue(ConditionalExpressionSyntax expression)
    {
        switch (expression.Parent)
        {
            case AssignmentExpressionSyntax assignment:
                return assignment.Right == expression && assignment.Parent is ExpressionStatementSyntax;

            case EqualsValueClauseSyntax clause:
                return clause.Parent is PropertyDeclarationSyntax
                       || clause.Parent is VariableDeclaratorSyntax
                       {
                           Parent.Parent: LocalDeclarationStatementSyntax or FieldDeclarationSyntax,
                       };

            case ReturnStatementSyntax:
            case ArrowExpressionClauseSyntax:
                return true;

            default:
                return false;
        }
    }
}
