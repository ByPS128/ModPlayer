using System.Collections.Immutable;
using System.Composition;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace ModPlayer.Analyzers.CodeFixes;

/// <summary>
///     Oprava MP0001 (rozepíše podmíněný výraz na 3 řádky, vnořený řetěz po úrovních) a MP0002 (spojí ho na jeden
///     řádek).
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(ConditionalExpressionLayoutCodeFix))]
[Shared]
public sealed class ConditionalExpressionLayoutCodeFix : CodeFixProvider
{
    public override ImmutableArray<string> FixableDiagnosticIds { get; } =
        ImmutableArray.Create(StyleDiagnostics.ConditionalOnThreeLinesId, StyleDiagnostics.ConditionalOnOneLineId);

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
            var expression = root.FindNode(span, getInnermostNodeForTie: true)
                .AncestorsAndSelf()
                .OfType<ConditionalExpressionSyntax>()
                .FirstOrDefault(candidate => candidate.Span == span);
            if (expression is null)
            {
                continue;
            }

            var edits = new TriviaEdits(text);
            var chop = diagnostic.Id == StyleDiagnostics.ConditionalOnThreeLinesId;
            if (chop)
            {
                Chop(edits, expression, SourceLines.IndentationOf(text, expression.SpanStart) + TriviaEdits.IndentUnit);
            }
            else
            {
                Join(edits, expression);
            }

            if (!edits.IsSafe)
            {
                continue;
            }

            var newRoot = edits.Apply(root);
            var title = chop
                ? "Put the conditional expression on three lines"
                : "Put the conditional expression on one line";
            context.RegisterCodeFix(
                CodeAction.Create(title, _ => Task.FromResult(context.Document.WithSyntaxRoot(newRoot)), diagnostic.Id),
                diagnostic);
        }
    }

    private static void Chop(TriviaEdits edits, ConditionalExpressionSyntax expression, string indentation)
    {
        edits.BreakLineAfter(expression.Condition.GetLastToken());
        edits.Indent(expression.QuestionToken, indentation);
        edits.JoinAfter(expression.QuestionToken, withSpace: true);
        edits.StripLeading(expression.WhenTrue.GetFirstToken());
        edits.BreakLineAfter(expression.WhenTrue.GetLastToken());
        edits.Indent(expression.ColonToken, indentation);
        edits.JoinAfter(expression.ColonToken, withSpace: true);
        edits.StripLeading(expression.WhenFalse.GetFirstToken());

        // Vnořený řetěz se rozepisuje po úrovních, každá o jedno odsazení hlouběji (jako formátovač Rideru).
        foreach (var branch in new[] { expression.WhenTrue, expression.WhenFalse })
        {
            if (branch is ConditionalExpressionSyntax nested)
            {
                Chop(edits, nested, indentation + TriviaEdits.IndentUnit);
            }
        }
    }

    private static void Join(TriviaEdits edits, ConditionalExpressionSyntax expression)
    {
        edits.JoinAfter(expression.Condition.GetLastToken(), withSpace: true);
        edits.StripLeading(expression.QuestionToken);
        edits.JoinAfter(expression.QuestionToken, withSpace: true);
        edits.StripLeading(expression.WhenTrue.GetFirstToken());
        edits.JoinAfter(expression.WhenTrue.GetLastToken(), withSpace: true);
        edits.StripLeading(expression.ColonToken);
        edits.JoinAfter(expression.ColonToken, withSpace: true);
        edits.StripLeading(expression.WhenFalse.GetFirstToken());
    }
}
