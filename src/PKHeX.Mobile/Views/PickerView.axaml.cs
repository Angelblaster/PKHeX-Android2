using System;
using Avalonia.Controls;
using Avalonia.Threading;
using PKHeX.Mobile.ViewModels;

namespace PKHeX.Mobile.Views;

/// <summary>검색되는 고르기 창. 열리면 지금 값이 보이게 스크롤하고, 목록이 길면 검색칸에 바로 입력할 수 있게 해요.</summary>
public partial class PickerView : UserControl
{
    public PickerView() => InitializeComponent();

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (DataContext is not PickerViewModel p)
            return;
        Dispatcher.UIThread.Post(() =>
        {
            if (!ReferenceEquals(DataContext, p)) return;
            if (p.CurrentEntry is { } cur)
                List.ScrollIntoView(cur);
            else
                List.ScrollIntoView(0);
            // 목록이 아주 길 때만 검색칸에 바로 포커스 (폰에서 키보드가 바로 올라와요)
            if (p.ShowSearch && p.Results.Count > 60)
                Search.Focus();
        }, DispatcherPriority.Loaded);
    }
}
