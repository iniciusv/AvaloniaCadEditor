using System.Collections.Generic;
using Avalonia.Controls;
using AvaloniaCadEditor.UI.Resources;
using AvaloniaCadEditor.UI.ViewModels;
using static AvaloniaCadEditor.UI.Controls.Input.ContextMenus.ViewportMenuItems;

namespace AvaloniaCadEditor.UI.Controls.Input.ContextMenus;

/// <summary>
/// Menu do botão direito sobre uma peça na viewport: "Enviar para a biblioteca", o mesmo da árvore
/// (<see cref="ModelTreeViewModel.SendPartToLibraryRequested"/>). Sem peça sob o cursor, nenhum item.
/// </summary>
internal static class LibraryContextMenuBuilder
{
    public static List<Control> Build(CadViewModel vm, string? partTypeName, System.Action requestRender)
    {
        if (partTypeName == null) return new List<Control>();

        return new List<Control>
        {
            Action(Strings.SendToLibraryMenu, () => vm.ModelTree.RequestSendToLibrary(partTypeName), requestRender),
        };
    }
}
