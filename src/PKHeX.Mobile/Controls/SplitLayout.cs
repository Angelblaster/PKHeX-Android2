using Avalonia;
using Avalonia.Controls;

namespace PKHeX.Mobile.Controls;

/// <summary>
/// 검색 화면 배치: 넓으면 [조건 | 결과] 두 칸, 좁으면 [조건] 위 / [결과] 아래.
/// (Grid 는 ColumnDefinitions="Auto,*" RowDefinitions="Auto,*" 로 만들어 둬요)
/// </summary>
public static class SplitLayout
{
    public static void Apply(Control filter, Control results, bool wide, double filterWidth = 340)
    {
        if (wide)
        {
            Grid.SetRow(filter, 0); Grid.SetRowSpan(filter, 2); Grid.SetColumn(filter, 0); Grid.SetColumnSpan(filter, 1);
            Grid.SetRow(results, 0); Grid.SetRowSpan(results, 2); Grid.SetColumn(results, 1); Grid.SetColumnSpan(results, 1);
            filter.Width = filterWidth;
            filter.Margin = new Thickness(0, 0, 12, 0);
            results.Margin = default;
        }
        else
        {
            Grid.SetRow(filter, 0); Grid.SetRowSpan(filter, 1); Grid.SetColumn(filter, 0); Grid.SetColumnSpan(filter, 2);
            Grid.SetRow(results, 1); Grid.SetRowSpan(results, 1); Grid.SetColumn(results, 0); Grid.SetColumnSpan(results, 2);
            filter.Width = double.NaN;
            filter.Margin = default;
            results.Margin = new Thickness(0, 10, 0, 0);
        }
    }
}
