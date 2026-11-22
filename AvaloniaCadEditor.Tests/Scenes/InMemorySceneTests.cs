using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AvaloniaCadEditor.Application.Interfaces;
using AvaloniaCadEditor.Application.Scenes;
using AvaloniaCadEditor.Application.Services;
using AvaloniaCadEditor.Infrastructure.OpenCascade;
using AvaloniaCadEditor.UI.ViewModels;
using FluentAssertions;
using Moq;
using Xunit;

namespace AvaloniaCadEditor.Tests.Scenes;

/// <summary>
/// A cena virtual: a do app quando nenhuma pasta foi aberta. Tem arquivos como uma pasta, mas só na memória;
/// sair dela com mudanças pergunta antes, e "Salvar cena em pasta…" a grava.
/// </summary>
public class InMemorySceneTests
{
    private const string Box = "AddFeature(new BoxFeature(Point3D.Origin, 10, 10, 10) { Name = \"caixa\" });\n";

    private sealed class FakeConfirmation : IConfirmationService
    {
        public bool Answer { get; set; }
        public int Asked { get; private set; }

        public Task<bool> ConfirmAsync(string title, string message, string confirm, string cancel)
        {
            Asked++;
            return Task.FromResult(Answer);
        }
    }

    private static CadViewModel CreateViewModel(IConfirmationService? confirmation = null)
    {
        var vm = TestUtils.CreateCadViewModel(
            new Mock<AvaloniaCadEditor.Domain.Interfaces.IGeometryEngine>().Object,
            new Mock<IOSnapService>().Object,
            null,
            new PureMathGeometryKernel());
        if (confirmation != null)
        {
            vm.ScriptEditor = new SceneScriptViewModel(vm, new AvaloniaCadEditor.Infrastructure.Scripting.RoslynSceneEvaluator(), null,
                lastSceneProvider: new TestUtils.InMemoryLastSceneProvider(), confirmationService: confirmation);
        }
        return vm;
    }

    [Fact]
    public void SemPasta_OAppComecaNumaCenaVirtualComCenaCsVazio()
    {
        var vm = CreateViewModel();

        vm.ScriptEditor.IsSceneOnDisk.Should().BeFalse();
        vm.ScriptEditor.Project.IsInMemory.Should().BeTrue();
        vm.ScriptEditor.ProjectName.Should().Be(SceneProject.InMemoryDefaultName);
        vm.ScriptEditor.ProjectFiles.Should().Equal("Cena.cs");
        vm.ScriptEditor.ActiveFile.Should().Be("Cena.cs");
        vm.ScriptEditor.GeneratedCSharpCode.Should().BeEmpty();
        vm.ScriptEditor.HasInMemoryChanges.Should().BeFalse();
    }

    [Fact]
    public async Task CriarArquivo_NaCenaVirtual_FicaSoNaMemoria()
    {
        var vm = CreateViewModel();
        vm.ScriptEditor.NewFileName = "Suporte";

        await vm.ScriptEditor.CreateFileAsync();

        vm.ScriptEditor.ProjectFiles.Should().Equal("Cena.cs", "Pecas/Suporte.cs");
        vm.ScriptEditor.ActiveFile.Should().Be("Pecas/Suporte.cs");
        vm.ScriptEditor.GeneratedCSharpCode.Should().Contain("public sealed record Suporte(");
        vm.ScriptEditor.HasErrors.Should().BeFalse(vm.ScriptEditor.ErrorSummary);
        vm.ScriptEditor.HasInMemoryChanges.Should().BeTrue();
        Directory.Exists(vm.ScriptEditor.Project.RootPath).Should().BeFalse("a cena virtual não tem pasta");

        vm.ScriptEditor.NewFileName = "Suporte";
        await vm.ScriptEditor.CreateFileAsync();
        vm.StatusText.Should().Contain("já existe");
    }

    [Fact]
    public async Task Executar_NaCenaVirtual_UsaOsArquivosDaMemoria_ESelecionarLevaAoArquivo()
    {
        var vm = CreateViewModel();
        vm.ScriptEditor.GeneratedCSharpCode = Box;

        await vm.ScriptEditor.RunCodeAsync();

        vm.ScriptEditor.HasErrors.Should().BeFalse(vm.ScriptEditor.ErrorSummary);
        vm.Sketch.Features.Should().ContainSingle(f => f.Name == "caixa");
        vm.StatusText.Should().Contain(SceneProject.InMemoryDefaultName);
        vm.ScriptEditor.HasInMemoryChanges.Should().BeTrue();
    }

