using System.Windows;
using System.Windows.Controls;

namespace KeyClick.TestHarness;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
    }

    private void OnButtonClick(object sender, RoutedEventArgs e)
    {
        StatusText.Text = "ButtonInvoked";
    }

    private void OnHyperlinkClick(object sender, RoutedEventArgs e)
    {
        StatusText.Text = "HyperlinkInvoked";
    }

    private void OnCheckBoxChanged(object sender, RoutedEventArgs e)
    {
        StatusText.Text = ActionCheckBox.IsChecked == true ? "CheckBoxChecked" : "CheckBoxUnchecked";
    }

    private void OnRadioChecked(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton rb)
        {
            StatusText.Text = $"RadioSelected:{rb.Content}";
        }
    }

    private void OnTextBoxGotFocus(object sender, RoutedEventArgs e)
    {
        StatusText.Text = "TextBoxFocused";
    }

    private void OnListSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ActionListBox.SelectedItem is ListBoxItem item)
        {
            StatusText.Text = $"ListSelected:{item.Content}";
        }
    }

    private void OnActionContextMenuOpened(object sender, RoutedEventArgs e)
    {
        StatusText.Text = "ContextMenuOpened";
    }

    private void OnContextMenuActionClick(object sender, RoutedEventArgs e)
    {
        StatusText.Text = "ContextMenuActionInvoked";
    }
}
