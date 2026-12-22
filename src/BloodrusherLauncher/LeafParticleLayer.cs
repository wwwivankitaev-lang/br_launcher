using System;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace BloodrusherLauncher;

public enum LeafParticleDepth
{
    Far,
    Middle,
    Near
}

/// <summary>
/// Pixel-art autumn leaves rendered in a separate compositing plane.
/// Separate instances are placed behind the foreground artwork, between
/// that artwork and the player, and in front of the player.
/// </summary>
public sealed class LeafParticleLayer : FrameworkElement
{
    // Ten hand-authored 8x8 pixel silhouettes. Digits map to the warm leaf palette;
    // zero is transparent. Keeping the masks pixel-aligned avoids blurred edges.
    private static readonly string[][] LeafShapes =
    {
        new[] { "00011000", "00122100", "01233210", "12344321", "01233210", "00122100", "00011000", "00001000" },
        new[] { "00001000", "00012100", "00123210", "01234321", "12343210", "01232100", "00121000", "00010000" },
        new[] { "00000000", "00011000", "00122100", "01233210", "12344321", "01233210", "00122100", "00011000" },
        new[] { "00000000", "00110000", "01221000", "12332100", "01233210", "00123321", "00012310", "00001000" },
        new[] { "00010000", "00121000", "01232100", "12343210", "01234321", "00123310", "00012100", "00001000" },
        new[] { "00000000", "00010000", "00121000", "01232100", "12343210", "01232100", "00121000", "00010000" },
        new[] { "00000000", "00011000", "00122100", "01233210", "12344321", "00133210", "00012100", "00001000" },
        new[] { "00001000", "00012100", "00123210", "01234321", "12343210", "01232100", "00121000", "00010000" },
        new[] { "00000000", "00100000", "01210000", "12321000", "01232100", "00123210", "00012321", "00001210" },
        new[] { "00000000", "00011000", "00123100", "01234310", "12343210", "01232100", "00121000", "00010000" }
    };

    private readonly Particle[] particles;
    private readonly LeafParticleDepth depth;
    private readonly double minimumScale;
    private readonly double maximumScale;
    private readonly double minimumSpeed;
    private readonly double maximumSpeed;
    private readonly double horizontalDrift;
    private readonly double cellSize;
    private readonly Brush[] palette;
    private long previousTimestamp;
    private bool particlesInitialized;

    public LeafParticleLayer(LeafParticleDepth depth)
    {
        this.depth = depth;
        IsHitTestVisible = false;
        Focusable = false;
        ClipToBounds = true;

        (int count, double minScale, double maxScale, double minSpeed,
            double maxSpeed, double drift, double pixelSize, byte alpha) = depth switch
        {
            LeafParticleDepth.Far => (10, 0.34, 0.52, 9, 17, 5, 1.55, (byte)150),
            LeafParticleDepth.Middle => (3, 0.62, 0.92, 17, 29, 10, 1.65, (byte)205),
            _ => (3, 1.05, 1.62, 27, 46, 16, 1.8, (byte)235)
        };

        minimumScale = minScale;
        maximumScale = maxScale;
        minimumSpeed = minSpeed;
        maximumSpeed = maxSpeed;
        horizontalDrift = drift;
        cellSize = pixelSize;
        palette = CreatePalette(alpha);
        particles = new Particle[count];

        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private static Brush[] CreatePalette(byte alpha)
    {
        var colors = new[]
        {
            Color.FromArgb(0, 0, 0, 0),
            Color.FromArgb(alpha, 74, 18, 29),
            Color.FromArgb(alpha, 112, 20, 35),
            Color.FromArgb(alpha, 157, 27, 39),
            Color.FromArgb(alpha, 190, 38, 43)
        };

        var brushes = new Brush[colors.Length];
        for (var i = 0; i < colors.Length; i++)
        {
            var brush = new SolidColorBrush(colors[i]);
            brush.Freeze();
            brushes[i] = brush;
        }

        return brushes;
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

            if (particle.Y > ActualHeight + 36 * particle.Scale)
            {
                var replacement = CreateParticle(randomizeY: false);
                replacement.Y = -12 * replacement.Scale;
                replacement.X = Random.Shared.NextDouble() * ActualWidth;
                particles[i] = replacement;
            }
            else if (particle.X < -48)
            {
                particle.X = ActualWidth + 24;
            }
            else if (particle.X > ActualWidth + 48)
            {
                particle.X = -24;
            }
        }

        InvalidateVisual();
    }

    private void InitializeParticlesWhenSized()
    {
        if (particlesInitialized || ActualWidth <= 0 || ActualHeight <= 0)
            return;

        // Stratify particles across a shuffled grid so the first frame is spread
        // over the full layer instead of clustering near the origin before layout.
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
        var particle = new Particle
        {
            X = Random.Shared.NextDouble() * Math.Max(ActualWidth, 1),
            Y = randomizeY ? Random.Shared.NextDouble() * Math.Max(ActualHeight, 1) : -24,
            Scale = scale,
            ShapeIndex = Random.Shared.Next(LeafShapes.Length),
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
        return particle;
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);

        // WPF can render this element before it has a non-zero layout size.
        // In that state the particle array has been allocated but its entries
        // are not populated yet. Wait for InitializeParticlesWhenSized() rather
        // than dereferencing null entries during the first layout pass.
        if (!particlesInitialized)
            return;

        foreach (var particle in particles)
        {
            var cell = cellSize * particle.Scale;
            var leafPixels = LeafShapes[particle.ShapeIndex];
            drawingContext.PushOpacity(particle.Opacity);
            drawingContext.PushTransform(new RotateTransform(
                particle.Angle, particle.X, particle.Y));

            for (var row = 0; row < leafPixels.Length; row++)
            {
                var pixels = leafPixels[row];
                for (var column = 0; column < pixels.Length; column++)
                {
                    var paletteIndex = pixels[column] - '0';
                    if (paletteIndex == 0)
                        continue;

                    drawingContext.DrawRectangle(
                        palette[paletteIndex],
                        null,
                        new Rect(
                            particle.X + (column - 4) * cell,
                            particle.Y + (row - 4) * cell,
                            cell + 0.15,
                            cell + 0.15));
                }
            }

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
