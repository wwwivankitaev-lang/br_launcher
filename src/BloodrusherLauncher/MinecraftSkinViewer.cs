using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Microsoft.Win32;

namespace BloodrusherLauncher;

/// <summary>
/// WPF port of the core Minecraft Java player model used by skinview3d:
/// six independently UV-mapped cuboids, inner/outer layers, classic/slim arms,
/// PNG loading, orbit controls and zoom. One model unit equals one skin pixel.
/// </summary>
public sealed class MinecraftSkinViewer : UserControl
{
    private Viewport3D viewport;
    private DispatcherOperation? viewportRefreshOperation;
    private readonly Border inputSurface;
    private readonly Grid interactionRoot;
    private readonly PerspectiveCamera camera;
    private readonly Model3DGroup character = new();
    private readonly Model3DGroup scene = new();
    private readonly AxisAngleRotation3D yaw = new(new Vector3D(0, 1, 0), -18);
    private readonly AxisAngleRotation3D pitch = new(new Vector3D(1, 0, 0), 0);
    private readonly RotateTransform3D pitchTransform;
    private readonly RotateTransform3D yawTransform;
    private readonly AxisAngleRotation3D idleSway = new(new Vector3D(0, 1, 0), 0);
    private readonly AxisAngleRotation3D headIdleRotation = new(new Vector3D(1, 0, 0), 0);
    private readonly AxisAngleRotation3D headLookYaw = new(new Vector3D(0, 1, 0), 0);
    private readonly AxisAngleRotation3D headLookPitch = new(new Vector3D(1, 0, 0), 0);
    private readonly AxisAngleRotation3D randomHeadYaw = new(new Vector3D(0, 1, 0), 0);
    private readonly AxisAngleRotation3D randomHeadPitch = new(new Vector3D(1, 0, 0), 0);
    private readonly AxisAngleRotation3D randomRightArm = new(new Vector3D(0, 0, 1), 0);
    private readonly AxisAngleRotation3D randomLeftArm = new(new Vector3D(0, 0, 1), 0);
    private readonly AxisAngleRotation3D randomRightArmSwing = new(new Vector3D(1, 0, 0), 0);
    private readonly AxisAngleRotation3D randomLeftArmSwing = new(new Vector3D(1, 0, 0), 0);
    private readonly AxisAngleRotation3D randomBodyTilt = new(new Vector3D(0, 0, 1), 0);
    private readonly AxisAngleRotation3D randomBodyYaw = new(new Vector3D(0, 1, 0), 0);
    private readonly DispatcherTimer randomIdleTimer = new();
    private readonly AxisAngleRotation3D bodyFollowYaw = new(new Vector3D(0, 1, 0), 0);
    private const double DefaultYaw = -18;
    private const double DefaultPitch = 0;
    private const double MaxHeadYaw = 30.0;
    private const double MaxCursorYaw = 58.0;

    // The entire preview panel is the cursor-follow zone. Do not restrict
    // tracking to the character's silhouette or an inset rectangle.
    private const double TrackingZoneWidth = 1.0;
    private const double TrackingZoneHeight = 1.0;
    private bool pointerInside;
    private double targetHeadYaw;
    private double targetHeadPitch;
    private double desiredLookYaw;
    private double targetBodyFollowYaw;
    private long lastHeadFrameTimestamp;
    private readonly AxisAngleRotation3D rightArmIdleRotation = new(new Vector3D(1, 0, 0), 0);
    private readonly AxisAngleRotation3D leftArmIdleRotation = new(new Vector3D(1, 0, 0), 0);
    private readonly AxisAngleRotation3D rightLegIdleRotation = new(new Vector3D(1, 0, 0), 0);
    private readonly AxisAngleRotation3D leftLegIdleRotation = new(new Vector3D(1, 0, 0), 0);
    private Point dragStart;
    private bool dragging;
    // Distance 71 is the closest allowed view (largest model size).
    // Open every newly created preview at the farthest camera distance.
    private const double MinCameraDistance = 75;
    private const double MaxCameraDistance = 88;
    private const double DefaultCameraDistance = MaxCameraDistance;
    private double cameraDistance = DefaultCameraDistance;
    private BitmapSource? currentSkin;
    private byte[]? currentSkinPixels;
    private int currentSkinStride;

    public string ModelType { get; private set; } = "classic";
    public BitmapSource? SkinSource => currentSkin;
    public double ZoomFactor => DefaultCameraDistance / cameraDistance;
    public event Action<double>? ZoomChanged;

    /// <summary>
    /// Restores the preview zoom when the WPF 3D surface is recreated after
    /// window deactivation (for example, while taking a desktop screenshot).
    /// </summary>
    public void SetZoomFactor(double zoomFactor)
    {
        var safeZoom = Math.Clamp(zoomFactor, 1.0, DefaultCameraDistance / MinCameraDistance);
        cameraDistance = DefaultCameraDistance / safeZoom;
        camera.Position = new Point3D(0, 0, cameraDistance);
        camera.LookDirection = new Vector3D(0, 0, -cameraDistance);
    }

