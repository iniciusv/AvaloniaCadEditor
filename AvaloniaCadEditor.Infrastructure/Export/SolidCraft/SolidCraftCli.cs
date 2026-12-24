using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AvaloniaCadEditor.Application.Interfaces;

namespace AvaloniaCadEditor.Infrastructure.Export.SolidCraft;

/// <summary>
/// O <c>solidcraft-cli</c> da máquina: a variável <c>SOLIDCRAFT_CLI</c>, senão o PATH, senão
/// <c>~/.local/bin</c> (onde o instalador do AppImage o deixa).
/// </summary>
public sealed class SolidCraftCli : ISolidCraftCli
{
    public const string EnvironmentVariable = "SOLIDCRAFT_CLI";
    private static readonly string[] Names = OperatingSystem.IsWindows()
        ? ["solidcraft-cli.exe", "solidcraft-cli.cmd"]
        : ["solidcraft-cli"];

    public string? Locate()
    {
        var explicitPath = Environment.GetEnvironmentVariable(EnvironmentVariable);
        if (!string.IsNullOrWhiteSpace(explicitPath))
            return File.Exists(explicitPath) ? explicitPath : null;

        var folders = (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Append(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "bin"));

        return folders.SelectMany(f => Names.Select(n => Path.Combine(f, n))).FirstOrDefault(File.Exists);
    }

    public async Task<SolidCraftCliResult> RunScriptAsync(string scriptPath, string designPath, CancellationToken cancellationToken = default)
    {
        var executable = Locate() ?? throw new InvalidOperationException("solidcraft-cli não encontrado.");
        var start = new ProcessStartInfo(executable)
        {
            WorkingDirectory = Path.GetDirectoryName(Path.GetFullPath(scriptPath)) ?? Environment.CurrentDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (var arg in new[] { "run", Path.GetFullPath(scriptPath), "--script-relative", "--save", Path.GetFullPath(designPath), "--quiet" })
            start.ArgumentList.Add(arg);

        using var process = Process.Start(start) ?? throw new InvalidOperationException($"não deu para iniciar {executable}.");
        var stdout = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var stderr = process.StandardError.ReadToEndAsync(cancellationToken);
        try
        {
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            try { process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
            throw;
        }
        return new SolidCraftCliResult(process.ExitCode, await stdout.ConfigureAwait(false), await stderr.ConfigureAwait(false));
    }
}
