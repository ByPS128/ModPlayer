using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace ModPlayer.Analyzers.Tests;

/// <summary>
///     Překladač v paměti pro testy analyzátorů a oprav: zdroják jednoho souboru se přeloží proti knihovnám běžícího
///     runtime a analyzátor dostane volby jako z .editorconfig (max_line_length).
/// </summary>
internal static class AnalyzerHarness
{
    private static readonly ImmutableArray<MetadataReference> References = LoadReferences();

    /// <summary>
    ///     Diagnostiky analyzátoru seřazené podle místa v souboru, včetně AD0001, když analyzátor spadne.
    /// </summary>
    public static Task<ImmutableArray<Diagnostic>> AnalyzeAsync(
        string source,
        DiagnosticAnalyzer analyzer,
        int? maxLineLength = null)
    {
        return AnalyzeAsync(CreateDocument(source), analyzer, maxLineLength);
    }

    /// <summary>
    ///     Opakovaně použije první nabídnutou opravu, dokud analyzátor hlásí něco, co oprava umí; vrátí výsledný text.
    /// </summary>
    public static async Task<string> FixAsync(
        string source,
        DiagnosticAnalyzer analyzer,
        CodeFixProvider codeFix,
        int? maxLineLength = null)
    {
        var document = CreateDocument(source);
        for (var round = 0; round < 20; round++)
        {
            var diagnostic = (await AnalyzeAsync(document, analyzer, maxLineLength))
                .FirstOrDefault(candidate => codeFix.FixableDiagnosticIds.Contains(candidate.Id));
            if (diagnostic is null)
            {
                break;
            }

            var actions = await RegisterFixesAsync(document, diagnostic, codeFix);
            if (actions.Count == 0)
            {
                break;
            }

            var operations = await actions[0].GetOperationsAsync(CancellationToken.None);
            var solution = operations.OfType<ApplyChangesOperation>().Single().ChangedSolution;
            document = solution.GetDocument(document.Id)!;
        }

        return (await document.GetTextAsync()).ToString();
    }

    /// <summary>
    ///     Počet oprav, které oprava nabídne k první diagnostice analyzátoru.
    /// </summary>
    public static async Task<int> CountFixesAsync(
        string source,
        DiagnosticAnalyzer analyzer,
        CodeFixProvider codeFix,
        int? maxLineLength = null)
    {
        var document = CreateDocument(source);
        var diagnostic = (await AnalyzeAsync(document, analyzer, maxLineLength)).First();
        return (await RegisterFixesAsync(document, diagnostic, codeFix)).Count;
    }

    private static async Task<List<CodeAction>> RegisterFixesAsync(
        Document document,
        Diagnostic diagnostic,
        CodeFixProvider codeFix)
    {
        var actions = new List<CodeAction>();
        var context = new CodeFixContext(
            document,
            diagnostic,
            (action, _) => actions.Add(action),
            CancellationToken.None);
        await codeFix.RegisterCodeFixesAsync(context);
        return actions;
    }

    private static async Task<ImmutableArray<Diagnostic>> AnalyzeAsync(
        Document document,
        DiagnosticAnalyzer analyzer,
        int? maxLineLength)
    {
        var compilation = (await document.Project.GetCompilationAsync())!;
        var options = new AnalyzerOptions(ImmutableArray<AdditionalText>.Empty, new TestOptionsProvider(maxLineLength));
        var diagnostics = await compilation
            .WithAnalyzers(ImmutableArray.Create(analyzer), options)
            .GetAnalyzerDiagnosticsAsync();
        return diagnostics.OrderBy(diagnostic => diagnostic.Location.SourceSpan.Start).ToImmutableArray();
    }

    private static Document CreateDocument(string source)
    {
        var workspace = new AdhocWorkspace();
        var projectInfo = ProjectInfo.Create(
            ProjectId.CreateNewId(),
            VersionStamp.Create(),
            "Test",
            "Test",
            LanguageNames.CSharp,
            compilationOptions: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary),
            parseOptions: new CSharpParseOptions(LanguageVersion.Latest),
            metadataReferences: References);
        var project = workspace.AddProject(projectInfo);
        return workspace.AddDocument(project.Id, "Test.cs", SourceText.From(source));
    }

    private static ImmutableArray<MetadataReference> LoadReferences()
    {
        var trustedAssemblies = (string?) AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") ?? string.Empty;
        return trustedAssemblies
            .Split(Path.PathSeparator)
            .Where(IsFrameworkAssembly)
            .Select(path => (MetadataReference) MetadataReference.CreateFromFile(path))
            .ToImmutableArray();
    }

    private static bool IsFrameworkAssembly(string path)
    {
        var name = Path.GetFileName(path);
        return name.StartsWith("System.", StringComparison.Ordinal) || name is "mscorlib.dll" or "netstandard.dll";
    }

    private sealed class TestOptionsProvider : AnalyzerConfigOptionsProvider
    {
        private readonly TestOptions options;

        public TestOptionsProvider(int? maxLineLength)
        {
            options = new TestOptions(maxLineLength);
        }

        public override AnalyzerConfigOptions GlobalOptions => options;

        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree)
        {
            return options;
        }

        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile)
        {
            return options;
        }
    }

    private sealed class TestOptions : AnalyzerConfigOptions
    {
        private readonly int? maxLineLength;

        public TestOptions(int? maxLineLength)
        {
            this.maxLineLength = maxLineLength;
        }

        public override bool TryGetValue(string key, [NotNullWhen(true)] out string? value)
        {
            if (key == "max_line_length" && maxLineLength is not null)
            {
                value = maxLineLength.Value.ToString(CultureInfo.InvariantCulture);
                return true;
            }

            value = null;
            return false;
        }
    }
}
