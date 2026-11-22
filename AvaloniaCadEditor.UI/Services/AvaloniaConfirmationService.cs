using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using AvaloniaCadEditor.Application.Interfaces;

namespace AvaloniaCadEditor.UI.Services;

/// <summary>Janela modal com uma mensagem e dois botões, sobre a janela principal.</summary>
public class AvaloniaConfirmationService : IConfirmationService
{
    private readonly Window _owner;

    public AvaloniaConfirmationService(Window owner)
    {
        _owner = owner;
    }

    public async Task<bool> ConfirmAsync(string title, string message, string confirm, string cancel)
    {
        var dialog = new Window
        {
            Title = title,
            Width = 420,
            SizeToContent = SizeToContent.Height,
            CanResize = false,
            ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = new SolidColorBrush(Color.Parse("#252526")),
        };

        var confirmButton = new Button
        {
            Content = confirm,
            Background = new SolidColorBrush(Color.Parse("#C0504D")),
            Foreground = Brushes.White,
            Padding = new Thickness(12, 5),
        };
        var cancelButton = new Button { Content = cancel, Padding = new Thickness(12, 5), IsDefault = true, IsCancel = true };
        confirmButton.Click += (_, _) => dialog.Close(true);
        cancelButton.Click += (_, _) => dialog.Close(false);

        dialog.Content = new StackPanel
        {
            Margin = new Thickness(16),
            Spacing = 16,
            Children =
            {
                new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap, Foreground = new SolidColorBrush(Color.Parse("#D4D4D4")) },
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Spacing = 8,
                    Children = { cancelButton, confirmButton },
                },
            },
        };

        return await dialog.ShowDialog<bool>(_owner);
    }
}
