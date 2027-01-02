using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace BloodrusherLauncher;

internal sealed class AccountMenuController
{
    private readonly MainWindow window;
    private readonly Button anchor;
    private readonly Popup popup;
    private readonly TextBlock username;
    private readonly Button logoutButton;
    private readonly BloodrusherApiClient api = new();
    private bool logoutInProgress;

    private AccountMenuController(MainWindow window, Button anchor)
    {
        this.window = window;
        this.anchor = anchor;

        username = new TextBlock
        {
            Text = "Загрузка аккаунта…",
            Foreground = Brush("#FFF7F1F2"),
            FontSize = 13,
            FontWeight = FontWeights.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = 174
        };

        logoutButton = new Button
        {
            Content = "Выйти из аккаунта",
            Height = 38,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Padding = new Thickness(12, 0, 12, 0),
            Foreground = Brush("#FFFFA0A8"),
            Background = Brush("#FF28151D"),
            BorderBrush = Brush("#FF61303B"),
            BorderThickness = new Thickness(1),
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Cursor = Cursors.Hand
        };
        logoutButton.Click += Logout_Click;

        var header = new StackPanel { Margin = new Thickness(14, 13, 14, 12) };
        header.Children.Add(new TextBlock
        {
            Text = "BLOODRUSHER ACCOUNT",
            Foreground = Brush("#FFE05A64"),
            FontSize = 8,
            FontWeight = FontWeights.Bold,
            Margin = new Thickness(0, 0, 0, 6)
        });
        header.Children.Add(username);
        header.Children.Add(new TextBlock
        {
            Text = "Аккаунт лаунчера",
            Foreground = Brush("#FF9D9299"),
            FontSize = 9,
            Margin = new Thickness(0, 4, 0, 0)
        });

        var content = new StackPanel();
        content.Children.Add(header);
        content.Children.Add(new Border
        {
            Height = 1,
            Background = Brush("#FF38252D"),
            Margin = new Thickness(12, 0, 12, 10)
        });
        var actions = new StackPanel { Margin = new Thickness(12, 0, 12, 12) };
        actions.Children.Add(logoutButton);
        content.Children.Add(actions);

        popup = new Popup
        {
            PlacementTarget = anchor,
            Placement = PlacementMode.Top,
            VerticalOffset = -8,
            HorizontalOffset = 0,
            StaysOpen = false,
            AllowsTransparency = true,
            PopupAnimation = PopupAnimation.Fade,
            Child = new Border
            {
                Width = 224,
                Background = Brush("#F21A151D"),
                BorderBrush = Brush("#FF62313D"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Child = content,
                Effect = new System.Windows.Media.Effects.DropShadowEffect
                {
                    Color = Colors.Black,
                    BlurRadius = 22,
                    ShadowDepth = 5,
                    Opacity = .48
                }
            }
        };

        anchor.PreviewMouseLeftButtonUp += Anchor_PreviewMouseLeftButtonUp;
        anchor.PreviewKeyDown += Anchor_PreviewKeyDown;
        window.Closed += (_, _) =>
        {
            popup.IsOpen = false;
            api.Dispose();
        };
        _ = LoadAccountAsync();
    }

    public static void Attach(MainWindow window, Button anchor)
        => _ = new AccountMenuController(window, anchor);

    private async Task LoadAccountAsync()
    {
        var saved = SessionStore.Load();
        if (saved is null)
        {
            SetUsername("Аккаунт");
            return;
        }

        try
        {
            var me = await api.GetMeAsync(saved.Value.Access);
            SetUsername(me?.Username ?? "Аккаунт");
        }
        catch
        {
            SetUsername("Аккаунт");
        }
    }

    private void SetUsername(string value)
    {
        if (!window.Dispatcher.CheckAccess())
        {
            window.Dispatcher.BeginInvoke(new Action(() => SetUsername(value)));
            return;
        }

        username.Text = string.IsNullOrWhiteSpace(value) ? "Аккаунт" : value;
        var sidebarName = window.FindName("SidebarAccountName") as TextBlock;
        if (sidebarName is not null)
            sidebarName.Text = username.Text;
        var subtitle = window.FindName("SidebarAccountSubtitle") as TextBlock;
        if (subtitle is not null)
            subtitle.Text = "Bloodrusher Account";
    }

    private void Anchor_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        popup.IsOpen = !popup.IsOpen;
    }

    private void Anchor_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Enter or Key.Space))
            return;
        e.Handled = true;
        popup.IsOpen = !popup.IsOpen;
    }

    private async void Logout_Click(object sender, RoutedEventArgs e)
    {
        if (logoutInProgress)
            return;

        logoutInProgress = true;
        logoutButton.IsEnabled = false;
        logoutButton.Content = "Выходим…";

        var saved = SessionStore.Load();
        try
        {
            if (saved is not null)
                await api.LogoutAsync(saved.Value.Refresh, saved.Value.Access);
        }
        catch
        {
            // Local logout must still complete if the API is temporarily unavailable.
        }
        finally
        {
            SessionStore.Clear();
            popup.IsOpen = false;
            ((App)Application.Current).LogoutToAuthentication();
        }
    }

    private static SolidColorBrush Brush(string value)
        => new((Color)ColorConverter.ConvertFromString(value));
}