    public MinecraftSkinViewer(BitmapSource initialSkin)
    {
        ClipToBounds = true;
        Focusable = true;

        camera = CreateCamera();

        // Viewport3D only receives mouse input over hit-testable 3D geometry.
        // This transparent WPF surface covers the complete preview rectangle,
        // so empty space around the character responds to the cursor as well.
        inputSurface = new Border
        {
            Background = Brushes.Transparent,
            Cursor = Cursors.SizeAll,
            Focusable = true,
            IsHitTestVisible = true
        };

        yawTransform = new RotateTransform3D(yaw);
        pitchTransform = new RotateTransform3D(pitch);
        RebuildSceneGraph();
        viewport = CreateViewport();

        inputSurface.MouseLeftButtonDown += OnMouseDown;
        inputSurface.MouseMove += OnMouseMove;
        inputSurface.MouseLeftButtonUp += OnMouseUp;
        inputSurface.LostMouseCapture += (_, _) =>
        {
            if (dragging)
            {
                dragging = false;
                yaw.Angle += bodyFollowYaw.Angle;
                bodyFollowYaw.Angle = 0;
                targetBodyFollowYaw = 0;
                desiredLookYaw = 0;
                AnimateTo(yaw, AxisAngleRotation3D.AngleProperty, DefaultYaw, TimeSpan.FromMilliseconds(720));
                AnimateTo(pitch, AxisAngleRotation3D.AngleProperty, DefaultPitch, TimeSpan.FromMilliseconds(620));
                targetHeadYaw = 0;
                targetHeadPitch = 0;
            }
        };
        inputSurface.MouseWheel += OnMouseWheel;
        inputSurface.MouseEnter += OnViewportMouseEnter;
        inputSurface.MouseLeave += OnViewportMouseLeave;

        interactionRoot = new Grid();
        interactionRoot.Children.Add(viewport);
        interactionRoot.Children.Add(inputSurface);

        Loaded += OnViewerLoaded;
        Unloaded += OnViewerUnloaded;

        Content = interactionRoot;
        LoadSkin(initialSkin);
    }

