using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace BloodrusherLauncher;

internal sealed class RecoveryKeyDialog : Window
{
    private readonly Button confirm;
    private readonly TextBlock status;
    private int seconds = 20;
    private bool confirmed;

    public RecoveryKeyDialog(string key)
    {
        Title = "Recovery Key";
        Width = 520; Height = 330;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ResizeMode = ResizeMode.NoResize;
        WindowStyle = WindowStyle.None;
        ShowInTaskbar = false;
        Background = new SolidColorBrush(Color.FromRgb(16, 13, 19));

        var root = new StackPanel { Margin = new Thickness(28) };
        root.Children.Add(new TextBlock { Text = "ВАЖНО • СОХРАНИТЕ КЛЮЧ", Foreground = Brushes.IndianRed, FontWeight = FontWeights.Bold });
        root.Children.Add(new TextBlock { Text = "Recovery Key", Foreground = Brushes.White, FontSize = 25, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 12, 0, 8) });
        root.Children.Add(new TextBlock { Text = "Ключ понадобится для восстановления аккаунта, если вы потеряете пароль и доступ к основному номеру. После закрытия окна первоначальный ключ повторно не показывается.", Foreground = Brushes.LightGray, TextWrapping = TextWrapping.Wrap, FontSize = 12 });
        var keyBox = new TextBox { Text = key, IsReadOnly = true, FontSize = 15, Padding = new Thickness(10), Margin = new Thickness(0, 14, 0, 8), Background = new SolidColorBrush(Color.FromRgb(35, 27, 34)), Foreground = Brushes.White, BorderBrush = Brushes.IndianRed };
        root.Children.Add(keyBox);
        var copy = new Button { Content = "Скопировать ключ", Padding = new Thickness(10), Background = new SolidColorBrush(Color.FromRgb(55, 27, 37)), Foreground = Brushes.White };
        copy.Click += (_, _) => { Clipboard.SetText(key); status.Text = "Ключ скопирован. Сохраните его в надёжном месте."; };
        root.Children.Add(copy);
        status = new TextBlock { Text = "Подтверждение станет доступно через 20 секунд.", Foreground = Brushes.LightGray, Margin = new Thickness(0, 9, 0, 8) };
        root.Children.Add(status);
        confirm = new Button { Content = "Я сохранил Recovery Key", IsEnabled = false, Padding = new Thickness(12), Background = new SolidColorBrush(Color.FromRgb(132, 29, 48)), Foreground = Brushes.White };
        confirm.Click += (_, _) => { confirmed = true; DialogResult = true; };
        root.Children.Add(confirm);
        Content = root;

        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        timer.Tick += (_, _) =>
        {
            seconds--;
            if (seconds > 0) status.Text = $"Подтверждение станет доступно через {seconds} секунд.";
            else { timer.Stop(); status.Text = "Подтвердите, что сохранили ключ."; confirm.IsEnabled = true; }
        };
        Loaded += (_, _) => timer.Start();
        Closing += (_, e) => { if (!confirmed) e.Cancel = true; };
        Closed += (_, _) => timer.Stop();
    }
}
