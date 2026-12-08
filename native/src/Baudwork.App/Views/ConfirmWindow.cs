using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Baudwork.App.Views;

public static class ConfirmWindow
{
    public static async Task<bool> ShowAsync(Window owner, string message)
    {
        var window = new Window
        {
            Title = "Confirm transmission",
            Width = 430,
            Height = 190,
            MinWidth = 360,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            CanResize = false,
            Background = new SolidColorBrush(Color.Parse("#0C1118")),
        };
        var yes = Ui.B("Transmit", () => window.Close(true), "tx");
        var cancel = Ui.B("Cancel", () => window.Close(false));
        var content = Ui.V(14,
            Ui.T("Transmit now?", "h2"),
            Ui.T(message, "lede"),
            Ui.H(8, yes, cancel));
        content.Margin = new Thickness(22);
        window.Content = content;
        return await window.ShowDialog<bool>(owner);
    }
}
