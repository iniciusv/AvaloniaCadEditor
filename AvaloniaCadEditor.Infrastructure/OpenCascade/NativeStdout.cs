using System;
using System.Runtime.InteropServices;

namespace AvaloniaCadEditor.Infrastructure.OpenCascade;

/// <summary>
/// Cala a saída padrão do código nativo durante uma chamada. O tradutor STEP do OCCT escreve as estatísticas
/// da transferência direto no stdout do processo (fora do <see cref="Console"/>), o que sujaria a saída da
/// linha de comando, e a <c>--json</c> deixaria de ser JSON. Em Linux e macOS troca o descritor 1 por
/// <c>/dev/null</c> e o devolve depois; no Windows não faz nada.
/// </summary>
internal static class NativeStdout
{
    private const int StdoutFd = 1;
    private const int WriteOnly = 1; // O_WRONLY

    public static T Silenced<T>(Func<T> action)
    {
        if (OperatingSystem.IsWindows()) return action();

        Console.Out.Flush();
        fflush(IntPtr.Zero);
        int saved = dup(StdoutFd);
        int devNull = saved < 0 ? -1 : open("/dev/null", WriteOnly);
        if (devNull < 0)
        {
            if (saved >= 0) close(saved);
            return action();
        }

        dup2(devNull, StdoutFd);
        close(devNull);
        try
        {
            return action();
        }
        finally
        {
            fflush(IntPtr.Zero);
            dup2(saved, StdoutFd);
            close(saved);
        }
    }

    [DllImport("libc", SetLastError = true)] private static extern int dup(int fd);
    [DllImport("libc", SetLastError = true)] private static extern int dup2(int fd, int fd2);
    [DllImport("libc", SetLastError = true)] private static extern int close(int fd);
    [DllImport("libc", SetLastError = true, CharSet = CharSet.Ansi)] private static extern int open(string path, int flags);
    [DllImport("libc")] private static extern int fflush(IntPtr stream);
}
