using System;
using Avalonia;
using Avalonia.Controls;

namespace PKHeX.Mobile.Controls;

/// <summary>
/// 칸이 정사각형인 격자 (박스 6x5, 파티 3x2). 폭에 맞춰 칸 크기를 정하고, MaxCell 보다 커지지 않게 가운데 정렬해요.
/// </summary>
public sealed class SquareGrid : Panel
{
    public static readonly StyledProperty<int> ColumnsProperty =
        AvaloniaProperty.Register<SquareGrid, int>(nameof(Columns), 6);

    public static readonly StyledProperty<double> SpacingProperty =
        AvaloniaProperty.Register<SquareGrid, double>(nameof(Spacing), 6);

    public static readonly StyledProperty<double> MaxCellProperty =
        AvaloniaProperty.Register<SquareGrid, double>(nameof(MaxCell), 96);

    /// <summary>칸 세로/가로 비율 (1 = 정사각형)</summary>
    public static readonly StyledProperty<double> AspectProperty =
        AvaloniaProperty.Register<SquareGrid, double>(nameof(Aspect), 1.0);

    /// <summary>칸이 MaxCell 에 걸려 폭이 남을 때 가운데 정렬 (끄면 왼쪽 정렬)</summary>
    public static readonly StyledProperty<bool> CenterProperty =
        AvaloniaProperty.Register<SquareGrid, bool>(nameof(Center), true);

    static SquareGrid()
    {
        AffectsMeasure<SquareGrid>(ColumnsProperty, SpacingProperty, MaxCellProperty, AspectProperty, CenterProperty);
    }

    public bool Center { get => GetValue(CenterProperty); set => SetValue(CenterProperty, value); }

    public int Columns { get => GetValue(ColumnsProperty); set => SetValue(ColumnsProperty, value); }
    public double Spacing { get => GetValue(SpacingProperty); set => SetValue(SpacingProperty, value); }
    public double MaxCell { get => GetValue(MaxCellProperty); set => SetValue(MaxCellProperty, value); }
    public double Aspect { get => GetValue(AspectProperty); set => SetValue(AspectProperty, value); }

    private (double cell, int cols, int rows) Layout(double width)
    {
        int cols = Math.Max(1, Columns);
        int count = 0;
        foreach (var c in Children) if (c.IsVisible) count++;
        int rows = Math.Max(1, (count + cols - 1) / cols);
        double cell = double.IsInfinity(width) ? MaxCell : (width - Spacing * (cols - 1)) / cols;
        cell = Math.Max(16, Math.Min(cell, MaxCell));
        return (cell, cols, rows);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var (cell, cols, rows) = Layout(availableSize.Width);
        var size = new Size(cell, cell * Aspect);
        foreach (var child in Children)
            child.Measure(size);
        double w = cell * cols + Spacing * (cols - 1);
        double h = cell * Aspect * rows + Spacing * (rows - 1);
        return new Size(w, h);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var (cell, cols, _) = Layout(finalSize.Width);
        double total = cell * cols + Spacing * (cols - 1);
        double x0 = Center ? Math.Max(0, (finalSize.Width - total) / 2) : 0;
        int i = 0;
        foreach (var child in Children)
        {
            if (!child.IsVisible)
                continue;
            int r = i / cols, c = i % cols;
            child.Arrange(new Rect(x0 + c * (cell + Spacing), r * (cell * Aspect + Spacing), cell, cell * Aspect));
            i++;
        }
        return finalSize;
    }
}
