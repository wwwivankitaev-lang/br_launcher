using System;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BloodrusherLauncher;

public enum LeafParticleDepth
{
    Far,
    Middle,
    Near
}

/// <summary>
/// Animated red pixel leaves loaded from the five supplied WebP resources.
/// </summary>
public sealed class LeafParticleLayer : FrameworkElement
{
    // The source sprites contain detailed pixel-art silhouettes. A 20 px
    // base made them read as tiny specks in the launcher; 38 px keeps their
    // pixel edges crisp while giving each depth layer a clearly visible size.
    private const double BaseSpriteSize = 38;
    private readonly BitmapSource[] sprites;
    private readonly Particle[] particles;
    private readonly LeafParticleDepth depth;
    private readonly double minimumScale;
    private readonly double maximumScale;
    private readonly double minimumSpeed;
    private readonly double maximumSpeed;
    private readonly double horizontalDrift;
    private long previousTimestamp;
    private bool particlesInitialized;

    public LeafParticleLayer(LeafParticleDepth depth, BitmapSource[] preparedSprites)
    {
        ArgumentNullException.ThrowIfNull(preparedSprites);
        if (preparedSprites.Length == 0)
            throw new ArgumentException("At least one prepared leaf sprite is required.", nameof(preparedSprites));

        this.depth = depth;
        sprites = preparedSprites;
        IsHitTestVisible = false;
        Focusable = false;
        ClipToBounds = true;
        SnapsToDevicePixels = true;
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor);
        RenderOptions.SetEdgeMode(this, EdgeMode.Aliased);

        (int count, double minScale, double maxScale, double minSpeed,
            double maxSpeed, double drift) = depth switch
        {
            LeafParticleDepth.Far => (10, 0.55, 0.75, 9, 17, 5),
            LeafParticleDepth.Middle => (3, 0.85, 1.20, 17, 29, 10),
            _ => (3, 1.25, 1.65, 27, 46, 16)
        };

