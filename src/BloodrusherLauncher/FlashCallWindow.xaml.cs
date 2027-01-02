using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Input;

namespace BloodrusherLauncher;

public partial class FlashCallWindow : Window
{
    private readonly Func<CancellationToken, Task<bool>> checkStatus;
    private readonly CancellationTokenSource lifetime = new();
    private readonly int expiresIn;

    public FlashCallWindow(string callNumber, int expiresIn, Func<CancellationToken, Task<bool>> checkStatus)
    {
        InitializeComponent();
        CallNumberText.Text = FormatCallNumber(callNumber);
        this.expiresIn = Math.Clamp(expiresIn, 1, 900);
        this.checkStatus = checkStatus;
        Loaded += OnLoaded;
        Closed += (_, _) => lifetime.Cancel();
    }

    private static string FormatCallNumber(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return "Номер не указан";

        var digits = new string(value.Where(char.IsDigit).ToArray());

        // Russian national number: +7 (XXX) XXX-XX-XX.
        if (digits.Length == 11 && digits[0] == '7')
            return $"+7 {digits.Substring(1, 3)} {digits.Substring(4, 3)}-{digits.Substring(7, 2)}-{digits.Substring(9, 2)}";

        // Do not apply a Russian mask to international numbers.
        return value.Trim();
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        var clock = Stopwatch.StartNew();
        try
        {
            while (!lifetime.IsCancellationRequested)
            {
                var remaining = expiresIn - (int)clock.Elapsed.TotalSeconds;
                if (remaining <= 0)
                {
                    StatusText.Text = "Время подтверждения истекло.";
                    DialogResult = false;
                    return;
                }

                CountdownText.Text = $"{remaining / 60:00}:{remaining % 60:00}";
                if (await checkStatus(lifetime.Token))
                {
                    StatusText.Text = "Звонок подтверждён. Завершаем регистрацию…";
                    DialogResult = true;
                    return;
                }

                await Task.Delay(TimeSpan.FromSeconds(2), lifetime.Token);
            }
        }
        catch (OperationCanceledException) { }
        catch
        {
            if (IsLoaded)
                StatusText.Text = "Связь с сервером временно потеряна. Продолжаем ожидание…";
        }
    }
}