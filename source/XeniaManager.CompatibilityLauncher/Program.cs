using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace XeniaManager.CompatibilityLauncher;

internal static class Program
{
    private const uint MessageBoxError = 0x10;

    [DllImport("user32.dll", EntryPoint = "MessageBoxW", CharSet = CharSet.Unicode)]
    private static extern int ShowMessageBox(nint windowHandle, string message, string title, uint type);

    private static int Main(string[] args)
    {
        string? launcherPath = Environment.ProcessPath;
        string? launcherName = launcherPath is null ? null : Path.GetFileName(launcherPath);
        string? targetName = launcherName switch
        {
            "XeniaManager.exe" => "xemu-xenia-manager.exe",
            "XeniaManager.BigScreen.exe" => "xemu-xenia-manager-bigscreen.exe",
            _ => null
        };

        if (targetName is null)
        {
            ShowMessageBox(0, "This compatibility launcher was started with an unknown filename.", "Xemu Xenia Manager", MessageBoxError);
            return 1;
        }

        string targetPath = Path.Combine(AppContext.BaseDirectory, targetName);
        if (!File.Exists(targetPath))
        {
            ShowMessageBox(0, $"Could not find {targetName} next to this compatibility launcher.", "Xemu Xenia Manager", MessageBoxError);
            return 1;
        }

        ProcessStartInfo startInfo = new ProcessStartInfo(targetPath)
        {
            WorkingDirectory = AppContext.BaseDirectory,
            UseShellExecute = false
        };

        foreach (string argument in args)
        {
            startInfo.ArgumentList.Add(argument);
        }

        try
        {
            Process.Start(startInfo)?.Dispose();
            return 0;
        }
        catch (Win32Exception ex)
        {
            ShowMessageBox(0, $"Could not start {targetName}: {ex.Message}", "Xemu Xenia Manager", MessageBoxError);
            return 1;
        }
        catch (InvalidOperationException ex)
        {
            ShowMessageBox(0, $"Could not start {targetName}: {ex.Message}", "Xemu Xenia Manager", MessageBoxError);
            return 1;
        }
    }
}