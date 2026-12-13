using AvaloniaCadEditor.Application.Interfaces;
using AvaloniaCadEditor.Domain.Settings;

namespace AvaloniaCadEditor.Harness.Tools.Export;

/// <summary>
/// O que a ferramenta <see cref="ExportStlTool"/> precisa e o harness não tem por conta própria: chega do
/// composition root (a UI), porque gravar arquivo e construir sólidos são da Infrastructure.
/// </summary>
/// <param name="KernelFactory">Um kernel novo a cada exportação: o cache por definição de peça do kernel não
/// separa resoluções, e o kernel das outras ferramentas constrói com a resolução da tela.</param>
/// <param name="Stl">Quem grava o arquivo.</param>
/// <param name="Settings">Os settings de tesselação do usuário (os da tela); a resolução fina parte deles.</param>
/// <param name="OutputFolder">Pasta onde os STLs são gravados. A IA escolhe só os objetos, nunca o caminho.</param>
public sealed record StlExportSetup(
    Func<IGeometryKernel> KernelFactory,
    IStlService Stl,
    Func<TessellationSettings> Settings,
    string OutputFolder)
{
    /// <summary>A pasta padrão: <c>Documentos/AvaloniaCad/STL</c> (na falta de Documentos, a pasta do usuário).</summary>
    public static string DefaultFolder()
    {
        string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        if (string.IsNullOrEmpty(documents))
            documents = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return Path.Combine(documents, "AvaloniaCad", "STL");
    }
}
