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
    private readonly Border inputSurface;
    private readonly Grid interactionRoot;
    private readonly PerspectiveCamera camera;
    private Model3DGroup character = new();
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
    private bool viewerRunning;

    public string ModelType { get; private set; } = "classic";
    public BitmapSource? SkinSource => currentSkin;
    public double ZoomFactor => DefaultCameraDistance / cameraDistance;
    public event Action<double>? ZoomChanged;

    /// <summary>
    /// Number of independently transformed Minecraft body-part groups.
    /// </summary>
    public int RenderedPartCount => character.Children.Count;
    internal bool IsViewerRunning => viewerRunning;

    public void SetZoomFactor(double zoomFactor)
    {
        var safeZoom = double.IsFinite(zoomFactor)
            ? Math.Clamp(zoomFactor, MinecraftSkinViewerState.DefaultZoomFactor,
                MinecraftSkinViewerState.MaximumZoomFactor)
            : MinecraftSkinViewerState.DefaultZoomFactor;
        cameraDistance = DefaultCameraDistance / safeZoom;
        camera.Position = new Point3D(0, 0, cameraDistance);
        camera.LookDirection = new Vector3D(0, 0, -cameraDistance);
    }

    public MinecraftSkinViewerState CaptureViewState()
        => new MinecraftSkinViewerState(ZoomFactor, yaw.Angle + bodyFollowYaw.Angle, pitch.Angle).Normalize();

    public void RestoreViewState(MinecraftSkinViewerState viewState)
    {
        var state = viewState.Normalize();
        yaw.BeginAnimation(AxisAngleRotation3D.AngleProperty, null);
        pitch.BeginAnimation(AxisAngleRotation3D.AngleProperty, null);
        bodyFollowYaw.BeginAnimation(AxisAngleRotation3D.AngleProperty, null);
        yaw.Angle = state.YawAngle;
        pitch.Angle = state.PitchAngle;
        bodyFollowYaw.Angle = 0;
        pointerInside = false;
        dragging = false;
        desiredLookYaw = 0;
        targetBodyFollowYaw = 0;
        targetHeadYaw = 0;
        targetHeadPitch = 0;
        SetZoomFactor(state.ZoomFactor);
    }

    public MinecraftSkinViewer(BitmapSource initialSkin)
        : this(PreparedMinecraftSkin.Prepare(initialSkin))
    {
    }

    internal MinecraftSkinViewer(PreparedMinecraftSkin initialSkin)
    {
        ArgumentNullException.ThrowIfNull(initialSkin);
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
        BuildSceneGraph();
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
        LoadPreparedSkin(initialSkin);
    }

    public async void OpenSkinDialog()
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

            var prepared = await Task.Run(() => PreparedMinecraftSkin.Prepare(bitmap));
            if (!IsLoaded)
                return;
            LoadPreparedSkin(prepared);
        }
        catch (Exception ex)
        {
            MessageBox.Show(Window.GetWindow(this), ex.Message, "Не удалось загрузить скин",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    public void LoadSkin(BitmapSource source)
    {
        var prepared = PreparedMinecraftSkin.Prepare(source);
        LoadPreparedSkin(prepared);
    }

    internal void LoadPreparedSkin(PreparedMinecraftSkin prepared)
    {
        ArgumentNullException.ThrowIfNull(prepared);

        // Only lightweight, mutable WPF wrappers and animation transforms are
        // assembled here. All expensive per-texel meshes and texture materials
        // arrive frozen from the background preparation service.
        var nextCharacter = BuildCharacter(prepared);
        var existingIndex = scene.Children.IndexOf(character);
        if (existingIndex < 0)
            throw new InvalidOperationException("The character model is detached from the preview scene.");

        scene.Children[existingIndex] = nextCharacter;
        character = nextCharacter;
        currentSkin = prepared.Skin;
        ModelType = prepared.ModelType;
    }

    private Model3DGroup CreateCharacterRoot()
    {
        var root = new Model3DGroup();
        var transformGroup = new Transform3DGroup();
        transformGroup.Children.Add(new RotateTransform3D(idleSway));
        transformGroup.Children.Add(new RotateTransform3D(randomBodyTilt));
        transformGroup.Children.Add(new RotateTransform3D(randomBodyYaw));
        transformGroup.Children.Add(pitchTransform);
        transformGroup.Children.Add(new RotateTransform3D(bodyFollowYaw));
        transformGroup.Children.Add(yawTransform);
        transformGroup.Children.Add(new ScaleTransform3D(0.84, 0.84, 0.84));
        root.Transform = transformGroup;
        return root;
    }

    private Model3DGroup BuildCharacter(PreparedMinecraftSkin prepared)
    {
        var target = CreateCharacterRoot();
        foreach (var preparedPart in prepared.Parts)
        {
            var part = new Model3DGroup();
            foreach (var face in preparedPart.Faces)
                part.Children.Add(new GeometryModel3D(face.Geometry, face.Material));

            var rotations = GetPartRotations(preparedPart.Kind);
            if (rotations.Length > 0)
                part.Transform = CreatePivotTransform(preparedPart.Pivot, rotations);
            target.Children.Add(part);
        }

        return target;
    }

    private AxisAngleRotation3D[] GetPartRotations(MinecraftSkinPartKind kind)
        => kind switch
        {
            MinecraftSkinPartKind.Head =>
            [
                headIdleRotation, headLookYaw, headLookPitch,
                randomHeadYaw, randomHeadPitch
            ],
            MinecraftSkinPartKind.RightArm =>
                [rightArmIdleRotation, randomRightArm, randomRightArmSwing],
            MinecraftSkinPartKind.LeftArm =>
                [leftArmIdleRotation, randomLeftArm, randomLeftArmSwing],
            MinecraftSkinPartKind.RightLeg => [rightLegIdleRotation],
            MinecraftSkinPartKind.LeftLeg => [leftLegIdleRotation],
            _ => Array.Empty<AxisAngleRotation3D>()
        };

    private static Transform3D CreatePivotTransform(
        Point3D pivot, AxisAngleRotation3D[] rotations)
    {
        var transform = new Transform3DGroup();
        transform.Children.Add(new TranslateTransform3D(-pivot.X, -pivot.Y, -pivot.Z));
        foreach (var rotation in rotations)
            transform.Children.Add(new RotateTransform3D(rotation));
        transform.Children.Add(new TranslateTransform3D(pivot.X, pivot.Y, pivot.Z));
        return transform;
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
        if (viewerRunning)
            return;

        viewerRunning = true;
        StopIdleAnimation();
        StopRandomIdleAnimations();
        StopHeadTrackingAndReturn();
        lastHeadFrameTimestamp = Stopwatch.GetTimestamp();
        StartIdleAnimation();
        StartRandomIdleAnimations();
        CompositionTarget.Rendering -= OnCompositionTargetRendering;
        CompositionTarget.Rendering += OnCompositionTargetRendering;
    }

    private void OnViewerUnloaded(object sender, RoutedEventArgs e)
    {
        if (!viewerRunning)
            return;

        viewerRunning = false;
        CompositionTarget.Rendering -= OnCompositionTargetRendering;
        StopIdleAnimation();
        StopRandomIdleAnimations();
        dragging = false;
        if (inputSurface.IsMouseCaptured)
            inputSurface.ReleaseMouseCapture();
        StopHeadTrackingAndReturn();
    }

    private PerspectiveCamera CreateCamera()
        => new()
        {
            Position = new Point3D(0, 0, cameraDistance),
            LookDirection = new Vector3D(0, 0, -cameraDistance),
            UpDirection = new Vector3D(0, 1, 0),
            FieldOfView = 35
        };

    private void BuildSceneGraph()
    {
        // Create the persistent scene root once. Skin-specific geometry is built
        // separately and swapped transactionally by LoadSkin().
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

        character = CreateCharacterRoot();
        scene.Children.Add(character);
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
