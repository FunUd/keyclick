using System.Diagnostics;
using System.Windows;
using KeyClick.App.Input;
using KeyClick.App.Ipc;
using KeyClick.App.Overlay;
using KeyClick.App.Session;
using KeyClick.App.Settings;
using KeyClick.App.Tray;
using KeyClick.Core.Configuration;
using KeyClick.Core.Hint;
using KeyClick.Core.Input;

namespace KeyClick.App;

/// <summary>
/// Application composition root managing single-instance lock, tray icon, settings, and session lifecycle.
/// </summary>
public partial class App : Application
{
    private const string SingleInstanceMutexName = @"Local\KeyClick.SingleInstance.Mutex";

    private Mutex? _instanceMutex;
    private ISettingsStore? _settingsStore;
    private AppSettings _settings = new();
    private NamedPipeAutomationClient? _automationClient;
    private InputThreadHost? _inputHost;
    private OverlayWindow? _overlayWindow;
    private TrayIconManager? _trayIcon;
    private SessionController? _sessionController;
    private SettingsWindow? _openSettingsWindow;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _instanceMutex = new Mutex(initiallyOwned: true, SingleInstanceMutexName, out bool createdNew);
        if (!createdNew)
        {
            MessageBox.Show(
                "KeyClick is already running in the system tray.",
                "KeyClick",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            Shutdown();
            return;
        }

        _settingsStore = new SettingsStore();
        SettingsLoadResult loadResult = _settingsStore.Load();
        _settings = loadResult.Settings;

        _automationClient = new NamedPipeAutomationClient();
        _inputHost = new InputThreadHost(new KeyInputParser(_settings.ContextMenuModeKey));
        _overlayWindow = new OverlayWindow();
        _trayIcon = new TrayIconManager();
        _trayIcon.UpdateTooltip(_settings.Hotkey);
        _trayIcon.CommandSelected += OnTrayCommandSelected;

        _sessionController = new SessionController(
            Dispatcher,
            _automationClient,
            _inputHost,
            _overlayWindow,
            new CandidateSorter(),
            new HintGenerator(),
            new HintMatcher(),
            _settings);

        _sessionController.StatusNotificationRequested += (title, message, isWarning) =>
        {
            _trayIcon?.ShowNotification(
                title,
                message,
                isWarning ? TrayNotificationKind.Warning : TrayNotificationKind.Info);
        };

        StartupRegistration.Apply(_settings.StartWithWindows);

        if (loadResult.RecoveredFromCorruption || loadResult.Warnings.Count > 0)
        {
            _trayIcon.ShowNotification(
                "KeyClick Settings",
                string.Join(" ", loadResult.Warnings),
                TrayNotificationKind.Warning);
        }

        await ApplyHotkeyAsync(_settings.Hotkey).ConfigureAwait(true);
    }

    private async Task ApplyHotkeyAsync(string hotkeyText)
    {
        if (_inputHost is null)
        {
            return;
        }

        HotkeyGesture gesture = HotkeyGesture.TryParse(hotkeyText, out HotkeyGesture parsed)
            ? parsed
            : HotkeyGesture.Default;

        (bool success, string? error) = await _inputHost.RegisterHotkeyAsync(gesture).ConfigureAwait(true);
        if (!success)
        {
            _trayIcon?.ShowNotification(
                "Hotkey Conflict",
                error ?? "Failed to register activation hotkey. Change it from Settings in the tray menu.",
                TrayNotificationKind.Warning);
        }
    }

    private void OnTrayCommandSelected(TrayMenuCommand command)
    {
        switch (command)
        {
            case TrayMenuCommand.TriggerSelection:
                _sessionController?.TriggerSelectionSession();
                break;

            case TrayMenuCommand.OpenSettingsDialog:
                OpenSettingsDialog();
                break;

            case TrayMenuCommand.OpenSettingsFile:
                OpenSettingsFileInEditor();
                break;

            case TrayMenuCommand.ReloadSettings:
                _ = ReloadSettingsAsync();
                break;

            case TrayMenuCommand.Exit:
                Shutdown();
                break;
        }
    }

    private void OpenSettingsDialog()
    {
        if (_openSettingsWindow is not null)
        {
            _openSettingsWindow.Activate();
            return;
        }

        _sessionController?.CancelActiveSession();
        SettingsWindow window = new(_settings);
        _openSettingsWindow = window;
        bool? saved = window.ShowDialog();
        _openSettingsWindow = null;

        if (saved == true)
        {
            _ = ApplyNewSettingsAsync(window.ResultSettings, persist: true);
        }
    }

    private void OpenSettingsFileInEditor()
    {
        if (_settingsStore is null)
        {
            return;
        }

        try
        {
            if (!System.IO.File.Exists(_settingsStore.SettingsFilePath))
            {
                _settingsStore.Save(_settings);
            }

            Process.Start(new ProcessStartInfo(_settingsStore.SettingsFilePath)
            {
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            _trayIcon?.ShowNotification("Open Settings Failed", ex.Message, TrayNotificationKind.Error);
        }
    }

    private async Task ReloadSettingsAsync()
    {
        if (_settingsStore is null)
        {
            return;
        }

        SettingsLoadResult loaded = _settingsStore.Load();
        await ApplyNewSettingsAsync(loaded.Settings, persist: false).ConfigureAwait(true);

        if (loaded.RecoveredFromCorruption || loaded.Warnings.Count > 0)
        {
            _trayIcon?.ShowNotification("KeyClick Settings", string.Join(" ", loaded.Warnings), TrayNotificationKind.Warning);
        }
        else
        {
            _trayIcon?.ShowNotification("KeyClick", "Settings reloaded.", TrayNotificationKind.Info);
        }
    }

    private async Task ApplyNewSettingsAsync(AppSettings updated, bool persist)
    {
        _settings = updated;
        if (persist)
        {
            _settingsStore?.Save(updated);
        }

        _sessionController?.UpdateSettings(updated);
        _inputHost?.UpdateContextMenuModeKey(updated.ContextMenuModeKey);
        _trayIcon?.UpdateTooltip(updated.Hotkey);
        StartupRegistration.Apply(updated.StartWithWindows);
        await ApplyHotkeyAsync(updated.Hotkey).ConfigureAwait(true);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _sessionController?.Dispose();
        _trayIcon?.Dispose();
        _inputHost?.Dispose();
        _overlayWindow?.Close();
        _automationClient?.Dispose();

        if (_instanceMutex is not null)
        {
            try
            {
                _instanceMutex.ReleaseMutex();
            }
            catch (ApplicationException)
            {
            }

            _instanceMutex.Dispose();
        }

        base.OnExit(e);
    }
}
