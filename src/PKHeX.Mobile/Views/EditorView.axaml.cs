using System;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using PKHeX.Mobile.ViewModels;

namespace PKHeX.Mobile.Views;

/// <summary>
/// 포켓몬 편집기. 폭이 좁으면(폴드2 커버) 묶음 칩으로 한 묶음씩, 넓으면(태블릿) 카드 전부를 2~3열로 보여 줘요.
/// </summary>
public partial class EditorView : UserControl
{
    /// <summary>이 폭보다 좁으면 묶음을 하나씩 보여 줘요</summary>
    public const double PagedBelow = 660;

    private EditorViewModel? _editor;

    public EditorView() => InitializeComponent();

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_editor is not null) _editor.PropertyChanged -= OnEditorChanged;
        _editor = (DataContext as MainViewModel)?.Editor;
        if (_editor is not null)
        {
            _editor.PropertyChanged += OnEditorChanged;
            UpdatePaged(Bounds.Width);
        }
    }

    private void OnEditorChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(EditorViewModel.Section))
            Scroll.Offset = default;
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        UpdatePaged(e.NewSize.Width);
    }

    private void UpdatePaged(double width)
    {
        if (_editor is null || width <= 0) return;
        _editor.IsPaged = width < PagedBelow;
    }
}
