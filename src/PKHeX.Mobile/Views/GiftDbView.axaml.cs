using Avalonia.Controls;
using PKHeX.Mobile.Controls;
using PKHeX.Mobile.ViewModels;

namespace PKHeX.Mobile.Views;

/// <summary>이상한 소포: 넓으면 왼쪽 필터(항상 펼침) | 오른쪽 결과, 좁으면 접히는 필터 위 / 결과 아래</summary>
public partial class GiftDbView : UserControl
{
    private bool? _wide;

    public GiftDbView() => InitializeComponent();

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        bool wide = e.NewSize.Width >= 760;
        if (_wide == wide) return;
        _wide = wide;
        SplitLayout.Apply(FilterPanel, Results, wide);
        FilterToggle.IsVisible = !wide;
        if (wide && (DataContext as MainViewModel)?.Gifts is { } g)
            g.ShowFilters = true;
    }
}
