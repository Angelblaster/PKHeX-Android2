using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;

namespace PKHeX.Mobile.Controls;

/// <summary>
/// 입력칸 줄 맞춤 격자: 폭에 따라 한 줄에 1~N 개. FormGrid.Full="True" 인 칸은 한 줄을 다 써요.
/// 좁은 커버 화면 → 2열(또는 1열), 태블릿 → 3~4열.
/// </summary>
public sealed class FormGrid : Panel
{
    public static readonly StyledProperty<double> MinItemWidthProperty =
        AvaloniaProperty.Register<FormGrid, double>(nameof(MinItemWidth), 130);

    public static readonly StyledProperty<int> MaxColumnsProperty =
        AvaloniaProperty.Register<FormGrid, int>(nameof(MaxColumns), 4);

    public static readonly StyledProperty<double> ColumnSpacingProperty =
        AvaloniaProperty.Register<FormGrid, double>(nameof(ColumnSpacing), 10);

    public static readonly StyledProperty<double> RowSpacingProperty =
        AvaloniaProperty.Register<FormGrid, double>(nameof(RowSpacing), 12);

    public static readonly AttachedProperty<bool> FullProperty =
        AvaloniaProperty.RegisterAttached<FormGrid, Control, bool>("Full");

    public static bool GetFull(Control c) => c.GetValue(FullProperty);
    public static void SetFull(Control c, bool v) => c.SetValue(FullProperty, v);

    static FormGrid()
    {
        AffectsMeasure<FormGrid>(MinItemWidthProperty, MaxColumnsProperty, ColumnSpacingProperty, RowSpacingProperty);
        AffectsParentMeasure<FormGrid>(FullProperty);
    }

    public double MinItemWidth { get => GetValue(MinItemWidthProperty); set => SetValue(MinItemWidthProperty, value); }
    public int MaxColumns { get => GetValue(MaxColumnsProperty); set => SetValue(MaxColumnsProperty, value); }
    public double ColumnSpacing { get => GetValue(ColumnSpacingProperty); set => SetValue(ColumnSpacingProperty, value); }
    public double RowSpacing { get => GetValue(RowSpacingProperty); set => SetValue(RowSpacingProperty, value); }

    private int Cols(double w)
    {
        if (double.IsInfinity(w) || w <= 0) return 1;
        return Math.Clamp((int)Math.Floor((w + ColumnSpacing) / (MinItemWidth + ColumnSpacing)), 1, Math.Max(1, MaxColumns));
    }

    private IEnumerable<(Control child, int row, int col, int span)> Place(int cols)
    {
        int row = 0, col = 0;
        foreach (var child in Children)
        {
            if (!child.IsVisible) continue;
            bool full = GetFull(child);
            if (full && col > 0) { row++; col = 0; }
            int span = full ? cols : 1;
            yield return (child, row, col, span);
            col += span;
            if (col >= cols) { row++; col = 0; }
        }
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        double w = double.IsInfinity(availableSize.Width) ? MinItemWidth * 2 + ColumnSpacing : availableSize.Width;
        int cols = Cols(w);
        double cell = (w - ColumnSpacing * (cols - 1)) / cols;
        var rowHeights = new List<double>();
        foreach (var (child, row, _, span) in Place(cols))
        {
            child.Measure(new Size(cell * span + ColumnSpacing * (span - 1), double.PositiveInfinity));
            while (rowHeights.Count <= row) rowHeights.Add(0);
            rowHeights[row] = Math.Max(rowHeights[row], child.DesiredSize.Height);
        }
        double h = 0;
        foreach (var rh in rowHeights) h += rh;
        if (rowHeights.Count > 1) h += RowSpacing * (rowHeights.Count - 1);
        return new Size(w, h);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        int cols = Cols(finalSize.Width);
        double cell = (finalSize.Width - ColumnSpacing * (cols - 1)) / cols;
        var placed = new List<(Control child, int row, int col, int span)>(Place(cols));
        var rowHeights = new List<double>();
        foreach (var (child, row, _, _) in placed)
        {
            while (rowHeights.Count <= row) rowHeights.Add(0);
            rowHeights[row] = Math.Max(rowHeights[row], child.DesiredSize.Height);
        }
        var rowTop = new double[rowHeights.Count];
        double y = 0;
        for (int r = 0; r < rowHeights.Count; r++) { rowTop[r] = y; y += rowHeights[r] + RowSpacing; }
        foreach (var (child, row, col, span) in placed)
        {
            double x = col * (cell + ColumnSpacing);
            double width = cell * span + ColumnSpacing * (span - 1);
            child.Arrange(new Rect(x, rowTop[row], width, rowHeights[row]));
        }
        return finalSize;
    }
}
