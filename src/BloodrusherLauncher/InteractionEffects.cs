using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Runtime.CompilerServices;

namespace BloodrusherLauncher;

internal static class InteractionEffects
{
    private static readonly TimeSpan EnterDuration = TimeSpan.FromMilliseconds(180);
    private static readonly TimeSpan LeaveDuration = TimeSpan.FromMilliseconds(160);
    private class HoverState
    {
        internal ScaleTransform? Scale;
        internal double Rest = ResponsiveMetrics.CardRestScale;
        internal double Hover = ResponsiveMetrics.CardHoverScale;
    }
    private sealed class CardState : HoverState
    {
        internal ParallaxController? Parallax;
        internal double ImageScale = ResponsiveMetrics.ArtworkScale;
        internal double ImageHoverScale = ResponsiveMetrics.ArtworkHoverScale;
        internal ScaleTransform[] ArtworkScales = Array.Empty<ScaleTransform>();
    }
    private static readonly ConditionalWeakTable<Border, CardState> CardStates = new();
    private static readonly ConditionalWeakTable<FrameworkElement, HoverState> ButtonStates = new();

    internal static void SetCardHoverScales(Border border, double rest, double hover)
    {
        if (CardStates.TryGetValue(border, out var state))
        {
            state.Rest = rest;
            state.Hover = hover;
            if (state.Scale != null && !border.IsMouseOver) AnimateScale(state.Scale, rest, LeaveDuration);
        }
    }

    internal static void SetCardParallaxStrength(Border border, double strength)
    {
        if (CardStates.TryGetValue(border, out var state))
            state.Parallax?.SetStrength(strength);
    }

    internal static void SetCardArtworkScales(Border border, double initial, double hover)
    {
        if (!CardStates.TryGetValue(border, out var state)) return;
        state.ImageScale = initial;
        state.ImageHoverScale = hover;
        foreach (var scale in state.ArtworkScales)
            if (!border.IsMouseOver) AnimateScale(scale, initial, LeaveDuration);
    }

    internal static void SetButtonHoverScales(FrameworkElement button, double rest, double hover)
    {
        if (ButtonStates.TryGetValue(button, out var state))
        {
            state.Rest = rest;
            state.Hover = hover;
            if (state.Scale != null && !button.IsMouseOver) AnimateScale(state.Scale, rest, LeaveDuration);
        }
    }

