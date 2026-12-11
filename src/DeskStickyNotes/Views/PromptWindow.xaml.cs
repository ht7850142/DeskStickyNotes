using System.Windows;
using DeskStickyNotes.Services;

namespace DeskStickyNotes.Views;

internal partial class PromptWindow : Window
{
    internal PromptWindow(Window? owner, string heading, string message, bool confirmDelete = false)
    {
        InitializeComponent();
        if (owner?.IsVisible == true) Owner = owner;
        else WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Heading.Text = heading;
        Message.Text = message;
        Accept.Content = LocalizationService.Get(confirmDelete ? "TipDeleteNote" : "ButtonClose");
        Cancel.Visibility = confirmDelete ? Visibility.Visible : Visibility.Collapsed;
        Cancel.IsDefault = confirmDelete;
        Accept.IsDefault = !confirmDelete;
        Accept.IsCancel = !confirmDelete;
        if (confirmDelete)
        {
            Accept.Style = (Style)FindResource("DeleteButtonStyle");
            Accept.Margin = new Thickness(8, 0, 0, 0);
        }
        Loaded += (_, _) => (confirmDelete ? Cancel : Accept).Focus();
    }

    public static void ShowMessage(Window? owner, string heading, string message) =>
        new PromptWindow(owner, heading, message).ShowDialog();

    private void Accept_Click(object sender, RoutedEventArgs e) => DialogResult = true;
}
