using Avalonia.Controls;

namespace XeniaManager.BigScreen.Controls.Cards;

public partial class XemuGameInfoPanel : UserControl
{
    public XemuGameInfoPanel()
    {
        InitializeComponent();
    }

    public void ScrollLine(int delta)
    {
        if (delta > 0)
        {
            SvGameInfo.LineDown();
        }
        else
        {
            SvGameInfo.LineUp();
        }
    }
}