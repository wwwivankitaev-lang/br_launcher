using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BloodrusherLauncher;

public partial class MainWindow
{
    private readonly MinecraftCharacterPreview profileCharacterPreview = new();
    private BitmapSource? profileSkinBitmap;

    private const string DefaultSteveSkinBase64 = "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAADY0lEQVR4Xu2ZP2/UQBTEU4ciRSISRRFKCDUFBXU+AE26FCDRIVHzQVLyzeiQUkEQVSQaEDIZS3N6+d3a672zT/iyoxut7fd2/Wb8b33e2cng6f5+c3x42LiNy2rfXL5trt59bKllrnO8KeD9kcxbCRL67Pi4Faw2Lqv1zhgftYgedO2na3sxdJSfn54uBHpZrWIWn+IoBWTQt4++2GBYbMoAtTrNfeTJTVwCfSL7YoORM8Db//78/oC+FDje7JC7BESKNxXjeLODhbuNy2p/f/2yJNxUjOPNDrnH4KYM4P4ZXxk5gVPHWU8X2J/xlaEB+07xqeOsJ4Wu/sxbCRos3ti8g3iXHxpXLPWU6OvPeiLcP4qO+3Kc/YqQK7AkvrUG7O4+adn8umua+5ub1ylwSgO07vG97PjDXoXIFSheXl41Z2cvFgZoWdsocCoD4jYb0BUvRnx7U3HxdFOrO+63H3fN9fXn5s/9Y03Usrb5zhz7iB6Pb4ekY+8/fGrJ2laFx/N++tYfGKBli1ar53juOS/GPhwvt66Cvd4WtCY4dtxGxn4LnJ+fN6KTIm5ubtKdAnJHnEc9Ho1YdBc4Fg8K84tRDRjRABfFoqsB/5MBFkx6R110nguJdNxFeTzmxfwUc7EclUe9S6Bw8+TkpDk4OEhSsSEGuNh1DOCZYnKMFJVHvUug8DEM0I4Vc7FeZl7MTzEXy1F51LsECh/LgMgpDODZEs+ajRrAAkQW21d0n8i+GMepBlQDttQA1mUeHR0lyTzqXQI7iAaF04BXL18vCZqdAWGitwTN/FKMoKBHZ0C85uK1lyLzhuRTUJcB0lJiwIVw30xiQOos8NFOsS+fc/1SUrhx0f5aVlRUVKShGxG3VVRUDIInJxU71YyKdcApcpwqp6bQJMfbeuReggbBLzrcPgcUGxDf7Ai9+TGfb4OMj429vb1mHXK82YGCSsnxKqaG786+FksvmfgniTj0D47/BtWAasAjM8CFkvx3lnQe/yCN4rsYc1nPxsGPJvxy1EV/eaJ4kdNZshqwTQbw9BYpmKwGVAOqAQuyb64/c6mnGBRfagA/cnZ95Y3kR9HRcXt724jcngLFi+7PwmdhAGdufeBX49TX4z4ol8JLDeDrbympvxgUXw0oNIBz/VKynlL8A2pCifZGHIBsAAAAAElFTkSuQmCC";

    private void Profile()
    {
        var columns = TwoColumns(1.08, .92);
        columns.Tag = "FillRemainingSpace";

        EnsureLocalCharactersLoaded();
        var character = new StackPanel { HorizontalAlignment = HorizontalAlignment.Stretch };
        character.Children.Add(T("ИГРОВОЙ ПЕРСОНАЖ", 9, false, "#FFB8ADB5"));
        character.Children.Add(BuildMinecraftCharacterPreview());

        var characterHint = T("Зажмите левую кнопку мыши и перемещайте курсор, чтобы вращать персонажа", 9, false, "#FFB8ADB5");
        characterHint.TextWrapping = TextWrapping.Wrap;
        characterHint.HorizontalAlignment = HorizontalAlignment.Center;
        characterHint.Margin = new Thickness(8, 8, 8, 2);
        character.Children.Add(characterHint);
        character.Children.Add(BuildProfileCharacterControls());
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
                ShowModal(item.Item1, item.Item2 + ". Настройка будет подключена на следующем этапе."), true);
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
        PageContent.Children.Add(columns);
    }

    private FrameworkElement BuildMinecraftCharacterPreview()
    {
        profileCharacterPreview.Margin = new Thickness(0, 8, 0, 0);
        return profileCharacterPreview;
    }

    private void QueueProfilePreviewPreparation()
    {
        if (IsLoaded && !isClosing)
            profileCharacterPreview.Warmup();
    }

    private static BitmapSource LoadSkinBitmap(string base64)
    {
        var bytes = Convert.FromBase64String(base64);
        using var stream = new MemoryStream(bytes);
        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.StreamSource = stream;
        bitmap.EndInit();
        bitmap.Freeze();

        if (bitmap.PixelWidth != 64 || bitmap.PixelHeight != 64)
            throw new InvalidOperationException(
                $"Minecraft Java skin must be 64x64 pixels; received {bitmap.PixelWidth}x{bitmap.PixelHeight}.");

        return bitmap;
    }
}