        minimumScale = minScale;
        maximumScale = maxScale;
        minimumSpeed = minSpeed;
        maximumSpeed = maxSpeed;
        horizontalDrift = drift;
        particles = new Particle[count];

        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        previousTimestamp = Stopwatch.GetTimestamp();
        InitializeParticlesWhenSized();
        CompositionTarget.Rendering -= OnRendering;
        CompositionTarget.Rendering += OnRendering;
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        CompositionTarget.Rendering -= OnRendering;
    }

    private void OnRendering(object? sender, EventArgs e)
    {
        var now = Stopwatch.GetTimestamp();
        var elapsed = (now - previousTimestamp) / (double)Stopwatch.Frequency;
        previousTimestamp = now;
        elapsed = Math.Clamp(elapsed, 0, 0.05);

        if (ActualWidth <= 0 || ActualHeight <= 0)
            return;

        if (!particlesInitialized)
            InitializeParticlesWhenSized();

        if (!particlesInitialized)
            return;

        for (var i = 0; i < particles.Length; i++)
        {
            var particle = particles[i];
            particle.Age += elapsed;

            if (depth == LeafParticleDepth.Middle && particle.Landed)
            {
                particle.LandingAge += elapsed;
                particle.Opacity = particle.LandingAge <= 1.0
                    ? 1.0
                    : Math.Clamp(1.0 - (particle.LandingAge - 1.0) / 0.8, 0.0, 1.0);

                if (particle.LandingAge >= 1.8)
                {
                    var replacement = CreateParticle(randomizeY: false);
                    replacement.Y = -12 * replacement.Scale;
                    replacement.X = Random.Shared.NextDouble() * ActualWidth;
                    particles[i] = replacement;
                }
                continue;
            }

            particle.X += (particle.Drift +
                Math.Sin(particle.Age * particle.WobbleFrequency + particle.Phase)
                * particle.WobbleAmplitude) * elapsed;
            particle.Y += particle.Speed * elapsed;
            particle.Angle += particle.Spin * elapsed;

            if (depth == LeafParticleDepth.Middle && particle.Y >= particle.LandingY)
            {
                particle.Y = particle.LandingY;
                particle.Landed = true;
                particle.LandingAge = 0;
                particle.Opacity = 1.0;
                continue;
            }

            if (particle.Y > ActualHeight + 24 * particle.Scale)
            {
                var replacement = CreateParticle(randomizeY: false);
                replacement.Y = -12 * replacement.Scale;
                replacement.X = Random.Shared.NextDouble() * ActualWidth;
                particles[i] = replacement;
            }
            else if (particle.X < -32)
            {
                particle.X = ActualWidth + 20;
            }
            else if (particle.X > ActualWidth + 32)
            {
                particle.X = -20;
            }
        }

        InvalidateVisual();
    }

    private void InitializeParticlesWhenSized()
    {
        if (particlesInitialized || ActualWidth <= 0 || ActualHeight <= 0)
            return;

        var columns = (int)Math.Ceiling(Math.Sqrt(particles.Length));
        var rows = (int)Math.Ceiling(particles.Length / (double)columns);
        var cells = Enumerable.Range(0, columns * rows).ToArray();
        for (var i = cells.Length - 1; i > 0; i--)
        {
            var j = Random.Shared.Next(i + 1);
            (cells[i], cells[j]) = (cells[j], cells[i]);
        }

        for (var i = 0; i < particles.Length; i++)
        {
            var column = cells[i] % columns;
            var row = cells[i] / columns;
            var particle = CreateParticle(randomizeY: false);
            particle.X = (column + 0.15 + Random.Shared.NextDouble() * 0.7) * ActualWidth / columns;
            particle.Y = (row + 0.15 + Random.Shared.NextDouble() * 0.7) * ActualHeight / rows;
            particles[i] = particle;
        }

        particlesInitialized = true;
    }

    private Particle CreateParticle(bool randomizeY)
    {
        var scale = minimumScale + Random.Shared.NextDouble() * (maximumScale - minimumScale);
        return new Particle
        {
            X = Random.Shared.NextDouble() * Math.Max(ActualWidth, 1),
            Y = randomizeY ? Random.Shared.NextDouble() * Math.Max(ActualHeight, 1) : -24,
            Scale = scale,
            ShapeIndex = Random.Shared.Next(sprites.Length),
            Speed = minimumSpeed + Random.Shared.NextDouble() * (maximumSpeed - minimumSpeed),
            Drift = (Random.Shared.NextDouble() - 0.5) * horizontalDrift,
            WobbleAmplitude = 5 + Random.Shared.NextDouble() * 11,
            WobbleFrequency = 0.55 + Random.Shared.NextDouble() * 0.8,
            Phase = Random.Shared.NextDouble() * Math.PI * 2,
            Angle = Random.Shared.NextDouble() * 360,
            Spin = (Random.Shared.NextDouble() - 0.5) * 48,
            LandingY = ActualHeight * (0.70 + Random.Shared.NextDouble() * 0.20),
            Opacity = 1.0
        };
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);
        if (!particlesInitialized || sprites.Length == 0)
            return;

        foreach (var particle in particles)
        {
            if (particle is null || (uint)particle.ShapeIndex >= (uint)sprites.Length)
                continue;

            var sprite = sprites[particle.ShapeIndex];
            if (sprite is null)
                continue;

            var size = BaseSpriteSize * particle.Scale;
            drawingContext.PushOpacity(particle.Opacity);
            drawingContext.PushTransform(new RotateTransform(particle.Angle, particle.X, particle.Y));
            drawingContext.DrawImage(
                sprite,
                new Rect(particle.X - size / 2, particle.Y - size / 2, size, size));
            drawingContext.Pop();
            drawingContext.Pop();
        }
    }

    private sealed class Particle
    {
        public double X;
        public double Y;
        public double Scale;
        public int ShapeIndex;
        public double Speed;
        public double Drift;
        public double WobbleAmplitude;
        public double WobbleFrequency;
        public double Phase;
        public double Angle;
        public double Spin;
        public double Age;
        public double LandingY;
        public double LandingAge;
        public double Opacity;
        public bool Landed;
    }
}
