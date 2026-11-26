using Avalonia.Media;

namespace XeniaManager.BigScreen.ViewModels.Items;

public sealed class XemuCompatibilityCountViewModel(string status, int count)
{
    public string Status { get; } = status;

    public int Count { get; } = count;

    public IBrush Brush { get; } = XemuCardViewModel.CompatibilityBrushFor(status);
}