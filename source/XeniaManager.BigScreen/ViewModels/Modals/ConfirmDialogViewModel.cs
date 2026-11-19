using Avalonia.Media.Imaging;
using XeniaManager.BigScreen.Models;
using XeniaManager.Logging;

namespace XeniaManager.BigScreen.ViewModels.Modals;

/// <summary>
/// Yes/No confirmation modal. A = Yes, B = No.
/// Optionally shows an icon and a multi-line subtitle above the message
/// (e.g. game identity for rename confirmation).
/// </summary>
public class ConfirmDialogViewModel : ModalViewModelBase<bool>
{
    public string Message { get; }
    public string? Subtitle { get; }
    public Bitmap? Icon { get; }

    public bool HasSubtitle
    {
        get
        {
            return !string.IsNullOrEmpty(Subtitle);
        }
    }

    public bool HasIcon
    {
        get
        {
            return Icon != null;
        }
    }

    public ConfirmDialogViewModel(string message, string? subtitle = null, Bitmap? icon = null)
    {
        Message = message;
        Subtitle = subtitle;
        Icon = icon;
    }

    public override bool HandleInput(NavigationCommand command)
    {
        switch (command)
        {
            case NavigationCommand.Activate: // A = Yes
                Logger.Info<ConfirmDialogViewModel>($"Confirm: Yes - '{Message}'");
                Close(true);
                return true;
            case NavigationCommand.Back: // B = No
                Logger.Info<ConfirmDialogViewModel>($"Confirm: No - '{Message}'");
                Close(false);
                return true;
            default:
                return true;
        }
    }
}