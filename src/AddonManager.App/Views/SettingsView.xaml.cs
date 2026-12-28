using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using AddonManager.App.ViewModels;

namespace AddonManager.App.Views;

/// <summary>Settings; its DataContext is a <c>SettingsViewModel</c>, set by the window.</summary>
public partial class SettingsView : UserControl
{
    public SettingsView()
    {
        InitializeComponent();
    }

    private void OnSimBriefNameLeft(object sender, RoutedEventArgs e) => SaveSimBriefName((TextBox)sender);

    private void OnSimBriefNameKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
            SaveSimBriefName((TextBox)sender);
    }

    private void SaveSimBriefName(TextBox box) => (DataContext as SettingsViewModel)?.SaveSimBriefNameCommand.Execute(box.Text);
}
