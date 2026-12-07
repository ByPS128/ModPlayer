using System.Collections.Immutable;
using System.Composition;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;

namespace ModPlayer.Analyzers.CodeFixes;

/// <summary>
///     Oprava MP0003: zalomí za "(" (nebo "["), každou položku dá na vlastní řádek o jedno odsazení hlouběji než řádek
///     se začátkem seznamu a ")" nechá za poslední položkou (precedent repa: WaveFormat.CreateCustomFormat).
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(ListLayoutCodeFix))]
[Shared]
public sealed class ListLayoutCodeFix : CodeFixProvider
{
    public override ImmutableArray<string> FixableDiagnosticIds { get; } =
        ImmutableArray.Create(StyleDiagnostics.ListItemOnOwnLineId);

    public override FixAllProvider GetFixAllProvider()
    {
        return WellKnownFixAllProviders.BatchFixer;
    }

    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
        var text = await context.Document.GetTextAsync(context.CancellationToken).ConfigureAwait(false);
        if (root is null)
        {
            return;
        }

        foreach (var diagnostic in context.Diagnostics)
        {
            var span = diagnostic.Location.SourceSpan;
            var list = root.FindNode(span, getInnermostNodeForTie: true)
                .AncestorsAndSelf()
                .Where(candidate => candidate.Span == span)
                .FirstOrDefault(candidate => ListLayout.ListKinds.Any(kind => candidate.RawKind == (int) kind));
            if (list is null)
            {
                continue;
            }

            var items = ListLayout.Items(list);
            var separators = ListLayout.Separators(list);
            var indentation = SourceLines.IndentationOf(text, list.SpanStart) + TriviaEdits.IndentUnit;
            var edits = new TriviaEdits(text);
            edits.BreakLineAfter(list.GetFirstToken());
            for (var index = 0; index < items.Count; index++)
            {
                var item = items[index];
                var first = item.GetFirstToken();
                var delta = indentation.Length - SourceLines.IndentationOf(text, first.SpanStart).Length;
                edits.Indent(first, indentation);
                edits.ShiftContinuationLines(text, item, delta);
                edits.JoinAfter(item.GetLastToken(), withSpace: false);
                if (index < separators.Count)
                {
                    edits.StripLeading(separators[index]);
                    edits.BreakLineAfter(separators[index]);
                }
            }

            edits.StripLeading(list.GetLastToken());
            if (!edits.IsSafe)
            {
                continue;
            }

            var newRoot = edits.Apply(root);
            context.RegisterCodeFix(
                CodeAction.Create(
                    "Put each item on its own line",
                    _ => Task.FromResult(context.Document.WithSyntaxRoot(newRoot)),
                    diagnostic.Id),
                diagnostic);
        }
    }
}
