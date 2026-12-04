using System.Globalization;
using System.Windows;
using KeyClick.Core.Configuration;

namespace KeyClick.App.Settings;

/// <summary>
/// Simple WPF settings dialog for editing KeyClick configuration values.
/// </summary>
public partial class SettingsWindow : Window
{
    public SettingsWindow(AppSettings currentSettings)
    {
        InitializeComponent();
        ResultSettings = currentSettings;
        PopulateFields(currentSettings);
    }

    public AppSettings ResultSettings { get; private set; }

    private void PopulateFields(AppSettings settings)
    {
        HotkeyTextBox.Text = settings.Hotkey;
        ContextMenuModeKeyTextBox.Text = settings.ContextMenuModeKey;
        AlphabetTextBox.Text = settings.HintAlphabet;
        MaxCandidatesTextBox.Text = settings.MaxCandidates.ToString(CultureInfo.InvariantCulture);
        ScanTimeoutTextBox.Text = settings.ScanTimeoutMilliseconds.ToString(CultureInfo.InvariantCulture);
        IdleTimeoutTextBox.Text = settings.SessionIdleTimeoutSeconds.ToString(CultureInfo.InvariantCulture);
        RowToleranceTextBox.Text = settings.RowSortTolerancePixels.ToString(CultureInfo.InvariantCulture);
        ShowDebugControlTypeCheckBox.IsChecked = settings.ShowControlTypeInDebug;
        StartWithWindowsCheckBox.IsChecked = settings.StartWithWindows;
    }

    private void OnResetDefaultsClick(object sender, RoutedEventArgs e)
    {
        PopulateFields(new AppSettings());
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        if (!HotkeyGesture.TryParse(HotkeyTextBox.Text, out _))
        {
            MessageBox.Show(
                this,
                "Invalid hotkey format. Use modifier(s) + key, such as Ctrl+Shift+Space or Alt+K.",
                "KeyClick Settings",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        if (!int.TryParse(MaxCandidatesTextBox.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int maxCandidates) ||
            !int.TryParse(ScanTimeoutTextBox.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int scanTimeout) ||
            !int.TryParse(IdleTimeoutTextBox.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int idleTimeout) ||
            !double.TryParse(RowToleranceTextBox.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double rowTolerance))
        {
            MessageBox.Show(
                this,
                "One or more numeric fields contain an invalid number.",
                "KeyClick Settings",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        AppSettings candidate = ResultSettings with
        {
            Hotkey = HotkeyTextBox.Text.Trim(),
            ContextMenuModeKey = ContextMenuModeKeyTextBox.Text.Trim(),
            HintAlphabet = AlphabetTextBox.Text.Trim(),
            MaxCandidates = maxCandidates,
            ScanTimeoutMilliseconds = scanTimeout,
            SessionIdleTimeoutSeconds = idleTimeout,
            RowSortTolerancePixels = rowTolerance,
            ShowControlTypeInDebug = ShowDebugControlTypeCheckBox.IsChecked == true,
            StartWithWindows = StartWithWindowsCheckBox.IsChecked == true
        };

        (AppSettings sanitized, IReadOnlyList<string> warnings) = SettingsValidator.ValidateAndNormalize(candidate);
        if (warnings.Count > 0)
        {
            MessageBox.Show(
                this,
                string.Join(Environment.NewLine, warnings),
                "KeyClick Settings Adjusted",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }

        ResultSettings = sanitized;
        DialogResult = true;
        Close();
    }
}