    internal static void AttachCardHover(Border border, Brush idleBorder, Brush hoverBorder, bool enabled,
        IReadOnlyList<FrameworkElement> parallaxTargets, bool scaleOnHover = true, Color? glowColor = null)
    {
        if (!enabled) return;

        ScaleTransform? scale = null;
        if (scaleOnHover)
        {
            if (border.RenderTransform is not ScaleTransform existingScale)
            {
                existingScale = new ScaleTransform(ResponsiveMetrics.CardRestScale, ResponsiveMetrics.CardRestScale);
                border.RenderTransform = existingScale;
            }
            scale = existingScale;
        }

        DropShadowEffect? glow = null;

        void ShowGlow()
        {
            if (glow == null)
            {
                glow = new DropShadowEffect
                {
                    Color = glowColor ?? Color.FromRgb(255, 53, 69),
                    BlurRadius = 0,
                    ShadowDepth = 0,
                    Opacity = 0
                };
                border.Effect = glow;
            }

            glow.BeginAnimation(DropShadowEffect.BlurRadiusProperty,
                new DoubleAnimation(14, EnterDuration));
            glow.BeginAnimation(DropShadowEffect.OpacityProperty,
                new DoubleAnimation(.38, EnterDuration));
        }

        void HideGlow()
        {
            var activeGlow = glow;
            if (activeGlow == null) return;

            var fade = new DoubleAnimation(0, LeaveDuration);
            fade.Completed += (_, _) =>
            {
                if (!border.IsMouseOver && ReferenceEquals(border.Effect, activeGlow))
                {
                    border.Effect = null;
                    glow = null;
                }
            };
            activeGlow.BeginAnimation(DropShadowEffect.OpacityProperty, fade);
            activeGlow.BeginAnimation(DropShadowEffect.BlurRadiusProperty,
                new DoubleAnimation(0, LeaveDuration));
        }

        // Find the image scale transforms inside this card's parallax layers.
        // The image zoom is independent from the outer card's 98% -> 100% scale.
        var artworkScales = parallaxTargets
            .SelectMany(FindArtworkScaleTransforms)
            .Distinct()
            .ToArray();

        // One controller owns one continuous motion loop for this card.
        // MouseMove only changes its target; it never creates/restarts an animation.
        var parallax = parallaxTargets.Count == 0
            ? null
            : new ParallaxController(parallaxTargets);
        var cardState = new CardState { Scale = scale, Parallax = parallax, ArtworkScales = artworkScales };
        CardStates.Add(border, cardState);

        border.MouseEnter += (_, _) =>
        {
            border.BorderBrush = hoverBorder;
            if (scale != null) AnimateScale(scale, cardState.Hover, EnterDuration);
            foreach (var artworkScale in artworkScales)
            {
                var target = cardState.ImageScale * cardState.ImageHoverScale;
                AnimateScale(artworkScale, target, EnterDuration);
            }
            ShowGlow();
        };

        border.MouseLeave += (_, _) =>
        {
            border.BorderBrush = idleBorder;
            if (scale != null) AnimateScale(scale, cardState.Rest, LeaveDuration);
            foreach (var artworkScale in artworkScales)
                AnimateScale(artworkScale,
                    cardState.ImageScale,
                    LeaveDuration);
            HideGlow();
            parallax?.ReturnToRest();
        };

        // A page can be removed while a pointer-driven spring is still moving.
        // CompositionTarget.Rendering is a static frame event, so explicitly
        // detach it when the owning visual leaves the tree.
        border.Unloaded += (_, _) => parallax?.StopImmediately();

        if (parallax == null) return;
        border.MouseMove += (_, e) =>
        {
            // Measure travel against the actual clipped artwork viewport, not
            // the outer card border. The image overscan and translation must use
            // the same dimensions or a thin uncovered strip can appear at an edge.
            var viewport = parallaxTargets[0];
            var cardWidth = border.ActualWidth;
            var cardHeight = border.ActualHeight;
            var viewportWidth = viewport.ActualWidth;
            var viewportHeight = viewport.ActualHeight;
            if (cardWidth <= 0 || cardHeight <= 0 || viewportWidth <= 0 || viewportHeight <= 0) return;

            // Normalize against the exact clipped viewport that owns the
            // parallax translation, not the outer border (whose border thickness
            // and hover transform make its coordinate space slightly different).
            var point = e.GetPosition(viewport);
            var normalizedX = Math.Clamp(point.X / viewportWidth, 0.0, 1.0);
            var normalizedY = Math.Clamp(point.Y / viewportHeight, 0.0, 1.0);
            var targetX = ResponsiveMetrics.GetParallaxOffset(normalizedX, viewportWidth);
            var targetY = ResponsiveMetrics.GetParallaxOffset(normalizedY, viewportHeight);
            parallax.SetTarget(targetX, targetY);
        };
    }

