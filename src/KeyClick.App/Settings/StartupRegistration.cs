using Microsoft.Win32;

namespace KeyClick.App.Settings;

/// <summary>
/// Manages per-user Windows startup registration in HKCU without requiring admin privileges.
/// </summary>
public static class StartupRegistration
{
    private const string RunSubKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string AppValueName = "KeyClick";

    public static void Apply(bool enabled)
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunSubKeyPath, writable: true);
            if (key is null)
            {
                return;
            }

            if (enabled)
            {
                string? exePath = Environment.ProcessPath;
                if (!string.IsNullOrWhiteSpace(exePath))
                {
                    key.SetValue(AppValueName, $"\"{exePath}\"");
                }
            }
            else
            {
                key.DeleteValue(AppValueName, throwOnMissingValue: false);
            }
        }
        catch
        {
            // Registry policies may restrict startup entries; fail non-fatally.
        }
    }
}