    public void OpenSkinDialog()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Выберите Minecraft-скин",
            Filter = "Minecraft skin (*.png)|*.png|Все изображения (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg",
            CheckFileExists = true,
            Multiselect = false
        };

        if (dialog.ShowDialog(Window.GetWindow(this)) != true)
            return;

        try
        {
            var bitmap = DecodeBitmap(dialog.FileName);
            if (bitmap.PixelWidth != 64 || bitmap.PixelHeight != 64)
                throw new InvalidDataException($"Ожидается скин 64×64 пикселя, получено {bitmap.PixelWidth}×{bitmap.PixelHeight}.");

            LoadSkin(bitmap);
        }
        catch (Exception ex)
        {
            MessageBox.Show(Window.GetWindow(this), ex.Message, "Не удалось загрузить скин",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    public void LoadSkin(BitmapSource source)
    {
        if (source.PixelWidth != 64 || source.PixelHeight != 64)
            throw new ArgumentException("Minecraft Java skin must be 64×64 pixels.", nameof(source));

        currentSkin = ConvertToBgra(source);
        currentSkinStride = currentSkin.PixelWidth * 4;
        currentSkinPixels = new byte[currentSkinStride * currentSkin.PixelHeight];
        currentSkin.CopyPixels(currentSkinPixels, currentSkinStride, 0);
        ModelType = IsSlim(currentSkin) ? "slim" : "classic";
        RebuildCharacter();
    }

    private int characterBuildVersion;

    private async void RebuildCharacter()
    {
        character.Children.Clear();
        if (currentSkin is null || currentSkinPixels is null)
            return;

        var skin = currentSkin;
        var pixels = currentSkinPixels;
        var stride = currentSkinStride;
        var modelType = ModelType;
        var version = ++characterBuildVersion;

        try
        {
            // Pixel subdivision and UV generation are CPU-heavy. Build frozen
            // Freezable geometry/materials on a worker; keep animated transforms
            // and scene attachment on the owning WPF dispatcher.
            var parts = await Task.Run(() =>
                BuildCharacterGeometry(skin, pixels, stride, modelType));

            if (version != characterBuildVersion || !ReferenceEquals(currentSkin, skin))
                return;

            AttachPart(parts[0], new Point3D(0, 8, 0),
                headIdleRotation, headLookYaw, headLookPitch, randomHeadYaw, randomHeadPitch);
            AttachPart(parts[1], new Point3D(0, 2, 0));
            AttachPart(parts[2], new Point3D(-5, 8, 0),
                rightArmIdleRotation, randomRightArm, randomRightArmSwing);
            AttachPart(parts[3], new Point3D(5, 8, 0),
                leftArmIdleRotation, randomLeftArm, randomLeftArmSwing);
            AttachPart(parts[4], new Point3D(-1.9, -4, -0.1), rightLegIdleRotation);
            AttachPart(parts[5], new Point3D(1.9, -4, -0.1), leftLegIdleRotation);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Minecraft skin mesh generation failed: {ex}");
            App.WriteException("Построение геометрии Minecraft-скина", ex, "profile-preview.log");
        }
    }

    private static Model3DGroup[] BuildCharacterGeometry(
        BitmapSource skin, byte[] pixels, int stride, string modelType)
    {
        var opaqueBase = MakeBaseLayerOpaque(skin);
        var inner = MakeBrush(opaqueBase);
        var outer = MakeBrush(skin);
        var armWidth = modelType == "slim" ? 3 : 4;
        var armOuterWidth = armWidth + 0.5;
        var armCenterOffset = modelType == "slim" ? 0.475 : 0.975;

        return new[]
        {
            BuildPartGeometry(0, 11.975, 0, 8, 8.05, 8.05, 0, 0, 8, 8, 8,
                9, 9, 9, 32, 0, inner, outer, pixels, stride),
            BuildPartGeometry(0, 2, 0, 8.05, 12.05, 4.05, 16, 16, 8, 12, 4,
                8.5, 12.5, 4.5, 16, 32, inner, outer, pixels, stride),
            BuildPartGeometry(-5 - armCenterOffset, 2, 0, armWidth + 0.05, 12.05, 4.05,
                40, 16, armWidth, 12, 4, armOuterWidth, 12.5, 4.5, 40, 32,
                inner, outer, pixels, stride),
            BuildPartGeometry(5 + armCenterOffset, 2, 0, armWidth + 0.05, 12.05, 4.05,
                32, 48, armWidth, 12, 4, armOuterWidth, 12.5, 4.5, 48, 48,
                inner, outer, pixels, stride),
            BuildPartGeometry(-1.9, -9.975, -0.1, 4.05, 12.05, 4.05,
                0, 16, 4, 12, 4, 4.5, 12.5, 4.5, 0, 32,
                inner, outer, pixels, stride),
            BuildPartGeometry(1.9, -9.975, -0.1, 4.05, 12.05, 4.05,
                16, 48, 4, 12, 4, 4.5, 12.5, 4.5, 0, 48,
                inner, outer, pixels, stride)
        };
    }

    private void AttachPart(Model3DGroup frozenGeometry, Point3D pivot,
        params AxisAngleRotation3D[] rotations)
    {
        var part = new Model3DGroup();
        part.Children.Add(frozenGeometry);
        if (rotations.Length > 0)
            part.Transform = CreatePivotTransform(pivot, rotations);
        character.Children.Add(part);
    }

    private static Model3DGroup BuildPartGeometry(
        double x, double y, double z,
        double width, double height, double depth,
        int u, int v, int uvWidth, int uvHeight, int uvDepth,
        double outerWidth, double outerHeight, double outerDepth,
        int outerU, int outerV, Brush inner, Brush outer,
        byte[] pixels, int stride)
    {
        var part = new Model3DGroup();
        AddBox(part, x, y, z, width, height, depth,
            u, v, uvWidth, uvHeight, uvDepth, inner, false, pixels, stride);
        AddBox(part, x, y, z, outerWidth, outerHeight, outerDepth,
            outerU, outerV, uvWidth, uvHeight, uvDepth, outer, true, pixels, stride);
        part.Freeze();
        return part;
    }

    private static Transform3D CreatePivotTransform(Point3D pivot, AxisAngleRotation3D[] rotations)
    {
        var transform = new Transform3DGroup();
        transform.Children.Add(new TranslateTransform3D(-pivot.X, -pivot.Y, -pivot.Z));
        foreach (var rotation in rotations)
            transform.Children.Add(new RotateTransform3D(rotation));
        transform.Children.Add(new TranslateTransform3D(pivot.X, pivot.Y, pivot.Z));
        return transform;
    }

    private static void AddBox(Model3DGroup target, double cx, double cy, double cz,
        double width, double height, double depth,
        int u, int v, int w, int h, int d, Brush brush, bool overlay,
        byte[] skinPixels, int skinStride)
    {
        var x0 = cx - width / 2; var x1 = cx + width / 2;
        var y0 = cy - height / 2; var y1 = cy + height / 2;
        var z0 = cz - depth / 2; var z1 = cz + depth / 2;

        var top = Rect(u + d, v, u + d + w, v + d);
        var bottom = Rect(u + d + w, v, u + d + w * 2, v + d);
        var left = Rect(u, v + d, u + d, v + d + h);
        var front = Rect(u + d, v + d, u + d + w, v + d + h);
        var right = Rect(u + d + w, v + d, u + d + w + d, v + d + h);
        var back = Rect(u + w + d * 2, v + d, u + w * 2 + d * 2, v + d + h);

        AddFace(target, new Point3D(x1,y1,z1), new Point3D(x1,y1,z0), new Point3D(x1,y0,z1), new Point3D(x1,y0,z0), right, brush, skinPixels, skinStride, overlay: overlay);
        AddFace(target, new Point3D(x0,y1,z0), new Point3D(x0,y1,z1), new Point3D(x0,y0,z0), new Point3D(x0,y0,z1), left, brush, skinPixels, skinStride, overlay: overlay);
        AddFace(target, new Point3D(x0,y1,z0), new Point3D(x1,y1,z0), new Point3D(x0,y1,z1), new Point3D(x1,y1,z1), top, brush, skinPixels, skinStride, overlay: overlay);
        AddFace(target, new Point3D(x0,y0,z1), new Point3D(x1,y0,z1), new Point3D(x0,y0,z0), new Point3D(x1,y0,z0), bottom, brush, skinPixels, skinStride, flipV: true, overlay: overlay);
        AddFace(target, new Point3D(x0,y1,z1), new Point3D(x1,y1,z1), new Point3D(x0,y0,z1), new Point3D(x1,y0,z1), front, brush, skinPixels, skinStride, overlay: overlay);
        AddFace(target, new Point3D(x1,y1,z0), new Point3D(x0,y1,z0), new Point3D(x1,y0,z0), new Point3D(x0,y0,z0), back, brush, skinPixels, skinStride, overlay: overlay);
    }

    private static (int x1, int y1, int x2, int y2) Rect(int x1, int y1, int x2, int y2)
        => (x1, y1, x2, y2);

    private static void AddFace(Model3DGroup target, Point3D p00, Point3D p10, Point3D p01, Point3D p11,
        (int x1, int y1, int x2, int y2) r, Brush brush, byte[] skinPixels, int skinStride,
        bool flipV = false, bool overlay = false)
    {
        if (r.x1 < 0 || r.y1 < 0 || r.x2 > 64 || r.y2 > 64 || r.x2 <= r.x1 || r.y2 <= r.y1)
            throw new InvalidDataException($"UV face outside 64×64 atlas: {r}");

        var rows = r.y2 - r.y1;
        var columns = r.x2 - r.x1;
        var mesh = new MeshGeometry3D();

        for (var row = 0; row < rows; row++)
        {
            var sourceY = r.y1 + (flipV ? rows - 1 - row : row);
            var v = (sourceY + 0.5) / 64.0;
            var top = row / (double)rows;
            var bottom = (row + 1) / (double)rows;

            for (var column = 0; column < columns; column++)
            {
                var sourceX = r.x1 + column;
                var u = (sourceX + 0.5) / 64.0;
                if (overlay && skinPixels[sourceY * skinStride + sourceX * 4 + 3] == 0)
                    continue;

                var left = column / (double)columns;
                var right = (column + 1) / (double)columns;
                var cellTopLeft = InterpolateFacePoint(p00, p10, p01, p11, left, top);
                var cellTopRight = InterpolateFacePoint(p00, p10, p01, p11, right, top);
                var cellBottomLeft = InterpolateFacePoint(p00, p10, p01, p11, left, bottom);
                var cellBottomRight = InterpolateFacePoint(p00, p10, p01, p11, right, bottom);

                var index = mesh.Positions.Count;
                mesh.Positions.Add(cellTopLeft);
                mesh.Positions.Add(cellTopRight);
                mesh.Positions.Add(cellBottomLeft);
                mesh.Positions.Add(cellBottomRight);

                var texelCenter = new Point(u, v);
                mesh.TextureCoordinates.Add(texelCenter);
                mesh.TextureCoordinates.Add(texelCenter);
                mesh.TextureCoordinates.Add(texelCenter);
                mesh.TextureCoordinates.Add(texelCenter);

                mesh.TriangleIndices.Add(index);
                mesh.TriangleIndices.Add(index + 2);
                mesh.TriangleIndices.Add(index + 1);
                mesh.TriangleIndices.Add(index + 2);
                mesh.TriangleIndices.Add(index + 3);
                mesh.TriangleIndices.Add(index + 1);
            }
        }

        if (mesh.Positions.Count == 0)
            return;

        mesh.Freeze();
        var material = new DiffuseMaterial(brush);
        material.Freeze();
        var model = new GeometryModel3D(mesh, material);
        model.Freeze();
        target.Children.Add(model);
    }

    private static Point3D InterpolateFacePoint(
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

    private static Brush MakeBrush(BitmapSource bitmap)
    {
        var brush = new ImageBrush(bitmap)
        {
            Stretch = Stretch.Fill,
            TileMode = TileMode.None,
            Viewbox = new Rect(0, 0, 1, 1),
            ViewboxUnits = BrushMappingMode.RelativeToBoundingBox,
            // WPF 3D interprets texture coordinates in the brush viewport's
            // coordinate space. RelativeToBoundingBox remaps each face's UV
            // bounds to the whole image, making every face show the full skin.
            // Absolute preserves the atlas UVs (0..1) across all six faces.
            Viewport = new Rect(0, 0, 1, 1),
            ViewportUnits = BrushMappingMode.Absolute,
            AlignmentX = AlignmentX.Left,
            AlignmentY = AlignmentY.Top
        };
        brush.Freeze();
        return brush;
    }

    private static BitmapSource ConvertToBgra(BitmapSource source)
    {
        var converted = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
        converted.Freeze();
        return converted;
    }

    private static BitmapSource MakeBaseLayerOpaque(BitmapSource source)
    {
        var bgra = ConvertToBgra(source);
        var stride = bgra.PixelWidth * 4;
        var pixels = new byte[stride * bgra.PixelHeight];
        bgra.CopyPixels(pixels, stride, 0);
        for (var i = 3; i < pixels.Length; i += 4) pixels[i] = 255;
        var result = new WriteableBitmap(bgra.PixelWidth, bgra.PixelHeight, 96, 96, PixelFormats.Bgra32, null);
        result.WritePixels(new Int32Rect(0, 0, bgra.PixelWidth, bgra.PixelHeight), pixels, stride, 0);
        result.Freeze();
        return result;
    }

    private static bool IsSlim(BitmapSource bitmap)
    {
        // Java slim skins reserve transparent pixels in the second arm column.
        var pixel = new byte[4];
        bitmap.CopyPixels(new Int32Rect(54, 20, 1, 1), pixel, 4, 0);
        return pixel[3] == 0;
    }

    private static BitmapImage DecodeBitmap(string path)
    {
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.CreateOptions = BitmapCreateOptions.PreservePixelFormat;
        image.UriSource = new Uri(Path.GetFullPath(path));
        image.EndInit();
        image.Freeze();
        return image;
    }

    private void OnViewerLoaded(object sender, RoutedEventArgs e)
    {
        StartIdleAnimation();
        StartRandomIdleAnimations();
        lastHeadFrameTimestamp = Stopwatch.GetTimestamp();
        CompositionTarget.Rendering -= OnCompositionTargetRendering;
        CompositionTarget.Rendering += OnCompositionTargetRendering;

    }

    private void OnViewerUnloaded(object sender, RoutedEventArgs e)
    {
        CompositionTarget.Rendering -= OnCompositionTargetRendering;
        viewportRefreshOperation?.Abort();
        viewportRefreshOperation = null;
        StopIdleAnimation();
        StopRandomIdleAnimations();
        StopHeadTrackingAndReturn();
    }

    /// <summary>
    /// Recreates the Viewport3D host after a window activation. WPF can retain a
    /// stale 3D composition surface after minimize/restore; replacing only its
    /// ModelVisual3D child does not recreate that surface. The camera, model,
    /// skin meshes, materials and animation transforms remain owned by this
    /// control and are reused by the new viewport.
    /// </summary>
    public void RefreshAfterWindowActivation()
    {
        if (!IsLoaded || !IsVisible || PresentationSource.FromVisual(this) is null)
            return;

        if (viewportRefreshOperation?.Status == DispatcherOperationStatus.Pending)
            return;

        viewportRefreshOperation = Dispatcher.BeginInvoke(
            DispatcherPriority.Render,
            new Action(() =>
            {
                viewportRefreshOperation = null;
                if (!IsLoaded || !IsVisible || PresentationSource.FromVisual(this) is null)
                    return;

                interactionRoot.UpdateLayout();

                var oldViewport = viewport;
                var childIndex = interactionRoot.Children.IndexOf(oldViewport);
                if (childIndex < 0)
                    return;

                // A new Viewport3D alone is not sufficient after Windows changes
                // the desktop composition surface (minimize/restore, Win+Shift+S,
                // display-mode changes). Rebuild the Model3D graph as well so WPF
                // creates fresh GeometryModel3D, MeshGeometry3D and material
                // resources from the retained skin bitmap instead of reusing a
                // possibly stale graph from the previous D3D composition cycle.
                interactionRoot.Children.RemoveAt(childIndex);
                oldViewport.Camera = null;
                oldViewport.Children.Clear();

                RebuildSceneGraph();
                viewport = CreateViewport();
                interactionRoot.Children.Insert(childIndex, viewport);

                viewport.InvalidateMeasure();
                viewport.InvalidateArrange();
                viewport.InvalidateVisual();
                interactionRoot.InvalidateMeasure();
                interactionRoot.InvalidateArrange();
                interactionRoot.InvalidateVisual();
                interactionRoot.UpdateLayout();

                lastHeadFrameTimestamp = Stopwatch.GetTimestamp();
            }));
    }

    private PerspectiveCamera CreateCamera()
        => new()
        {
            Position = new Point3D(0, 0, cameraDistance),
            LookDirection = new Vector3D(0, 0, -cameraDistance),
            UpDirection = new Vector3D(0, 1, 0),
            FieldOfView = 35
        };

    private void RebuildSceneGraph()
    {
        // Recreate the scene graph only during an explicit activation recovery.
        // The skin bitmap and pixel buffer remain owned by this viewer.
        scene.Children.Clear();
        // Subtle burgundy ambient fill keeps shadowed skin tones connected to the sunset scene.
        scene.Children.Add(new AmbientLight(Color.FromRgb(92, 72, 78)));

        // The sun is behind and to the character's right. Direction points from
        // the light into the scene; the light itself stays in world coordinates.
        scene.Children.Add(new DirectionalLight(
            Color.FromRgb(224, 132, 92),
            new Vector3D(-0.58, -0.22, 1.0)));

        // Warm lanterns sit in front of the character, one on each side.
        scene.Children.Add(new PointLight
        {
            Color = Color.FromRgb(255, 174, 105),
            Position = new Point3D(-13, -1, 11),
            Range = 30,
            ConstantAttenuation = 1.0,
            LinearAttenuation = 0.025,
            QuadraticAttenuation = 0.004
        });
        scene.Children.Add(new PointLight
        {
            Color = Color.FromRgb(255, 174, 105),
            Position = new Point3D(13, -1, 11),
            Range = 30,
            ConstantAttenuation = 1.0,
            LinearAttenuation = 0.025,
            QuadraticAttenuation = 0.004
        });

        character.Children.Clear();
        var transformGroup = new Transform3DGroup();
        transformGroup.Children.Add(new RotateTransform3D(idleSway));
        transformGroup.Children.Add(new RotateTransform3D(randomBodyTilt));
        transformGroup.Children.Add(new RotateTransform3D(randomBodyYaw));
        transformGroup.Children.Add(pitchTransform);
        transformGroup.Children.Add(new RotateTransform3D(bodyFollowYaw));
        transformGroup.Children.Add(yawTransform);
        // Keep the player visually farther away without changing camera zoom
        // limits or wheel sensitivity. Scale the complete model around its center.
        transformGroup.Children.Add(new ScaleTransform3D(0.84, 0.84, 0.84));
        character.Transform = transformGroup;
        scene.Children.Add(character);
        RebuildCharacter();
    }

    private Viewport3D CreateViewport()
    {
        var result = new Viewport3D
        {
            Camera = camera,
            ClipToBounds = true,
            Focusable = true,
            IsHitTestVisible = false
        };
        result.Children.Add(new ModelVisual3D { Content = scene });
        return result;
    }

    private void OnCompositionTargetRendering(object? sender, EventArgs e)
    {
        var now = Stopwatch.GetTimestamp();
        var elapsed = (now - lastHeadFrameTimestamp) / (double)Stopwatch.Frequency;
        lastHeadFrameTimestamp = now;

        // Frame-rate-independent exponential smoothing. Unlike repeatedly
        // restarting a short animation from MouseMove, this never snaps.
        elapsed = Math.Clamp(elapsed, 0.0, 0.05);

        // Recompute the torso's follow target against the current base yaw.
        // This also stays correct while the manual-orbit reset animation is
        // easing the body back toward its authored -18° preview pose.
        if (pointerInside)
        {
            var requiredHeadAtNeutralBody = desiredLookYaw - yaw.Angle;
            var headAtLimit = Math.Clamp(
                requiredHeadAtNeutralBody, -MaxHeadYaw, MaxHeadYaw);
            targetBodyFollowYaw = requiredHeadAtNeutralBody - headAtLimit;
        }
        else
        {
            targetBodyFollowYaw = 0;
        }

        // The head leads; the torso reacts more slowly after the head reaches
        // its yaw limit, producing a game-like follow-through.
        var bodyBlend = 1.0 - Math.Exp(-elapsed / 0.34);
        bodyFollowYaw.Angle += (targetBodyFollowYaw - bodyFollowYaw.Angle) * bodyBlend;

        if (pointerInside)
            targetHeadYaw = Math.Clamp(
                desiredLookYaw - yaw.Angle - bodyFollowYaw.Angle,
                -MaxHeadYaw, MaxHeadYaw);
        else
            targetHeadYaw = 0;

        var headBlend = 1.0 - Math.Exp(-elapsed / 0.105);
        headLookYaw.Angle += (targetHeadYaw - headLookYaw.Angle) * headBlend;
        headLookPitch.Angle += (targetHeadPitch - headLookPitch.Angle) * headBlend;
    }

    private void StartIdleAnimation()
    {
        Animate(idleSway, AxisAngleRotation3D.AngleProperty, -0.45, 0.45, 3.8);
        Animate(headIdleRotation, AxisAngleRotation3D.AngleProperty, -0.75, 0.75, 4.6);
        Animate(rightArmIdleRotation, AxisAngleRotation3D.AngleProperty, -1.35, 1.35, 3.1);
        Animate(leftArmIdleRotation, AxisAngleRotation3D.AngleProperty, 1.35, -1.35, 3.1);
        Animate(rightLegIdleRotation, AxisAngleRotation3D.AngleProperty, -0.35, 0.35, 4.2);
        Animate(leftLegIdleRotation, AxisAngleRotation3D.AngleProperty, 0.35, -0.35, 4.2);
    }

    private void StartRandomIdleAnimations()
    {
        randomIdleTimer.Tick -= OnRandomIdleTimerTick;
        randomIdleTimer.Tick += OnRandomIdleTimerTick;
        ScheduleNextRandomIdleAnimation();
        randomIdleTimer.Start();
    }

    private void ScheduleNextRandomIdleAnimation()
    {
        // Leave a natural quiet interval between gestures. Each scene lasts
        // about four to six seconds, so the character never feels busy.
        randomIdleTimer.Interval = TimeSpan.FromSeconds(Random.Shared.Next(14, 25));
    }

    private void OnRandomIdleTimerTick(object? sender, EventArgs e)
    {
        randomIdleTimer.Stop();
        if (!IsLoaded || dragging || pointerInside)
        {
            ScheduleNextRandomIdleAnimation();
            randomIdleTimer.Start();
            return;
        }

        PlayRandomIdleAnimation(Random.Shared.Next(5));
        ScheduleNextRandomIdleAnimation();
        randomIdleTimer.Start();
    }

    private void PlayRandomIdleAnimation(int gesture)
    {
        // All gestures use staged keyframes: anticipation, a slow expressive
        // movement, a short natural hold, and a longer settle. Angles stay
        // deliberately small so the model never snaps between poses.
        switch (gesture)
        {
            case 0: // Curious glance: notice something, inspect it, then look ahead.
                AnimateGesture(randomHeadYaw, AxisAngleRotation3D.AngleProperty, 4.4,
                    (0, 0), (1.05, -12), (1.85, -12), (3.05, 6), (4.4, 0));
                AnimateGesture(randomHeadPitch, AxisAngleRotation3D.AngleProperty, 4.4,
                    (0, 0), (1.1, -4), (2.0, -2), (3.1, 1), (4.4, 0));
                AnimateGesture(randomBodyYaw, AxisAngleRotation3D.AngleProperty, 4.4,
                    (0, 0), (1.35, -2.5), (2.1, -2.5), (4.4, 0));
                break;

            case 1: // Inspect hands: lower the gaze and subtly bring the hands forward.
                AnimateGesture(randomHeadPitch, AxisAngleRotation3D.AngleProperty, 5.0,
                    (0, 0), (1.25, -9), (2.55, -9), (3.65, -3), (5.0, 0));
                AnimateGesture(randomHeadYaw, AxisAngleRotation3D.AngleProperty, 5.0,
                    (0, 0), (1.35, 2), (2.4, 2), (5.0, 0));
                AnimateGesture(randomRightArmSwing, AxisAngleRotation3D.AngleProperty, 5.0,
                    (0, 0), (1.45, -7), (2.55, -7), (3.8, -2), (5.0, 0));
                AnimateGesture(randomLeftArmSwing, AxisAngleRotation3D.AngleProperty, 5.0,
                    (0, 0), (1.65, -5), (2.6, -5), (3.9, -1), (5.0, 0));
                break;

            case 2: // Easy stretch: shoulders open gradually, pause, then relax.
                AnimateGesture(randomRightArm, AxisAngleRotation3D.AngleProperty, 5.4,
                    (0, 0), (1.55, -8), (2.65, -8), (4.0, -3), (5.4, 0));
                AnimateGesture(randomLeftArm, AxisAngleRotation3D.AngleProperty, 5.4,
                    (0, 0), (1.7, 8), (2.7, 8), (4.1, 3), (5.4, 0));
                AnimateGesture(randomRightArmSwing, AxisAngleRotation3D.AngleProperty, 5.4,
                    (0, 0), (1.7, 2), (2.8, 2), (5.4, 0));
                AnimateGesture(randomLeftArmSwing, AxisAngleRotation3D.AngleProperty, 5.4,
                    (0, 0), (1.85, 2), (2.9, 2), (5.4, 0));
                AnimateGesture(randomBodyTilt, AxisAngleRotation3D.AngleProperty, 5.4,
                    (0, 0), (1.7, -1.8), (2.7, -1.8), (4.0, 0.8), (5.4, 0));
                break;

            case 3: // Shift weight: a relaxed change of stance, not a sudden twitch.
                AnimateGesture(randomBodyTilt, AxisAngleRotation3D.AngleProperty, 5.2,
                    (0, 0), (1.45, -2.2), (2.2, -2.2), (3.65, 2.0), (4.25, 1.2), (5.2, 0));
                AnimateGesture(randomRightArmSwing, AxisAngleRotation3D.AngleProperty, 5.2,
                    (0, 0), (1.65, 3), (2.3, 3), (3.7, -2), (5.2, 0));
                AnimateGesture(randomLeftArmSwing, AxisAngleRotation3D.AngleProperty, 5.2,
                    (0, 0), (1.75, -2), (2.4, -2), (3.75, 3), (5.2, 0));
                AnimateGesture(randomHeadYaw, AxisAngleRotation3D.AngleProperty, 5.2,
                    (0, 0), (1.7, 2), (2.5, 2), (3.9, -2), (5.2, 0));
                break;

            default: // Look over the shoulder: head leads, torso follows, then unwinds.
                AnimateGesture(randomHeadYaw, AxisAngleRotation3D.AngleProperty, 5.1,
                    (0, 0), (0.95, 15), (1.95, 15), (3.0, 7), (4.0, 0), (5.1, 0));
                AnimateGesture(randomBodyYaw, AxisAngleRotation3D.AngleProperty, 5.1,
                    (0, 0), (1.55, 3.5), (2.15, 3.5), (3.45, 1.5), (5.1, 0));
                AnimateGesture(randomHeadPitch, AxisAngleRotation3D.AngleProperty, 5.1,
                    (0, 0), (1.2, 2), (2.2, 2), (3.5, 0), (5.1, 0));
                break;
        }
    }

    private static void AnimateGesture(
        Animatable target,
        DependencyProperty property,
        double durationSeconds,
        params (double At, double Value)[] keys)
    {
        var animation = new DoubleAnimationUsingKeyFrames
        {
            Duration = TimeSpan.FromSeconds(durationSeconds),
            FillBehavior = FillBehavior.Stop
        };

        foreach (var key in keys)
        {
            animation.KeyFrames.Add(new EasingDoubleKeyFrame(
                key.Value,
                KeyTime.FromTimeSpan(TimeSpan.FromSeconds(key.At)),
                new SineEase { EasingMode = EasingMode.EaseInOut }));
        }

        target.BeginAnimation(property, animation, HandoffBehavior.SnapshotAndReplace);
    }

    private void StopRandomIdleAnimations()
    {
        randomIdleTimer.Stop();
        randomIdleTimer.Tick -= OnRandomIdleTimerTick;

        randomHeadYaw.BeginAnimation(AxisAngleRotation3D.AngleProperty, null);
        randomHeadPitch.BeginAnimation(AxisAngleRotation3D.AngleProperty, null);
        randomRightArm.BeginAnimation(AxisAngleRotation3D.AngleProperty, null);
        randomLeftArm.BeginAnimation(AxisAngleRotation3D.AngleProperty, null);
        randomRightArmSwing.BeginAnimation(AxisAngleRotation3D.AngleProperty, null);
        randomLeftArmSwing.BeginAnimation(AxisAngleRotation3D.AngleProperty, null);
        randomBodyTilt.BeginAnimation(AxisAngleRotation3D.AngleProperty, null);
        randomBodyYaw.BeginAnimation(AxisAngleRotation3D.AngleProperty, null);
    }

    private static void Animate(
        Animatable target, DependencyProperty property,
        double from, double to, double seconds)
    {
        var animation = new DoubleAnimation
        {
            From = from,
            To = to,
            Duration = TimeSpan.FromSeconds(seconds),
            AutoReverse = true,
            RepeatBehavior = RepeatBehavior.Forever,
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
        };

        target.BeginAnimation(property, animation, HandoffBehavior.SnapshotAndReplace);
    }

    private void StopIdleAnimation()
    {
        idleSway.BeginAnimation(AxisAngleRotation3D.AngleProperty, null);
        headIdleRotation.BeginAnimation(AxisAngleRotation3D.AngleProperty, null);
        rightArmIdleRotation.BeginAnimation(AxisAngleRotation3D.AngleProperty, null);
        leftArmIdleRotation.BeginAnimation(AxisAngleRotation3D.AngleProperty, null);
        rightLegIdleRotation.BeginAnimation(AxisAngleRotation3D.AngleProperty, null);
        leftLegIdleRotation.BeginAnimation(AxisAngleRotation3D.AngleProperty, null);
    }

    private void OnViewportMouseEnter(object sender, MouseEventArgs e)
    {
        if (!dragging)
            UpdateHeadLook(e.GetPosition(inputSurface));
    }

    private void OnViewportMouseLeave(object sender, MouseEventArgs e)
    {
        if (!dragging)
        {
            pointerInside = false;
            desiredLookYaw = 0;
            targetBodyFollowYaw = 0;
            targetHeadYaw = 0;
            targetHeadPitch = 0;
        }
    }

    private Rect GetHeadTrackingZone()
    {
        var width = viewport.ActualWidth * TrackingZoneWidth;
        var height = viewport.ActualHeight * TrackingZoneHeight;
        return new Rect(
            (viewport.ActualWidth - width) / 2.0,
            (viewport.ActualHeight - height) / 2.0,
            width,
            height);
    }

    private void UpdateHeadLook(Point pointer)
    {
        if (dragging || viewport.ActualWidth <= 0 || viewport.ActualHeight <= 0)
            return;

        var zone = GetHeadTrackingZone();
        if (!zone.Contains(pointer))
        {
            // Only start a recenter once when crossing the invisible boundary.
            if (pointerInside)
            {
                desiredLookYaw = 0;
                targetBodyFollowYaw = 0;
                targetHeadYaw = 0;
                targetHeadPitch = 0;
            }
            pointerInside = false;
            return;
        }

        pointerInside = true;

        // Map the cursor to -1..+1 across the complete preview panel. The
        // transparent inputSurface spans the full control, including empty corners.
        var nx = Math.Clamp(((pointer.X - zone.Left) / zone.Width - 0.5) * 2.0, -1.0, 1.0);
        var ny = Math.Clamp(((pointer.Y - zone.Top) / zone.Height - 0.5) * 2.0, -1.0, 1.0);
        nx = Math.Abs(nx) < 0.035 ? 0 : Math.Sign(nx) * Math.Pow(Math.Abs(nx), 1.18);
        ny = Math.Abs(ny) < 0.035 ? 0 : Math.Sign(ny) * Math.Pow(Math.Abs(ny), 1.18);

        // Cursor angle is measured from the camera's zero line, not from the
        // model's authored -18° preview pose. The head turns first; only the
        // excess beyond MaxHeadYaw is passed to the torso.
        desiredLookYaw = nx * MaxCursorYaw;
        var requiredHeadAtNeutralBody = desiredLookYaw - yaw.Angle;
        var headAtLimit = Math.Clamp(
            requiredHeadAtNeutralBody, -MaxHeadYaw, MaxHeadYaw);
        targetBodyFollowYaw = requiredHeadAtNeutralBody - headAtLimit;
        targetHeadYaw = Math.Clamp(
            desiredLookYaw - yaw.Angle - bodyFollowYaw.Angle,
            -MaxHeadYaw, MaxHeadYaw);

        // In WPF's positive X rotation the face tilts downward. Screen Y grows
        // downward too, therefore top-of-panel => negative pitch (look up),
        // bottom-of-panel => positive pitch (look down).
        targetHeadPitch = ny * 18.0;
    }

    private static void AnimateTo(
        Animatable target, DependencyProperty property, double destination, TimeSpan duration)
    {
        var current = (double)target.GetValue(property);
        var animation = new DoubleAnimation
        {
            From = current,
            To = destination,
            Duration = duration,
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
        };
        target.BeginAnimation(property, animation, HandoffBehavior.SnapshotAndReplace);
    }

    private void StopHeadTrackingAndReturn()
    {
        pointerInside = false;
        desiredLookYaw = 0;
        targetBodyFollowYaw = 0;
        targetHeadYaw = 0;
        targetHeadPitch = 0;
    }

    private static void StopAnimationPreservingCurrentValue(
        Animatable target, DependencyProperty property)
    {
        var current = (double)target.GetValue(property);
        target.BeginAnimation(property, null);
        target.SetValue(property, current);
    }

    private void OnMouseDown(object sender, MouseButtonEventArgs e)
    {
        // Explicit drag takes precedence over cursor-following. Transfer the
        // automatic torso-follow offset into the manual yaw to avoid a jump.
        yaw.Angle += bodyFollowYaw.Angle;
        bodyFollowYaw.Angle = 0;
        pointerInside = false;
        StopHeadTrackingAndReturn();
        StopAnimationPreservingCurrentValue(yaw, AxisAngleRotation3D.AngleProperty);
        StopAnimationPreservingCurrentValue(pitch, AxisAngleRotation3D.AngleProperty);

        dragging = true;
        dragStart = e.GetPosition(inputSurface);
        inputSurface.CaptureMouse();
        e.Handled = true;
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        if (dragging)
        {
            var p = e.GetPosition(inputSurface);
            yaw.Angle = (yaw.Angle + (p.X - dragStart.X) * 0.65) % 360;
            pitch.Angle = Math.Clamp(pitch.Angle + (p.Y - dragStart.Y) * 0.45, -75, 75);
            dragStart = p;
            return;
        }

        // Evaluate every mouse move within the viewport. pointerInside tracks
        // membership in the active zone, not membership in the whole control;
        // gating on it here would prevent entry from the outer edge.
        UpdateHeadLook(e.GetPosition(inputSurface));
    }

    private void OnMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (!dragging)
            return;

        dragging = false;
        inputSurface.ReleaseMouseCapture();

        // After manual inspection, ease the full model back to its authored
        // front-facing pose. Cursor tracking may resume after the recenter starts.
        AnimateTo(yaw, AxisAngleRotation3D.AngleProperty, DefaultYaw, TimeSpan.FromMilliseconds(720));
        AnimateTo(pitch, AxisAngleRotation3D.AngleProperty, DefaultPitch, TimeSpan.FromMilliseconds(620));
        targetBodyFollowYaw = 0;

        pointerInside = false;
        if (inputSurface.IsMouseOver)
            UpdateHeadLook(e.GetPosition(inputSurface));
        else
        {
            targetHeadYaw = 0;
            targetHeadPitch = 0;
        }

        e.Handled = true;
    }

    private void OnMouseWheel(object sender, MouseWheelEventArgs e)
    {
        cameraDistance = Math.Clamp(cameraDistance - e.Delta / 120.0 * 3.5, MinCameraDistance, MaxCameraDistance);
        camera.Position = new Point3D(0, 0, cameraDistance);
        camera.LookDirection = new Vector3D(0, 0, -cameraDistance);
        ZoomChanged?.Invoke(ZoomFactor);
        e.Handled = true;
    }
}
