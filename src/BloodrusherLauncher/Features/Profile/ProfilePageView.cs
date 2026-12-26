using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Bloodrusher.Application.Features;

namespace BloodrusherLauncher;

/// <summary>Independent Profile visual tree composed from explicit page services.</summary>
public sealed class ProfilePageView : UserControl
{
    private readonly LauncherPageContext context;
    private readonly ProfilePageViewModel viewModel;

    public ProfilePageView(
        LauncherPageContext context,
        ProfilePageViewModel viewModel,
        FrameworkElement characterPreview,
        FrameworkElement characterControls)
    {
        this.context = context ?? throw new ArgumentNullException(nameof(context));
        this.viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        ArgumentNullException.ThrowIfNull(characterPreview);
        ArgumentNullException.ThrowIfNull(characterControls);
        DataContext = viewModel;
        Content = Build(characterPreview, characterControls);
    }

    private Brush line => context.LineBrush();
    private TextBlock T(string text, double size = 13, bool bold = false, string color = "#FFF3EEF0", bool shadow = false, double lineHeightMultiplier = 1.4)
        => context.Text(text, size, bold, color, shadow, lineHeightMultiplier);
    private StackPanel S(params UIElement[] children) => context.CreateStack(children);
    private Border C(UIElement content, Thickness? padding = null, bool hover = true, Brush? idleBorder = null, Brush? hoverBorder = null, bool scaleOnHover = true)
        => context.Card(content, padding, hover, idleBorder, hoverBorder, scaleOnHover);
    private Button B(string text, RoutedEventHandler? action = null, bool compact = false)
        => context.Button(text, action, compact);
    private Grid TwoColumns(double left = 1, double right = 1) => context.TwoColumns(left, right);
    private UniformGrid ResponsiveGrid(int wide, int compact = 2, int narrow = 1) => context.ResponsiveGrid(wide, compact, narrow);

    private UIElement Build(FrameworkElement preview, FrameworkElement controls)
    {
        var columns = TwoColumns(1.08, .92);
        columns.Tag = "FillRemainingSpace";

        var character = new StackPanel { HorizontalAlignment = HorizontalAlignment.Stretch };
        character.Children.Add(T("ИГРОВОЙ ПЕРСОНАЖ", 9, false, "#FFB8ADB5"));
        character.Children.Add(preview);

        var characterHint = T("Зажмите левую кнопку мыши и перемещайте курсор, чтобы вращать персонажа", 9, false, "#FFB8ADB5");
        characterHint.TextWrapping = TextWrapping.Wrap;
        characterHint.HorizontalAlignment = HorizontalAlignment.Center;
        characterHint.Margin = new Thickness(8, 8, 8, 2);
        character.Children.Add(characterHint);
        character.Children.Add(controls);
        columns.Children.Add(C(character, new Thickness(12)));

        var right = S(T("Статистика персонажа", 15, true));
        var statGrid = ResponsiveGrid(2, 2, 1);
        foreach (var st in new[] { ("Время в игре", "127 ч. 34 мин."), ("Дни на сервере", "48 дней"),
            ("Достижения", "24 / 68"), ("Уровень", "42") })
            statGrid.Children.Add(C(S(T(st.Item1, 9, false, "#FFB8ADB5"), T(st.Item2, 15, true)), new Thickness(9)));
        right.Children.Add(statGrid);

        var security = S(T("Аккаунт и безопасность", 15, true),
            T("Управление доступом и защитой учётной записи", 9, false, "#FFB8ADB5"));
        foreach (var item in new[] { ("Пароль", "Изменение пароля аккаунта", "Настроено"),
            ("Электронная почта", "Привязка и подтверждение почты", "Не привязана"),
            ("Телефон", "Привязка номера для защиты", "Не привязан"),
            ("Двухфакторная аутентификация", "Дополнительная защита аккаунта", "Не настроена") })
        {
            var rowContent = new Grid { Margin = new Thickness(2, 5, 2, 5) };
            rowContent.ColumnDefinitions.Add(new ColumnDefinition());
            rowContent.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var labels = S(T(item.Item1, 11, true), T(item.Item2, 9, false, "#FFB8ADB5"));
            Grid.SetColumn(labels, 0);
            rowContent.Children.Add(labels);
            var state = T(item.Item3, 9, true,
                item.Item3 == "Настроено" ? "#FF69D889" : "#FFB8ADB5");
            state.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(state, 1);
            rowContent.Children.Add(state);

            var rowButton = B("", (_, _) =>
                context.ShowModal(item.Item1, item.Item2 + ". Настройка будет подключена на следующем этапе."), true);
            rowButton.Content = rowContent;
            rowButton.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            rowButton.Padding = new Thickness(10, 5, 10, 5);
            rowButton.Margin = new Thickness(0, 3, 0, 0);
            rowButton.MinHeight = 48;
            rowButton.BorderBrush = line;
            rowButton.BorderThickness = new Thickness(1);
            security.Children.Add(rowButton);
        }
        right.Children.Add(C(security, new Thickness(10)));
        Grid.SetColumn(right, 1);
        columns.Children.Add(right);
        return columns;
    }


}