    [Fact]
    public async Task AbrirPasta_ComMudancasNaCenaVirtual_PerguntaAntes_ECancelarNaoTrocaNada()
    {
        var confirmation = new FakeConfirmation { Answer = false };
        var vm = CreateViewModel(confirmation);
        vm.ScriptEditor.GeneratedCSharpCode = Box;
        using var folder = new SceneTestFolder();
        folder.CreateScene();

        await vm.ScriptEditor.OpenProjectAsync(folder.Root);

        confirmation.Asked.Should().Be(1);
        vm.ScriptEditor.IsSceneOnDisk.Should().BeFalse();
        vm.ScriptEditor.GeneratedCSharpCode.Should().Be(Box);

        confirmation.Answer = true;
        await vm.ScriptEditor.OpenProjectAsync(folder.Root);

        confirmation.Asked.Should().Be(2);
        vm.ScriptEditor.IsSceneOnDisk.Should().BeTrue();
        vm.ScriptEditor.ProjectFiles.Should().Contain("Pecas/Medidas.cs");
    }

    [Fact]
    public async Task AbrirPasta_SemMudancasNaCenaVirtual_NaoPergunta()
    {
        var confirmation = new FakeConfirmation { Answer = false };
        var vm = CreateViewModel(confirmation);
        using var folder = new SceneTestFolder();
        folder.CreateScene();

        await vm.ScriptEditor.OpenProjectAsync(folder.Root);

        confirmation.Asked.Should().Be(0);
        vm.ScriptEditor.IsSceneOnDisk.Should().BeTrue();
        (await vm.ScriptEditor.ConfirmDiscardInMemoryAsync()).Should().BeTrue("cena em disco não tem o que perder");
    }

    [Fact]
    public async Task SalvarEmPasta_GravaOsArquivosDaCenaVirtual_EPassaATrabalharNaPasta()
    {
        var vm = CreateViewModel();
        vm.ScriptEditor.NewFileName = "Suporte";
        await vm.ScriptEditor.CreateFileAsync();
        vm.ScriptEditor.ActiveFile = "Cena.cs";
        vm.ScriptEditor.GeneratedCSharpCode = "Add(new Suporte(), name: \"suporte\");\n";
        using var folder = new SceneTestFolder();

        await vm.ScriptEditor.SaveSceneToFolderAsync(folder.Root);

        vm.ScriptEditor.IsSceneOnDisk.Should().BeTrue();
        vm.ScriptEditor.HasInMemoryChanges.Should().BeFalse();
        File.ReadAllText(folder.FullPath("Cena.cs")).Should().Contain("Add(new Suporte(), name: \"suporte\");");
        File.ReadAllText(folder.FullPath("Pecas/Suporte.cs")).Should().Contain("public sealed record Suporte(");
        Directory.GetFiles(folder.Root, "*.csproj").Should().ContainSingle();
        File.Exists(folder.FullPath("Pecas/Medidas.cs")).Should().BeFalse("o exemplo da Nova cena não entra");
        vm.ScriptEditor.HasErrors.Should().BeFalse(vm.ScriptEditor.ErrorSummary);
        vm.Sketch.Features.Should().ContainSingle(f => f.Name == "suporte");
    }

    [Fact]
    public async Task FecharPasta_VoltaParaUmaCenaVirtualVazia()
    {
        var vm = CreateViewModel();
        using var folder = new SceneTestFolder();
        folder.CreateScene();
        await vm.ScriptEditor.OpenProjectAsync(folder.Root);

        vm.ScriptEditor.CloseProject();

        vm.ScriptEditor.IsSceneOnDisk.Should().BeFalse();
        vm.ScriptEditor.ProjectFiles.Should().Equal("Cena.cs");
        vm.ScriptEditor.GeneratedCSharpCode.Should().BeEmpty();
    }

    [Fact]
    public void SceneProjectInMemory_NaoTemDisco()
    {
        var project = SceneProject.InMemory();

        project.IsInMemory.Should().BeTrue();
        project.ReadDocuments().Should().BeEmpty();
        project.GetProjectReferences().Should().BeEmpty();
        project.ToRelativePath("Pecas/X.cs").Should().Be("Pecas/X.cs");
        FluentActions.Invoking(() => project.ToFullPath("Cena.cs")).Should().Throw<InvalidOperationException>();
    }

    [Theory]
    [InlineData("Suporte", "Pecas/Suporte.cs", "Suporte")]
    [InlineData("Pecas/suporte-lateral.cs", "Pecas/suporte-lateral.cs", "SuporteLateral")]
    [InlineData("Outras/Pino", "Outras/Pino.cs", "Pino")]
    public void PartFile_NormalizaONomeSemTocarNoDisco(string requested, string path, string typeName)
    {
        var file = SceneProjectTemplate.PartFile(SceneProject.InMemory(), requested);

        file.FilePath.Should().Be(path);
        file.Text.Should().Contain($"public sealed record {typeName}(");
    }

    [Theory]
    [InlineData("")]
    [InlineData("bin/X")]
    [InlineData("../Fora")]
    public void PartFile_NomeInvalido_Recusa(string requested)
    {
        FluentActions.Invoking(() => SceneProjectTemplate.PartFile(SceneProject.InMemory(), requested))
            .Should().Throw<InvalidOperationException>();
    }
}
