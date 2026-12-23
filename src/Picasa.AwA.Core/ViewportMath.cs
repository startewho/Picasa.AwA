using System;

namespace Picasa.AwA.Core;

/// <summary>Stage-local logical transform. Screen = image * Scale + (Tx, Ty).</summary>
public readonly record struct ViewportTransform(double Scale, double Tx, double Ty);

/// <summary>Pure viewport math shared by desktop and mobile; unit tested without UI.</summary>
public static class ViewportMath
{
    public const double MaxZoomFactor = 32.0;   // 3200%
    public const double MinZoomFactor = 0.01;   // 1%

    public static double ScaleAt100Percent(double dpr) => 1.0 / Math.Max(0.01, dpr);

    /// <summary>Contain the image inside the viewport, without upscaling a small image past 100% physical pixels.</summary>
    public static double FitScale(double viewportWidth, double viewportHeight, double imageWidth, double imageHeight, double dpr)
    {
        if (imageWidth <= 0 || imageHeight <= 0 || viewportWidth <= 0 || viewportHeight <= 0) return 1.0;
        var contain = Math.Min(viewportWidth / imageWidth, viewportHeight / imageHeight);
        return Math.Min(contain, ScaleAt100Percent(dpr));
    }

    public static double MinScale(double fitScale, double dpr) => Math.Min(fitScale, ScaleAt100Percent(dpr) * MinZoomFactor);
    public static double MaxScale(double dpr) => ScaleAt100Percent(dpr) * MaxZoomFactor;

    public static double ZoomPercent(double scale, double dpr) => scale * Math.Max(0.01, dpr) * 100.0;

    public static ViewportTransform FitTransform(double viewportWidth, double viewportHeight, double imageWidth, double imageHeight, double dpr)
    {
        var scale = FitScale(viewportWidth, viewportHeight, imageWidth, imageHeight, dpr);
        return Center(viewportWidth, viewportHeight, imageWidth, imageHeight, scale);
    }

    public static ViewportTransform Center(double viewportWidth, double viewportHeight, double imageWidth, double imageHeight, double scale) =>
        new(scale, (viewportWidth - imageWidth * scale) / 2.0, (viewportHeight - imageHeight * scale) / 2.0);

    public static ViewportTransform CenterAtScale(ViewportTransform current, double viewportWidth, double viewportHeight, double imageWidth, double imageHeight, double scale) =>
        Center(viewportWidth, viewportHeight, imageWidth, imageHeight, scale);

    /// <summary>Zoom around a stage-local cursor position, then keep the image inside/centered in the viewport.</summary>
    public static ViewportTransform ZoomAt(
        ViewportTransform current,
        double cursorX,
        double cursorY,
        double factor,
        double viewportWidth,
        double viewportHeight,
        double imageWidth,
        double imageHeight,
        double minScale,
        double maxScale)
    {
        if (double.IsNaN(factor) || double.IsInfinity(factor) || factor <= 0) return current;
        var newScale = Math.Clamp(current.Scale * factor, minScale, maxScale);
        if (Math.Abs(newScale - current.Scale) < 1e-12) return Constrain(current, viewportWidth, viewportHeight, imageWidth, imageHeight);
        var imageX = (cursorX - current.Tx) / current.Scale;
        var imageY = (cursorY - current.Ty) / current.Scale;
        var next = new ViewportTransform(newScale, cursorX - imageX * newScale, cursorY - imageY * newScale);
        return Constrain(next, viewportWidth, viewportHeight, imageWidth, imageHeight);
    }

    public static ViewportTransform ZoomTo(
        ViewportTransform current,
        double targetScale,
        double anchorX,
        double anchorY,
        double viewportWidth,
        double viewportHeight,
        double imageWidth,
        double imageHeight)
    {
        if (current.Scale <= 0) return current;
        return ZoomAt(current, anchorX, anchorY, targetScale / current.Scale, viewportWidth, viewportHeight, imageWidth, imageHeight, double.Epsilon, double.MaxValue);
    }

    public static ViewportTransform Pan(ViewportTransform current, double dx, double dy, double viewportWidth, double viewportHeight, double imageWidth, double imageHeight)
    {
        var next = current with { Tx = current.Tx + dx, Ty = current.Ty + dy };
        return Constrain(next, viewportWidth, viewportHeight, imageWidth, imageHeight);
    }

    /// <summary>Center an axis when the scaled image fits; otherwise clamp so no empty gap appears.</summary>
    public static ViewportTransform Constrain(ViewportTransform t, double viewportWidth, double viewportHeight, double imageWidth, double imageHeight)
    {
        if (viewportWidth <= 0 || viewportHeight <= 0 || imageWidth <= 0 || imageHeight <= 0) return t;
        var scaledW = imageWidth * t.Scale;
        var scaledH = imageHeight * t.Scale;
        var tx = scaledW <= viewportWidth ? (viewportWidth - scaledW) / 2.0 : Math.Clamp(t.Tx, viewportWidth - scaledW, 0);
        var ty = scaledH <= viewportHeight ? (viewportHeight - scaledH) / 2.0 : Math.Clamp(t.Ty, viewportHeight - scaledH, 0);
        return new ViewportTransform(t.Scale, tx, ty);
    }

    public static double WheelFactor(double deltaY)
    {
        // Normalize wheel notches / pixel deltas into a gentle exponential zoom.
        var clamped = Math.Clamp(deltaY, -600.0, 600.0);
        return Math.Exp(-clamped * 0.0018);
    }
}
