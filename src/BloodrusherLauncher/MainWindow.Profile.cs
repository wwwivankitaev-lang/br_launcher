using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Media.Imaging;

namespace BloodrusherLauncher;

public partial class MainWindow : Window
{
    private MinecraftSkinViewer? profileSkinViewer;
    private Border? profileSkinPreviewHost;
    private System.Windows.Media.Imaging.BitmapSource? profileSkinBitmap;
    private bool profileSkinPreviewIsEmpty;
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
        profileSkinPreviewHost = new Border
        {
            Height = 560,
            MinHeight = 500,
            Margin = new Thickness(0, 8, 0, 0),
            CornerRadius = new CornerRadius(9),
            BorderThickness = new Thickness(1),
            BorderBrush = new SolidColorBrush(Color.FromRgb(68, 43, 53)),
            Background = new SolidColorBrush(Color.FromRgb(20, 15, 21)),
            ClipToBounds = true
        };
        SynchronizeCharacterPreview();
        return profileSkinPreviewHost;
    }

    private static Image CreateProfileArtwork(string assetName, ScaleTransform artworkScale)
    {
        var source = (PhotoBrush(assetName) as ImageBrush)?.ImageSource
            ?? throw new InvalidOperationException($"Не удалось загрузить Assets/Photos/{assetName}.");
        return new Image
        {
            Source = source,
            Stretch = Stretch.Uniform,
            StretchDirection = StretchDirection.Both,
            SnapsToDevicePixels = true,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            IsHitTestVisible = false,
            RenderTransformOrigin = new Point(.5, .5),
            RenderTransform = artworkScale
        };
    }

    private static Grid CreateProfilePreviewSurface(
        MinecraftSkinViewer viewer, Image personArtwork, Image foregroundArtwork)
    {
        var previewSurface = new Grid
        {
            ClipToBounds = true,
            Background = new SolidColorBrush(Color.FromRgb(20, 15, 21))
        };

        // Back-to-front composition: distant scene, distant leaves, transparent
        // foreground artwork, middle leaves, player, then occasional close leaves.
        previewSurface.Children.Add(personArtwork);
        previewSurface.Children.Add(new LeafParticleLayer(LeafParticleDepth.Far));
        previewSurface.Children.Add(foregroundArtwork);
        previewSurface.Children.Add(new LeafParticleLayer(LeafParticleDepth.Middle));
        previewSurface.Children.Add(viewer);
        previewSurface.Children.Add(new LeafParticleLayer(LeafParticleDepth.Near));

        var roundedClip = new RectangleGeometry { RadiusX = 9, RadiusY = 9 };
        void UpdatePreviewClip()
        {
            if (previewSurface.ActualWidth > 0 && previewSurface.ActualHeight > 0)
                roundedClip.Rect = new Rect(0, 0, previewSurface.ActualWidth, previewSurface.ActualHeight);
        }
        previewSurface.Clip = roundedClip;
        previewSurface.SizeChanged += (_, _) => UpdatePreviewClip();
        previewSurface.Loaded += (_, _) => UpdatePreviewClip();
        return previewSurface;
    }

    private static BitmapSource CreateEmptyCharacterSkinBitmap()
    {
        const int size = 64;
        const byte gray = 132;
        const byte alpha = 255;
        const int bytesPerPixel = 4;
        var stride = size * bytesPerPixel;
        var pixels = new byte[stride * size];

        for (var y = 0; y < size; y++)
        for (var x = 0; x < size; x++)
        {
            var offset = y * stride + x * bytesPerPixel;
            pixels[offset] = gray;     // Blue
            pixels[offset + 1] = gray; // Green
            pixels[offset + 2] = gray; // Red
            pixels[offset + 3] = alpha;
        }

        var bitmap = new WriteableBitmap(size, size, 96, 96, PixelFormats.Bgra32, null);
        bitmap.WritePixels(new Int32Rect(0, 0, size, size), pixels, stride, 0);
        bitmap.Freeze();
        return bitmap;
    }

    private void ReleaseProfileSkinViewer()
    {
        if (profileSkinPreviewHost is not null)
            profileSkinPreviewHost.Child = null;
        profileSkinViewer = null;
        // Keep the selected character bitmap while navigating between pages.
        profileSkinPreviewIsEmpty = false;
        profileSkinPreviewHost = null;
    }

    private void SynchronizeCharacterPreview(bool recreateViewer = false)
    {
        if (profileSkinPreviewHost is null)
            return;

        var isEmptyState = CurrentCharacterPreviewState != CharacterPreviewState.ActiveCharacter;
        if (isEmptyState && profileSkinViewer is not null && profileSkinPreviewIsEmpty && !recreateViewer)
        {
            profileSkinViewer.Opacity = 0.5;
            return;
        }

        if (isEmptyState)
        {
            var preservedZoomFactor = profileSkinViewer?.ZoomFactor ?? 1.0;
            profileSkinBitmap = CreateEmptyCharacterSkinBitmap();
            var emptyViewer = new MinecraftSkinViewer(profileSkinBitmap)
            {
                Height = 560,
                MinHeight = 500,
                Opacity = 0.5
            };
            emptyViewer.SetZoomFactor(preservedZoomFactor);

            var emptyArtworkScale = new ScaleTransform(preservedZoomFactor, preservedZoomFactor);
            var emptyPersonArtwork = CreateProfileArtwork("person.webp", emptyArtworkScale);
            var emptyForegroundArtwork = CreateProfileArtwork("person1-converted.webp", emptyArtworkScale);
            emptyViewer.ZoomChanged += zoom =>
            {
                emptyArtworkScale.ScaleX = zoom;
                emptyArtworkScale.ScaleY = zoom;
            };
            emptyArtworkScale.ScaleX = emptyViewer.ZoomFactor;
            emptyArtworkScale.ScaleY = emptyViewer.ZoomFactor;

            profileSkinViewer = emptyViewer;
            profileSkinPreviewIsEmpty = true;
            profileSkinPreviewHost.Child = CreateProfilePreviewSurface(
                emptyViewer, emptyPersonArtwork, emptyForegroundArtwork);
            return;
        }

        profileSkinPreviewIsEmpty = false;
        if (profileSkinBitmap is null)
            profileSkinBitmap = LoadSkinBitmap(DefaultSteveSkinBase64);

        if (profileSkinViewer is not null && !recreateViewer)
        {
            profileSkinViewer.Opacity = 1.0;
            profileSkinViewer.LoadSkin(profileSkinBitmap);
            return;
        }

        var preservedActiveZoomFactor = profileSkinViewer?.ZoomFactor ?? 1.0;
        profileSkinViewer = null;
        var viewer = new MinecraftSkinViewer(profileSkinBitmap)
        {
            Height = 560,
            MinHeight = 500,
            Opacity = 1.0
        };
        viewer.SetZoomFactor(preservedActiveZoomFactor);
        var artworkScale = new ScaleTransform(preservedActiveZoomFactor, preservedActiveZoomFactor);
        var personArtwork = CreateProfileArtwork("person.webp", artworkScale);
        var foregroundArtwork = CreateProfileArtwork("person1-converted.webp", artworkScale);
        viewer.ZoomChanged += zoom =>
        {
            artworkScale.ScaleX = zoom;
            artworkScale.ScaleY = zoom;
        };
        artworkScale.ScaleX = viewer.ZoomFactor;
        artworkScale.ScaleY = viewer.ZoomFactor;
        profileSkinViewer = viewer;
        profileSkinPreviewHost.Child = CreateProfilePreviewSurface(viewer, personArtwork, foregroundArtwork);
    }

    private void RecreateProfileSkinViewer()
    {
        if (activePage != "Профиль" || profileSkinPreviewHost is null ||
            !profileSkinPreviewHost.IsLoaded || !profileSkinPreviewHost.IsVisible ||
            CurrentCharacterPreviewState != CharacterPreviewState.ActiveCharacter)
            return;
        SynchronizeCharacterPreview(recreateViewer: true);
    }

    private static System.Windows.Media.Imaging.BitmapSource LoadSkinBitmap(string base64)
    {
        var bytes = Convert.FromBase64String(base64);
        using var stream = new System.IO.MemoryStream(bytes);
        var bitmap = new System.Windows.Media.Imaging.BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
        bitmap.StreamSource = stream;
        bitmap.EndInit();
        bitmap.Freeze();

        if (bitmap.PixelWidth != 64 || bitmap.PixelHeight != 64)
            throw new InvalidOperationException(
                $"Minecraft Java skin must be 64x64 pixels; received {bitmap.PixelWidth}x{bitmap.PixelHeight}.");

        return bitmap;
    }

    private static void AddMinecraftSkinPart(
        Model3DGroup scene,
        System.Windows.Media.Imaging.BitmapSource skin,
        Material innerSkinMaterial,
        Material outerSkinMaterial,
        double centerX, double centerY, double centerZ,
        double width, double height, double depth,
        int uvX, int uvY, int uvWidth, int uvHeight, int uvDepth,
        double outerWidth, double outerHeight, double outerDepth,
        int outerUvX, int outerUvY)
    {
        // Base skin geometry.
        AddMinecraftSkinBox(scene, skin, innerSkinMaterial,
            centerX, centerY, centerZ, width, height, depth,
            uvX, uvY, uvWidth, uvHeight, uvDepth);

        // Separate transparent overlay shell. It uses its own UV island and is
        // slightly larger, exactly as the Java player model specifies.
        AddMinecraftSkinBox(scene, skin, outerSkinMaterial,
            centerX, centerY, centerZ, outerWidth, outerHeight, outerDepth,
            outerUvX, outerUvY, uvWidth, uvHeight, uvDepth);
    }

    private static void AddMinecraftSkinBox(
        Model3DGroup scene,
        System.Windows.Media.Imaging.BitmapSource skin,
        Material skinMaterial,
        double centerX, double centerY, double centerZ,
        double width, double height, double depth,
        int u, int v, int uvWidth, int uvHeight, int uvDepth)
    {
        var x0 = centerX - width / 2.0;
        var x1 = centerX + width / 2.0;
        var y0 = centerY - height / 2.0;
        var y1 = centerY + height / 2.0;
        var z0 = centerZ - depth / 2.0;
        var z1 = centerZ + depth / 2.0;

        // Minecraft box-net UV formula, using the six standard BoxGeometry faces.
        // Each rectangle below remains in the coordinate space of the original
        // 64x64 atlas; the face vertices point directly into that shared texture.
        var top = new Int32Rect(u + uvDepth, v, uvWidth, uvDepth);
        var bottom = new Int32Rect(u + uvDepth + uvWidth, v, uvWidth, uvDepth);
        var left = new Int32Rect(u, v + uvDepth, uvDepth, uvHeight);
        var front = new Int32Rect(u + uvDepth, v + uvDepth, uvWidth, uvHeight);
        var right = new Int32Rect(u + uvWidth + uvDepth, v + uvDepth, uvDepth, uvHeight);
        var back = new Int32Rect(u + uvWidth + uvDepth * 2, v + uvDepth, uvWidth, uvHeight);

        // Three.js BoxGeometry order: +X, -X, +Y, -Y, +Z, -Z.
        AddMinecraftSkinFace(scene, skin, skinMaterial, right,
            new Point3D(x1, y1, z1), new Point3D(x1, y1, z0),
            new Point3D(x1, y0, z1), new Point3D(x1, y0, z0),
            new Vector3D(1, 0, 0));

        AddMinecraftSkinFace(scene, skin, skinMaterial, left,
            new Point3D(x0, y1, z0), new Point3D(x0, y1, z1),
            new Point3D(x0, y0, z0), new Point3D(x0, y0, z1),
            new Vector3D(-1, 0, 0));

        AddMinecraftSkinFace(scene, skin, skinMaterial, top,
            new Point3D(x0, y1, z0), new Point3D(x1, y1, z0),
            new Point3D(x0, y1, z1), new Point3D(x1, y1, z1),
            new Vector3D(0, 1, 0));

        // The bottom face is vertically flipped in the standard Minecraft box net.
        AddMinecraftSkinFace(scene, skin, skinMaterial, bottom,
            new Point3D(x0, y0, z1), new Point3D(x1, y0, z1),
            new Point3D(x0, y0, z0), new Point3D(x1, y0, z0),
            new Vector3D(0, -1, 0), flipVertically: true);

        AddMinecraftSkinFace(scene, skin, skinMaterial, front,
            new Point3D(x0, y1, z1), new Point3D(x1, y1, z1),
            new Point3D(x0, y0, z1), new Point3D(x1, y0, z1),
            new Vector3D(0, 0, 1));

        AddMinecraftSkinFace(scene, skin, skinMaterial, back,
            new Point3D(x1, y1, z0), new Point3D(x0, y1, z0),
            new Point3D(x1, y0, z0), new Point3D(x0, y0, z0),
            new Vector3D(0, 0, -1));
    }

    private static System.Windows.Media.Imaging.BitmapSource CreateOpaqueInnerSkinBitmap(
        System.Windows.Media.Imaging.BitmapSource skin)
    {
        // Java player skins have an opaque base layer. Transparent pixels are only
        // meaningful on the outer overlay, so make alpha fully opaque for the inner
        // material while retaining the PNG's decoded RGB pixel values.
        var bgra = new System.Windows.Media.Imaging.FormatConvertedBitmap(
            skin, PixelFormats.Bgra32, null, 0);
        bgra.Freeze();

        var stride = bgra.PixelWidth * 4;
        var pixels = new byte[stride * bgra.PixelHeight];
        bgra.CopyPixels(pixels, stride, 0);
        for (var i = 3; i < pixels.Length; i += 4)
            pixels[i] = 255;

        var opaque = new System.Windows.Media.Imaging.WriteableBitmap(
            bgra.PixelWidth, bgra.PixelHeight, 96, 96, PixelFormats.Bgra32, null);
        opaque.WritePixels(
            new Int32Rect(0, 0, bgra.PixelWidth, bgra.PixelHeight),
            pixels, stride, 0);
        opaque.Freeze();
        return opaque;
    }

    private static Point3D InterpolateFace(
        Point3D p00, Point3D p10, Point3D p01, Point3D p11,
        double u, double v)
    {
        var top = new Point3D(
            p00.X + (p10.X - p00.X) * u,
            p00.Y + (p10.Y - p00.Y) * u,
            p00.Z + (p10.Z - p00.Z) * u);
        var bottom = new Point3D(
            p01.X + (p11.X - p01.X) * u,
            p01.Y + (p11.Y - p01.Y) * u,
            p01.Z + (p11.Z - p01.Z) * u);

        return new Point3D(
            top.X + (bottom.X - top.X) * v,
            top.Y + (bottom.Y - top.Y) * v,
            top.Z + (bottom.Z - top.Z) * v);
    }

    private static Material CreateMinecraftSkinMaterial(System.Windows.Media.Imaging.BitmapSource skin)
    {
        // Each surface is subdivided into one quad per source skin pixel. All four
        // vertices of a quad use the exact center of that pixel in the shared atlas,
        // so the 3D sampler cannot interpolate across neighboring pixels.
        var atlasImage = new Image
        {
            Source = skin,
            Width = skin.PixelWidth,
            Height = skin.PixelHeight,
            Stretch = Stretch.Fill,
            SnapsToDevicePixels = true,
            UseLayoutRounding = true,
            IsHitTestVisible = false
        };

        RenderOptions.SetBitmapScalingMode(atlasImage, BitmapScalingMode.NearestNeighbor);
        RenderOptions.SetCachingHint(atlasImage, CachingHint.Cache);

        var atlasBrush = new VisualBrush(atlasImage)
        {
            Stretch = Stretch.Fill,
            TileMode = TileMode.None,
            Viewbox = new Rect(0, 0, 1, 1),
            ViewboxUnits = BrushMappingMode.RelativeToBoundingBox,
            Viewport = new Rect(0, 0, 1, 1),
            ViewportUnits = BrushMappingMode.RelativeToBoundingBox
        };

        return new DiffuseMaterial(atlasBrush);
    }

    private static void AddMinecraftSkinFace(
        Model3DGroup scene,
        System.Windows.Media.Imaging.BitmapSource skin,
        Material skinMaterial,
        Int32Rect textureRegion,
        Point3D p0, Point3D p1, Point3D p2, Point3D p3,
        Vector3D normal,
        bool flipVertically = false)
    {
        if (textureRegion.X < 0 || textureRegion.Y < 0 ||
            textureRegion.Width <= 0 || textureRegion.Height <= 0 ||
            textureRegion.X + textureRegion.Width > skin.PixelWidth ||
            textureRegion.Y + textureRegion.Height > skin.PixelHeight)
        {
            throw new InvalidOperationException(
                $"Invalid Minecraft skin UV region: {textureRegion} for {skin.PixelWidth}x{skin.PixelHeight} texture.");
        }

        // Build a pixel grid over this face. The body dimensions use one model
        // unit per source pixel (8x8 head, 8x12 torso, 4x12 limbs). Each grid cell
        // samples exactly one texel from the common 64x64 atlas.
        var mesh = new MeshGeometry3D();
        var rows = textureRegion.Height;
        var columns = textureRegion.Width;

        for (var row = 0; row < rows; row++)
        {
            var sourceY = textureRegion.Y + (flipVertically ? rows - 1 - row : row);
            var v = (sourceY + 0.5) / skin.PixelHeight;

            for (var column = 0; column < columns; column++)
            {
                var sourceX = textureRegion.X + column;
                var u = (sourceX + 0.5) / skin.PixelWidth;

                var left = column / (double)columns;
                var right = (column + 1) / (double)columns;
                var top = row / (double)rows;
                var bottom = (row + 1) / (double)rows;

                var p00 = InterpolateFace(p0, p1, p2, p3, left, top);
                var p10 = InterpolateFace(p0, p1, p2, p3, right, top);
                var p01 = InterpolateFace(p0, p1, p2, p3, left, bottom);
                var p11 = InterpolateFace(p0, p1, p2, p3, right, bottom);

                var index = mesh.Positions.Count;
                mesh.Positions.Add(p00);
                mesh.Positions.Add(p10);
                mesh.Positions.Add(p01);
                mesh.Positions.Add(p11);

                for (var i = 0; i < 4; i++)
                    mesh.Normals.Add(normal);

                // Constant UV per quad: every point on this little face samples
                // the same source texel, eliminating bilinear blur and UV bleeding.
                var pixelUv = new Point(u, v);
                for (var i = 0; i < 4; i++)
                    mesh.TextureCoordinates.Add(pixelUv);

                mesh.TriangleIndices.Add(index);
                mesh.TriangleIndices.Add(index + 2);
                mesh.TriangleIndices.Add(index + 1);
                mesh.TriangleIndices.Add(index + 2);
                mesh.TriangleIndices.Add(index + 3);
                mesh.TriangleIndices.Add(index + 1);
            }
        }

        scene.Children.Add(new GeometryModel3D(mesh, skinMaterial)
        {
            BackMaterial = skinMaterial
        });
    }
}
