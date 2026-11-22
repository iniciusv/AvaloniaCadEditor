using System.Threading.Tasks;

namespace AvaloniaCadEditor.Application.Interfaces;

/// <summary>
/// Pergunta sim/não ao usuário antes de uma ação que perde trabalho (ex.: descartar a cena virtual).
/// </summary>
public interface IConfirmationService
{
    /// <returns>True se o usuário escolheu <paramref name="confirm"/>; false em <paramref name="cancel"/> ou ao fechar.</returns>
    Task<bool> ConfirmAsync(string title, string message, string confirm, string cancel);
}
