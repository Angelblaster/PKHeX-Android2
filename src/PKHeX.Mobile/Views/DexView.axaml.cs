using Avalonia.Controls;

namespace PKHeX.Mobile.Views;

/// <summary>
/// 도감: 넓으면 왼쪽 목록 | 오른쪽 진행·일괄 작업, 좁으면 진행·일괄 작업 카드를 목록 위로 옮겨요.
/// </summary>
public partial class DexView : UserControl
{
    private bool? _wide;

    public DexView() => InitializeComponent();

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        bool wide = e.NewSize.Width >= 760;
        if (_wide == wide) return;
        _wide = wide;
        if (wide)
        {
            CompactSlot.Content = null;
            SidePanel.Content = SideStack;
            SidePanel.IsVisible = true;
        }
        else
        {
            SidePanel.Content = null;
            SidePanel.IsVisible = false;
            CompactSlot.Content = SideStack;
        }
    }
}
