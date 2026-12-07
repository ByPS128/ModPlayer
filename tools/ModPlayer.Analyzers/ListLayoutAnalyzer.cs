using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ModPlayer.Analyzers;

/// <summary>
///     Hlídá zalamování seznamů argumentů a parametrů: MP0003.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ListLayoutAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(StyleDiagnostics.ListItemOnOwnLine);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(Analyze, ImmutableArray.Create(ListLayout.ListKinds));
    }

    private static void Analyze(SyntaxNodeAnalysisContext context)
    {
        var list = context.Node;
        var options = context.Options.AnalyzerConfigOptionsProvider.GetOptions(list.SyntaxTree);
        var maxLineLength = ListLayout.MaxLineLength(options);
        var text = list.SyntaxTree.GetText(context.CancellationToken);
        if (ListLayout.Violates(text, list, maxLineLength))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                StyleDiagnostics.ListItemOnOwnLine,
                list.GetLocation(),
                maxLineLength));
        }
    }
}
