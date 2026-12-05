using Avalonia.Controls;
using PKHeX.Mobile.Controls;
using PKHeX.Mobile.ViewModels;

namespace PKHeX.Mobile.Views;

/// <summary>만남 검색: 넓으면 왼쪽 조건(항상 펼침) | 오른쪽 결과, 좁으면 조건 위 / 결과 아래</summary>
public partial class EncounterDbView : UserControl
{
    private bool? _wide;

    public EncounterDbView() => InitializeComponent();

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        bool wide = e.NewSize.Width >= 760;
        if (_wide == wide) return;
        _wide = wide;
        SplitLayout.Apply(FilterPanel, Results, wide, 360);
        if (wide && (DataContext as MainViewModel)?.Encounters is { } enc)
            enc.ShowFilters = true;
    }
}
