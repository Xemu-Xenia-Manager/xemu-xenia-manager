using System.Threading.Tasks;
using Avalonia.Controls;
using FluentAvalonia.UI.Controls;

namespace XeniaManager.Controls;

public static class XemuGameNameDialog
{
    public static async Task<string?> ShowAsync(string currentName)
    {
        TextBox nameInput = new TextBox
        {
            Text = currentName,
            PlaceholderText = "Game name, Title ID, or tag",
            MinWidth = 420
        };

        StackPanel content = new StackPanel
        {
            Spacing = 8,
            Children =
            {
                new TextBlock
                {
                    Text = "Enter a game name, Title ID, or XDB tag to find the correct game identity."
                },
                nameInput
            }
        };

        FAContentDialog dialog = new FAContentDialog
        {
            Title = "Change Game Name",
            Content = content,
            PrimaryButtonText = "Find Game",
            CloseButtonText = "Cancel",
            DefaultButton = FAContentDialogButton.Primary
        };

        FAContentDialogResult result = await dialog.ShowAsync();
        return result == FAContentDialogResult.Primary
            ? nameInput.Text?.Trim()
            : null;
    }
}