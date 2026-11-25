using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using XeniaManager.BigScreen.Models;
using XeniaManager.Database.Models.Xbox;

namespace XeniaManager.BigScreen.ViewModels.Modals;

public sealed class XboxDescriptionPickerViewModel : ModalViewModelBase<int?>
{
    public string GameTitle { get; }
    public ObservableCollection<XboxDescriptionChoice> Choices { get; } = [];

    public XboxDescriptionPickerViewModel(string gameTitle, IReadOnlyList<XboxDescription> descriptions)
    {
        GameTitle = gameTitle;
        foreach (XboxDescription description in descriptions)
        {
            Choices.Add(new XboxDescriptionChoice(description));
        }

        if (Choices.Count > 0)
        {
            Choices[0].IsSelected = true;
        }
    }

    public override bool HandleInput(NavigationCommand command)
    {
        switch (command)
        {
            case NavigationCommand.MoveUp:
            case NavigationCommand.MoveLeft:
                MoveSelection(-1);
                return true;
            case NavigationCommand.MoveDown:
            case NavigationCommand.MoveRight:
                MoveSelection(1);
                return true;
            case NavigationCommand.Activate:
                XboxDescriptionChoice? selected = Choices.FirstOrDefault(choice => choice.IsSelected);
                if (selected != null)
                {
                    Close(selected.Description.Id);
                }

                return true;
            case NavigationCommand.Back:
                Close(null);
                return true;
            default:
                return false;
        }
    }

    private void MoveSelection(int delta)
    {
        if (Choices.Count == 0)
        {
            return;
        }

        int current = -1;
        for (int index = 0; index < Choices.Count; index++)
        {
            if (Choices[index].IsSelected)
            {
                current = index;
                break;
            }
        }

        int target = Math.Clamp(current + delta, 0, Choices.Count - 1);
        if (current >= 0)
        {
            Choices[current].IsSelected = false;
        }

        Choices[target].IsSelected = true;
    }
}

public sealed class XboxDescriptionChoice : ObservableObject
{
    private bool _isSelected;

    public XboxDescription Description { get; }

    public string Title
    {
        get
        {
            return Description.Name ?? "Unknown title";
        }
    }

    public string Summary
    {
        get
        {
            return Description.Summary ?? "No summary available.";
        }
    }

    public string IdLabel
    {
        get
        {
            return $"IGDB ID: {Description.Id}";
        }
    }

    public bool IsSelected
    {
        get
        {
            return _isSelected;
        }
        set
        {
            SetProperty(ref _isSelected, value);
        }
    }

    public XboxDescriptionChoice(XboxDescription description)
    {
        Description = description;
    }
}