using System;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using PKHeX.Mobile.ViewModels;

namespace PKHeX.Mobile.Views;

/// <summary>
/// 박스와 편집기를 화면 크기에 맞게 배치해요.
///  - 좁은 화면(폴드2 커버): 박스 화면 / 편집기 화면을 따로 (지금 화면만)
///  - 넓고 가로가 긴 화면(탭 S8 울트라 가로, 1100dp 이상): 왼쪽 박스 | 오른쪽 편집기(카드 2~3열)
///  - 세로로 긴 태블릿(탭 S8 울트라 세로): 위 박스 / 아래 편집기(카드 2열)
///  - 중간 크기에 세로가 짧은 화면(펼친 폴더블): 왼쪽 좁은 박스 | 오른쪽 편집기
/// </summary>
public partial class BoxEditorView : UserControl
{
    private MainViewModel? _vm;
    private string _mode = "";

    public BoxEditorView() => InitializeComponent();

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_vm is not null) _vm.PropertyChanged -= OnVmChanged;
        _vm = DataContext as MainViewModel;
        if (_vm is not null) _vm.PropertyChanged += OnVmChanged;
        Arrange(Bounds.Size);
    }

    private void OnVmChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainViewModel.CurrentScreen) or nameof(MainViewModel.Layout))
            Arrange(Bounds.Size);
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        Arrange(e.NewSize);
    }

    private void Arrange(Size size)
    {
        if (_vm is null || size.Width <= 0) return;
        string mode;
        if (_vm.IsCompact)
            mode = _vm.CurrentScreen == Screen.Editor ? "editor" : "box";
        else if (size.Width >= 1000)
            mode = "side-wide";
        else if (size.Height >= 1100)
            mode = "stack";
        else
            mode = "side-narrow";
        if (mode == _mode) return;
        _mode = mode;

        Root.ColumnDefinitions.Clear();
        Root.RowDefinitions.Clear();
        foreach (var c in new Control[] { BoxPart, Split, EditorPart })
        {
            Grid.SetColumn(c, 0);
            Grid.SetRow(c, 0);
        }
        BoxPart.IsVisible = EditorPart.IsVisible = true;
        Split.IsVisible = false;
        BoxPart.MaxWidth = double.PositiveInfinity;
        BoxPart.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch;

        switch (mode)
        {
            case "box":
                EditorPart.IsVisible = false;
                BoxPart.MaxWidth = 560;
                BoxPart.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center;
                break;
            case "editor":
                BoxPart.IsVisible = false;
                break;
            case "side-wide":
            case "side-narrow":
                Root.ColumnDefinitions = new ColumnDefinitions(mode == "side-wide" ? "440,13,*" : "352,13,*");
                Split.IsVisible = true;
                Split.Width = 1;
                Split.Height = double.NaN;
                Split.Margin = new Thickness(6, 4);
                Grid.SetColumn(Split, 1);
                Grid.SetColumn(EditorPart, 2);
                break;
            case "stack":
                Root.RowDefinitions = new RowDefinitions("Auto,13,*");
                Split.IsVisible = true;
                Split.Height = 1;
                Split.Width = double.NaN;
                Split.Margin = new Thickness(4, 6);
                BoxPart.MaxWidth = 640;
                BoxPart.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center;
                Grid.SetRow(Split, 1);
                Grid.SetRow(EditorPart, 2);
                break;
        }
    }
}
