using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ModPlayer.Analyzers;

/// <summary>
///     Hlídá rozložení podmíněného výrazu: MP0001 (na 3 řádky) a MP0002 (na jednom řádku).
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ConditionalExpressionLayoutAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(StyleDiagnostics.ConditionalOnThreeLines, StyleDiagnostics.ConditionalOnOneLine);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(Analyze, SyntaxKind.ConditionalExpression);
    }

    private static void Analyze(SyntaxNodeAnalysisContext context)
    {
        var expression = (ConditionalExpressionSyntax) context.Node;
        if (expression.QuestionToken.IsMissing || expression.ColonToken.IsMissing)
        {
            return;
        }

        var text = expression.SyntaxTree.GetText(context.CancellationToken);
        if (ConditionalLayout.MustBeChopped(expression))
        {
            // Článek řetězu se nehlásí, dokud není rozepsaný vnější výraz: jeho oprava rozepíše celý řetěz.
            var outer = ConditionalLayout.ChainParent(expression);
            var outerReady = outer is null || ConditionalLayout.IsChopped(text, outer);
            if (outerReady && !ConditionalLayout.IsChopped(text, expression))
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    StyleDiagnostics.ConditionalOnThreeLines,
                    expression.GetLocation()));
            }

            return;
        }

        if (!ConditionalLayout.IsOnOneLine(text, expression))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                StyleDiagnostics.ConditionalOnOneLine,
                expression.GetLocation()));
        }
    }
}
