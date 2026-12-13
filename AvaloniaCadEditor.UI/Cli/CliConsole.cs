using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Encodings.Web;
using System.Text.Json;
using AvaloniaCadEditor.Application.Scenes;

namespace AvaloniaCadEditor.UI.Cli;

/// <summary>O que os comandos sem janela (<c>check</c>, <c>list</c>, <c>export</c>) têm em comum.</summary>
internal static class CliConsole
{
    /// <summary>Saída <c>--json</c>: camelCase, acentos legíveis, indentada.</summary>
    public static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    public static void WriteJson<T>(T value)
    {
        Console.Out.WriteLine(JsonSerializer.Serialize(value, Json));
        Console.Out.Flush();
    }

    public static void Write(string text)
    {
        Console.Out.Write(text);
        Console.Out.Flush();
    }

    /// <summary>Carrega a cena da pasta; null (e a mensagem no stderr) se a pasta não é uma cena.</summary>
    public static SceneProject? LoadProject(string folder)
    {
        try
        {
            return SceneProject.Load(folder);
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine(ex.Message);
            return null;
        }
    }

    /// <summary>
    /// O app é WinExe (sem console próprio). Quando chamado de um terminal sem redirecionamento,
    /// anexa ao console de quem chamou para a saída aparecer; com redirecionamento (IAs, scripts),
    /// a saída já vai para o pipe.
    /// </summary>
    public static void AttachToParentConsole()
    {
        if (!OperatingSystem.IsWindows() || Console.IsOutputRedirected)
        {
            return;
        }

        const int AttachParentProcess = -1;
        AttachConsole(AttachParentProcess);
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AttachConsole(int processId);
}
