namespace XeniaManager.BigScreen.Models;

/// <summary>
/// The overlay screens accessible from the dashboard option cards.
/// </summary>
public enum OverlayScreen
{
    /// <summary>
    /// No overlay is open - the dashboard is visible.
    /// </summary>
    None,

    /// <summary>
    /// The game library screen.
    /// </summary>
    Library,

    /// <summary>
    /// The screenshot gallery screen.
    /// </summary>
    Gallery,

    /// <summary>
    /// The dashboard settings screen.
    /// </summary>
    Settings,

    /// <summary>
    /// Xemu game library screen.
    /// </summary>
    XemuLibrary,

    /// <summary>
    /// Xemu settings screen.
    /// </summary>
    XemuSettings,

    /// <summary>
    /// Xemu game details screen (Y on a card).
    /// </summary>
    XemuGameDetails
}