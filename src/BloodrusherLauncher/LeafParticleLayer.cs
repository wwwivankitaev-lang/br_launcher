using System;
using System.Diagnostics;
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
    private static readonly string[] LeafPixels =
    {
        "00011000",
        "00122100",
        "01233210",
        "12344321",
        "01233210",
        "00122100",
        "00011000",
        "00001000"
    };

    private readonly Particle[] particles;
    private readonly double minimumScale;
    private readonly double maximumScale;
    private readonly double minimumSpeed;
    private readonly double maximumSpeed;
    private readonly double horizontalDrift;
    private readonly double cellSize;
    private readonly Brush[] palette;
    private long previousTimestamp;

    public LeafParticleLayer(LeafParticleDepth depth)
    {
        IsHitTestVisible = false;
        Focusable = false;
        ClipToBounds = true;

        (int count, double minScale, double maxScale, double minSpeed,
            double maxSpeed, double drift, double pixelSize, byte alpha) = depth switch
        {
            LeafParticleDepth.Far => (19, 0.34, 0.52, 9, 17, 5, 1.55, (byte)150),
            LeafParticleDepth.Middle => (12, 0.62, 0.92, 17, 29, 10, 1.65, (byte)205),
            _ => (5, 1.05, 1.62, 27, 46, 16, 1.8, (byte)235)
        };

        minimumScale = minScale;
        maximumScale = maxScale;
        minimumSpeed = minSpeed;
        maximumSpeed = maxSpeed;
        horizontalDrift = drift;
        cellSize = pixelSize;
        palette = CreatePalette(alpha);
        particles = new Particle[count];

        for (var i = 0; i < particles.Length; i++)
            particles[i] = CreateParticle(randomizeY: true);

        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private static Brush[] CreatePalette(byte alpha)
    {
        var colors = new[]
        {
            Color.FromArgb(0, 0, 0, 0),
            Color.FromArgb(alpha, 151, 53, 25),
            Color.FromArgb(alpha, 205, 83, 27),
            Color.FromArgb(alpha, 235, 119, 35),
            Color.FromArgb(alpha, 255, 166, 65)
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

        foreach (var particle in particles)
        {
            particle.Age += elapsed;
            particle.X += (particle.Drift +
                Math.Sin(particle.Age * particle.WobbleFrequency + particle.Phase)
                * particle.WobbleAmplitude) * elapsed;
            particle.Y += particle.Speed * elapsed;
            particle.Angle += particle.Spin * elapsed;

            if (particle.Y > ActualHeight + 36 * particle.Scale)
            {
                var replacement = CreateParticle(randomizeY: false);
                replacement.Y = -12 * replacement.Scale;
                replacement.X = Random.Shared.NextDouble() * ActualWidth;
                particles[Array.IndexOf(particles, particle)] = replacement;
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

    private Particle CreateParticle(bool randomizeY)
    {
        var scale = minimumScale + Random.Shared.NextDouble() * (maximumScale - minimumScale);
        var particle = new Particle
        {
            X = Random.Shared.NextDouble() * Math.Max(ActualWidth, 1),
            Y = randomizeY ? Random.Shared.NextDouble() * Math.Max(ActualHeight, 1) : -24,
            Scale = scale,
            Speed = minimumSpeed + Random.Shared.NextDouble() * (maximumSpeed - minimumSpeed),
            Drift = (Random.Shared.NextDouble() - 0.5) * horizontalDrift,
            WobbleAmplitude = 5 + Random.Shared.NextDouble() * 11,
            WobbleFrequency = 0.55 + Random.Shared.NextDouble() * 0.8,
            Phase = Random.Shared.NextDouble() * Math.PI * 2,
            Angle = Random.Shared.NextDouble() * 360,
            Spin = (Random.Shared.NextDouble() - 0.5) * 48
        };
        return particle;
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);

        foreach (var particle in particles)
        {
            var cell = cellSize * particle.Scale;
            drawingContext.PushTransform(new RotateTransform(
                particle.Angle, particle.X, particle.Y));

            for (var row = 0; row < LeafPixels.Length; row++)
            {
                var pixels = LeafPixels[row];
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
        }
    }

    private sealed class Particle
    {
        public double X;
        public double Y;
        public double Scale;
        public double Speed;
        public double Drift;
        public double WobbleAmplitude;
        public double WobbleFrequency;
        public double Phase;
        public double Angle;
        public double Spin;
        public double Age;
    }
}
