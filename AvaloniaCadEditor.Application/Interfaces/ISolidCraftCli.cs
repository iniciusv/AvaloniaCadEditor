using System.Threading;
using System.Threading.Tasks;

namespace AvaloniaCadEditor.Application.Interfaces;

/// <summary>
/// O <c>solidcraft-cli</c> instalado, para transformar o script de montagem num projeto <c>.sc</c>. É opcional:
/// sem ele, o export grava só os STEPs e o script, e diz o comando para rodar à mão.
/// </summary>
public interface ISolidCraftCli
{
    /// <summary>Caminho do executável, ou null se não está instalado.</summary>
    string? Locate();

    /// <summary>
    /// Roda <c>solidcraft-cli run script --script-relative --save design</c>: os caminhos do script são
    /// relativos à pasta dele; <paramref name="designPath"/> é absoluto.
    /// </summary>
    Task<SolidCraftCliResult> RunScriptAsync(string scriptPath, string designPath, CancellationToken cancellationToken = default);
}

/// <summary>Saída de uma execução do <c>solidcraft-cli</c>.</summary>
public sealed record SolidCraftCliResult(int ExitCode, string StandardOutput, string StandardError)
{
    public bool Success => ExitCode == 0;
}
