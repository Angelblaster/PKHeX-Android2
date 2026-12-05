using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace PKHeX.Mobile.Controls;

/// <summary>둥근 막대 (종족값, 도감 진행률, 노력치 합계 등). Value 는 0~1.</summary>
public sealed class RatioBar : Control
{
    public static readonly StyledProperty<double> ValueProperty =
        AvaloniaProperty.Register<RatioBar, double>(nameof(Value));

    public static readonly StyledProperty<IBrush?> FillProperty =
        AvaloniaProperty.Register<RatioBar, IBrush?>(nameof(Fill));

    public static readonly StyledProperty<IBrush?> TrackProperty =
        AvaloniaProperty.Register<RatioBar, IBrush?>(nameof(Track));

    static RatioBar()
    {
        AffectsRender<RatioBar>(ValueProperty, FillProperty, TrackProperty);
        HeightProperty.OverrideDefaultValue<RatioBar>(6);
    }

    public double Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public IBrush? Fill { get => GetValue(FillProperty); set => SetValue(FillProperty, value); }
    public IBrush? Track { get => GetValue(TrackProperty); set => SetValue(TrackProperty, value); }

    public override void Render(DrawingContext context)
    {
        var b = new Rect(Bounds.Size);
        if (b.Width <= 0 || b.Height <= 0)
            return;
        double r = b.Height / 2;
        if (Track is { } t)
            context.DrawRectangle(t, null, b, r, r);
        var v = double.IsNaN(Value) ? 0 : Math.Clamp(Value, 0, 1);
        if (v <= 0 || Fill is not { } f)
            return;
        var w = Math.Max(b.Height, b.Width * v);
        context.DrawRectangle(f, null, new Rect(0, 0, w, b.Height), r, r);
    }
}
