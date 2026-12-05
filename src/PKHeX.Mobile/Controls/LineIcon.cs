using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace PKHeX.Mobile.Controls;

/// <summary>
/// 24x24 기준 선 아이콘. 글자색(Foreground)을 그대로 따라가서 버튼 안에 넣으면 색이 같이 바뀌어요.
/// </summary>
public sealed class LineIcon : Control
{
    public static readonly StyledProperty<Geometry?> DataProperty =
        AvaloniaProperty.Register<LineIcon, Geometry?>(nameof(Data));

    public static readonly StyledProperty<IBrush?> ForegroundProperty =
        TextElement.ForegroundProperty.AddOwner<LineIcon>();

    public static readonly StyledProperty<double> StrokeThicknessProperty =
        AvaloniaProperty.Register<LineIcon, double>(nameof(StrokeThickness), 1.8);

    /// <summary>선 대신 면으로 채우기 (별 같은 아이콘)</summary>
    public static readonly StyledProperty<bool> IsFilledProperty =
        AvaloniaProperty.Register<LineIcon, bool>(nameof(IsFilled));

    static LineIcon()
    {
        AffectsRender<LineIcon>(DataProperty, ForegroundProperty, StrokeThicknessProperty, IsFilledProperty);
        WidthProperty.OverrideDefaultValue<LineIcon>(20);
        HeightProperty.OverrideDefaultValue<LineIcon>(20);
    }

    public Geometry? Data { get => GetValue(DataProperty); set => SetValue(DataProperty, value); }
    public IBrush? Foreground { get => GetValue(ForegroundProperty); set => SetValue(ForegroundProperty, value); }
    public double StrokeThickness { get => GetValue(StrokeThicknessProperty); set => SetValue(StrokeThicknessProperty, value); }
    public bool IsFilled { get => GetValue(IsFilledProperty); set => SetValue(IsFilledProperty, value); }

    public override void Render(DrawingContext context)
    {
        if (Data is not { } geo || Foreground is not { } brush)
            return;
        var size = Math.Min(Bounds.Width, Bounds.Height);
        if (size <= 0)
            return;
        var scale = size / 24.0;
        var dx = (Bounds.Width - size) / 2;
        var dy = (Bounds.Height - size) / 2;
        using (context.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(dx, dy)))
        {
            if (IsFilled)
            {
                context.DrawGeometry(brush, new Pen(brush, 1.0, lineJoin: PenLineJoin.Round), geo);
            }
            else
            {
                var pen = new Pen(brush, StrokeThickness, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
                context.DrawGeometry(null, pen, geo);
            }
        }
    }
}
