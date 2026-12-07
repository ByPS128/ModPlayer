using Microsoft.CodeAnalysis;

namespace ModPlayer.Analyzers;

/// <summary>
///     Pravidla stylu, která vestavěná pravidla .NET nemají. Závažnost je error, build je proto při porušení zastaví;
///     v .editorconfig ji jde změnit řádkem dotnet_diagnostic.MP000x.severity.
/// </summary>
internal static class StyleDiagnostics
{
    public const string ConditionalOnThreeLinesId = "MP0001";
    public const string ConditionalOnOneLineId = "MP0002";
    public const string ListItemOnOwnLineId = "MP0003";

    private const string Category = "Style";

    /// <summary>
    ///     Podmíněný výraz, který je celým výrazem přiřazení, inicializace proměnné, return nebo členu za =>, má
    ///     podmínku a obě větve na samostatných řádcích.
    /// </summary>
    public static readonly DiagnosticDescriptor ConditionalOnThreeLines = new(
        ConditionalOnThreeLinesId,
        "Conditional expression must be on three lines",
        "Put '?' and ':' of this conditional expression at the start of their own lines",
        Category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "A conditional expression that is the whole value of an assignment, a variable initializer, "
                     + "a return statement or an expression-bodied member has the condition and both branches "
                     + "on their own lines.");

    /// <summary>
    ///     Podmíněný výraz uvnitř jiného výrazu (argument, závorky, n-tice, lambda) je na jednom řádku.
    /// </summary>
    public static readonly DiagnosticDescriptor ConditionalOnOneLine = new(
        ConditionalOnOneLineId,
        "Conditional expression inside another expression must be on one line",
        "Keep this conditional expression on one line, it is part of another expression",
        Category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "A conditional expression inside another expression (an argument, parentheses, a tuple, "
                     + "a lambda) stays on one line.");

    /// <summary>
    ///     Seznam argumentů nebo parametrů, který se nevejde na řádek nebo je zalomený jen zčásti, má každou položku na
    ///     samostatném řádku. Kdy zalomení pomůže a kdy ne, určuje ListLayout.Violates.
    /// </summary>
    public static readonly DiagnosticDescriptor ListItemOnOwnLine = new(
        ListItemOnOwnLineId,
        "Put each argument or parameter on its own line",
        "This list does not fit on a line of {0} characters or is wrapped only partly, put each item on its own line",
        Category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "An argument or parameter list that is wrapped only partly, or whose line is longer than "
                     + "max_line_length from .editorconfig (without a trailing comment) and would get shorter "
                     + "by wrapping the list, has every item on its own line.");
}
