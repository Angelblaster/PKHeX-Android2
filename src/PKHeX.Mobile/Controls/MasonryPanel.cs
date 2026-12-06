using System;
using Avalonia;
using Avalonia.Controls;

namespace PKHeX.Mobile.Controls;

/// <summary>
/// 카드를 폭에 맞춰 1~N 열로 쌓는 패널 (벽돌 쌓기: 가장 낮은 열에 다음 카드).
/// 폴드2 커버 화면처럼 좁으면 1열, 탭 S8 울트라처럼 넓으면 2~3열이 돼요.
/// </summary>
public sealed class MasonryPanel : Panel
{
    public static readonly StyledProperty<double> MinColumnWidthProperty =
        AvaloniaProperty.Register<MasonryPanel, double>(nameof(MinColumnWidth), 360);

    public static readonly StyledProperty<int> MaxColumnsProperty =
        AvaloniaProperty.Register<MasonryPanel, int>(nameof(MaxColumns), 3);

    public static readonly StyledProperty<double> SpacingProperty =
        AvaloniaProperty.Register<MasonryPanel, double>(nameof(Spacing), 12);

    static MasonryPanel()
    {
        AffectsMeasure<MasonryPanel>(MinColumnWidthProperty, MaxColumnsProperty, SpacingProperty);
    }

    public double MinColumnWidth { get => GetValue(MinColumnWidthProperty); set => SetValue(MinColumnWidthProperty, value); }
    public int MaxColumns { get => GetValue(MaxColumnsProperty); set => SetValue(MaxColumnsProperty, value); }
    public double Spacing { get => GetValue(SpacingProperty); set => SetValue(SpacingProperty, value); }

    /// <summary>지금 열 개수 (화면 코드에서 참고용)</summary>
    public int Columns { get; private set; } = 1;

    private int ColumnsFor(double width)
    {
        if (double.IsInfinity(width) || width <= 0)
            return 1;
        int cols = (int)Math.Floor((width + Spacing) / (MinColumnWidth + Spacing));
        return Math.Clamp(cols, 1, Math.Max(1, MaxColumns));
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        int cols = ColumnsFor(availableSize.Width);
        Columns = cols;
        double colWidth = double.IsInfinity(availableSize.Width)
            ? MinColumnWidth
            : (availableSize.Width - Spacing * (cols - 1)) / cols;
        var heights = new double[cols];
        foreach (var child in Children)
        {
            if (!child.IsVisible)
                continue;
            child.Measure(new Size(colWidth, double.PositiveInfinity));
            int c = Shortest(heights);
            heights[c] += child.DesiredSize.Height + Spacing;
        }
        double h = 0;
        foreach (var v in heights) h = Math.Max(h, v);
        if (h > 0) h -= Spacing;
        double w = double.IsInfinity(availableSize.Width) ? colWidth * cols + Spacing * (cols - 1) : availableSize.Width;
        return new Size(w, h);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        int cols = ColumnsFor(finalSize.Width);
        double colWidth = (finalSize.Width - Spacing * (cols - 1)) / cols;
        var heights = new double[cols];
        foreach (var child in Children)
        {
            if (!child.IsVisible)
                continue;
            int c = Shortest(heights);
            double x = c * (colWidth + Spacing);
            double ch = child.DesiredSize.Height;
            child.Arrange(new Rect(x, heights[c], colWidth, ch));
            heights[c] += ch + Spacing;
        }
        return finalSize;
    }

    private static int Shortest(double[] heights)
    {
        int best = 0;
        for (int i = 1; i < heights.Length; i++)
        {
            if (heights[i] < heights[best] - 0.5)
                best = i;
        }
        return best;
    }
}
