using KeyClick.App.Interop;

namespace KeyClick.App.Tray;

/// <summary>
/// Actions selectable from the KeyClick system tray context menu.
/// </summary>
public enum TrayMenuCommand
{
    None = 0,
    TriggerSelection = 1001,
    OpenSettingsDialog = 1002,
    OpenSettingsFile = 1003,
    ReloadSettings = 1004,
    Exit = 1005
}

/// <summary>
/// Builds and displays a Win32 popup context menu for the system tray icon without WinForms dependencies.
/// </summary>
public static class TrayMenu
{
    public static TrayMenuCommand ShowContextMenu(nint ownerHwnd, string activeHotkeyText)
    {
        nint hMenu = NativeMethods.CreatePopupMenu();
        if (hMenu == 0)
        {
            return TrayMenuCommand.None;
        }

        try
        {
            NativeMethods.AppendMenu(hMenu, NativeMethods.MfString, (nuint)TrayMenuCommand.TriggerSelection, $"Select Hints ({activeHotkeyText})");
            NativeMethods.AppendMenu(hMenu, NativeMethods.MfSeparator, 0, null);
            NativeMethods.AppendMenu(hMenu, NativeMethods.MfString, (nuint)TrayMenuCommand.OpenSettingsDialog, "Settings...");
            NativeMethods.AppendMenu(hMenu, NativeMethods.MfString, (nuint)TrayMenuCommand.OpenSettingsFile, "Open settings.json");
            NativeMethods.AppendMenu(hMenu, NativeMethods.MfString, (nuint)TrayMenuCommand.ReloadSettings, "Reload settings");
            NativeMethods.AppendMenu(hMenu, NativeMethods.MfSeparator, 0, null);
            NativeMethods.AppendMenu(hMenu, NativeMethods.MfString, (nuint)TrayMenuCommand.Exit, "Exit");

            NativeMethods.GetCursorPos(out NativeMethods.POINT pt);
            NativeMethods.SetForegroundWindow(ownerHwnd);

            int cmd = NativeMethods.TrackPopupMenuEx(
                hMenu,
                NativeMethods.TpmRightButton | NativeMethods.TpmReturnCmd | NativeMethods.TpmBottomAlign,
                pt.X,
                pt.Y,
                ownerHwnd,
                0);

            NativeMethods.PostMessage(ownerHwnd, NativeMethods.WmNull, 0, 0);
            return Enum.IsDefined(typeof(TrayMenuCommand), cmd)
                ? (TrayMenuCommand)cmd
                : TrayMenuCommand.None;
        }
        finally
        {
            NativeMethods.DestroyMenu(hMenu);
        }
    }
}
