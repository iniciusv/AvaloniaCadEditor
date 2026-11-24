using System.Runtime.CompilerServices;
using FluentAssertions;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace AvaloniaCadEditor.Tests.Architecture;

/// <summary>
/// Um lambda <c>async</c> no construtor de <c>Action</c> do <c>RelayCommand</c> vira <c>async void</c>: a
/// exceção que escapa dele derruba o app. Trabalho assíncrono vai pelo construtor com tratador de erro.
/// </summary>
public class AsyncCommandTests
{
    [Fact]
    public void LambdaAsyncNoRelayCommand_SempreTemTratadorDeErro()
    {
        string ui = Path.Combine(RepoRoot(), "AvaloniaCadEditor.UI");
        var offenders = new List<string>();

        foreach (var file in Directory.EnumerateFiles(ui, "*.cs", SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(ui, file).Replace('\\', '/');
            if (relative.StartsWith("bin/") || relative.StartsWith("obj/")) continue;

            var root = CSharpSyntaxTree.ParseText(File.ReadAllText(file)).GetRoot();
            foreach (var creation in root.DescendantNodes().OfType<BaseObjectCreationExpressionSyntax>())
            {
                if (creation is ObjectCreationExpressionSyntax { Type: var type } && type.ToString() != "RelayCommand") continue;
                var args = creation.ArgumentList?.Arguments;
                if (args is not { Count: > 0 } list) continue;
                if (list[0].Expression is not AnonymousFunctionExpressionSyntax { AsyncKeyword.RawKind: > 0 }) continue;

                // Sem segundo argumento, ou com um lambda sem parâmetro (o canExecute): é o construtor de Action.
                bool hasHandler = list.Count > 1 && list[1].Expression is not ParenthesizedLambdaExpressionSyntax { ParameterList.Parameters.Count: 0 };
                if (!hasHandler)
                {
                    int line = creation.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                    offenders.Add($"{relative}:{line}");
                }
            }
        }

        offenders.Should().BeEmpty("use new RelayCommand(trabalhoAsync, onError, canExecute) para trabalho assíncrono");
    }

    private static string RepoRoot([CallerFilePath] string file = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(file)!, "..", ".."));
}
