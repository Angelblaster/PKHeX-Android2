using Avalonia.Controls;

namespace PKHeX.Mobile.Views;

/// <summary>가방: 좁으면 위쪽 주머니 칩, 넓으면 왼쪽 주머니 목록</summary>
public partial class BagView : UserControl
{
    public BagView() => InitializeComponent();

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        bool wide = e.NewSize.Width >= 760;
        PouchColumn.IsVisible = wide;
        PouchChips.IsVisible = !wide;
    }
}