    private static IEnumerable<ScaleTransform> FindArtworkScaleTransforms(DependencyObject root)
    {
        if (root is FrameworkElement element &&
            string.Equals(element.Tag as string, "ResponsiveArtwork", StringComparison.Ordinal) &&
            element.RenderTransform is ScaleTransform scale)
        {
            yield return scale;
        }

        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            foreach (var child in FindArtworkScaleTransforms(VisualTreeHelper.GetChild(root, i)))
                yield return child;
        }
    }

    internal static void AttachScaleHover(FrameworkElement element)
    {
        if (ButtonStates.TryGetValue(element, out _)) return;
        // Match the card interaction envelope: buttons rest at 98% and grow
        // only to their allocated 100% layout size on hover. The layout margin
        // remains the inter-button gutter, so adjacent controls never collide.
        var scale = new ScaleTransform(ResponsiveMetrics.CardRestScale, ResponsiveMetrics.CardRestScale);
        var state = new HoverState { Scale = scale };
        ButtonStates.Add(element, state);
        element.RenderTransformOrigin = new Point(.5, .5);
        element.RenderTransform = scale;
        element.MouseEnter += (_, _) => AnimateScale(scale, state.Hover, EnterDuration);
        element.MouseLeave += (_, _) => AnimateScale(scale, state.Rest, LeaveDuration);
    }

    private static void AnimateScale(ScaleTransform transform, double target, TimeSpan duration)
    {
        transform.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(target, duration));
        transform.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(target, duration));
    }

    /// <summary>
    /// A critically damped spring updated once per rendered frame. Pointer events
    /// only update the destination, so rapid MouseMove events cannot restart animations.
    /// </summary>
    private sealed class ParallaxController
    {
        private const double SpringStrength = 140.0;
        private const double Damping = 24.0;
        private const double PositionEpsilon = 0.025;
        private const double VelocityEpsilon = 0.05;
        private const double MaximumFrameDelta = 0.05;
        private const double MaximumSubstep = 1.0 / 120.0;

        private readonly TranslateTransform[] transforms;
        private double x;
        private double y;
        private double targetX;
        private double targetY;
        private double strength = 1.0;
        private double velocityX;
        private double velocityY;
        private long previousTimestamp;
        private bool isRendering;

        internal ParallaxController(IReadOnlyList<FrameworkElement> targets)
        {
            transforms = targets
                .Select(target => target.RenderTransform as TranslateTransform)
                .Where(transform => transform != null)
                .Cast<TranslateTransform>()
                .ToArray();

            if (transforms.Length > 0)
            {
                x = transforms[0].X;
                y = transforms[0].Y;
            }
        }

        internal void SetTarget(double newX, double newY)
        {
            targetX = newX * strength;
            targetY = newY * strength;
            StartRendering();
        }

        internal void SetStrength(double value)
        {
            strength = Math.Clamp(value, 0, 2.0);
        }

        internal void ReturnToRest()
        {
            targetX = 0;
            targetY = 0;
            StartRendering();
        }

        private void StartRendering()
        {
            if (isRendering || transforms.Length == 0)
                return;

            previousTimestamp = Stopwatch.GetTimestamp();
            CompositionTarget.Rendering += OnRendering;
            isRendering = true;
        }

        private void OnRendering(object? sender, EventArgs e)
        {
            var now = Stopwatch.GetTimestamp();
            var delta = (now - previousTimestamp) / (double)Stopwatch.Frequency;
            previousTimestamp = now;

            if (!double.IsFinite(delta) || delta <= 0)
                return;

            // Substep the spring after a delayed frame so it remains stable.
            delta = Math.Min(delta, MaximumFrameDelta);
            var steps = Math.Max(1, (int)Math.Ceiling(delta / MaximumSubstep));
            var step = delta / steps;

            for (var i = 0; i < steps; i++)
            {
                velocityX += (targetX - x) * SpringStrength * step;
                velocityY += (targetY - y) * SpringStrength * step;

                var dampingFactor = Math.Exp(-Damping * step);
                velocityX *= dampingFactor;
                velocityY *= dampingFactor;

                x += velocityX * step;
                y += velocityY * step;
            }

            foreach (var transform in transforms)
            {
                transform.X = x;
                transform.Y = y;
            }

            if (Math.Abs(targetX - x) <= PositionEpsilon &&
                Math.Abs(targetY - y) <= PositionEpsilon &&
                Math.Abs(velocityX) <= VelocityEpsilon &&
                Math.Abs(velocityY) <= VelocityEpsilon)
            {
                x = targetX;
                y = targetY;
                velocityX = 0;
                velocityY = 0;

                foreach (var transform in transforms)
                {
                    transform.X = x;
                    transform.Y = y;
                }

                StopRendering();
            }
        }

        internal void StopImmediately()
        {
            targetX = 0;
            targetY = 0;
            x = 0;
            y = 0;
            velocityX = 0;
            velocityY = 0;

            foreach (var transform in transforms)
            {
                transform.X = 0;
                transform.Y = 0;
            }

            StopRendering();
        }

        private void StopRendering()
        {
            if (!isRendering)
                return;

            CompositionTarget.Rendering -= OnRendering;
            isRendering = false;
        }
    }
}
