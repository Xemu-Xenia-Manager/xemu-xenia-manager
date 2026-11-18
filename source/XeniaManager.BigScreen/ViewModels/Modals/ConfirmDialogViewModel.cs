using System;
using XeniaManager.BigScreen.Models;
using XeniaManager.Logging;

namespace XeniaManager.BigScreen.ViewModels.Modals;

/// <summary>
/// Simple Yes/No confirmation modal. A = Yes, B = No.
/// </summary>
public class ConfirmDialogViewModel : ModalViewModelBase<bool>
{
    public string Message { get; }

    public ConfirmDialogViewModel(string message)
    {
        Message = message;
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