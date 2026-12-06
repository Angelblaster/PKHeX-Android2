using System;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using PKHeX.Mobile.ViewModels;

namespace PKHeX.Mobile.Views;

/// <summary>
/// 앱 바깥 틀. 폭에 따라 배치를 바꿔요:
///  - 600dp 미만 (폴드2 커버 화면 등): 위쪽 막대 + 한 화면씩 (홈 → 박스 → 편집기 …)
///  - 600dp 이상 (탭 S8 울트라, 펼친 폴더블): 왼쪽 레일 + 박스·편집기 같이 보기
/// </summary>
public partial class ShellView : UserControl
{
    public const double CompactMax = 600;
    public const double MediumMax = 1100;

    private MainViewModel? _vm;
    private TopLevel? _top;

    public ShellView()
    {
        InitializeComponent();
        Host.Resolver = Resolve;
    }

    private static (string, Func<Control>) Resolve(Screen s) => s switch
    {
        Screen.Box or Screen.Editor => ("box", () => new BoxEditorView()),
        Screen.Bag => ("bag", () => new BagView()),
        Screen.Dex => ("dex", () => new DexView()),
        Screen.Trainer => ("trainer", () => new TrainerView()),
        Screen.Gifts => ("gifts", () => new GiftDbView()),
        Screen.Encounters => ("enc", () => new EncounterDbView()),
        Screen.Alm => ("alm", () => new AlmView()),
        Screen.LiveHex => ("live", () => new LiveHexView()),
        Screen.Settings => ("settings", () => new SettingsView()),
        _ => ("home", () => new HomeView()),
    };

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_vm is not null) _vm.PropertyChanged -= OnVmChanged;
        _vm = DataContext as MainViewModel;
        if (_vm is not null)
        {
            _vm.PropertyChanged += OnVmChanged;
            if (_top is not null)
                _vm.Files.Top = _top;
            UpdateLayoutMode(Bounds.Width);
        }
    }

    private void OnVmChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.Layout))
            Classes.Set("wide", _vm?.IsWide == true);
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        UpdateLayoutMode(e.NewSize.Width);
    }

    private void UpdateLayoutMode(double width)
    {
        if (_vm is null || width <= 0) return;
        _vm.Layout = width < CompactMax ? LayoutMode.Compact : width < MediumMax ? LayoutMode.Medium : LayoutMode.Expanded;
        Classes.Set("wide", _vm.IsWide);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _top = TopLevel.GetTopLevel(this);
        if (_vm is not null)
            _vm.Files.Top = _top;
        if (_top is not null)
            _top.BackRequested += OnBackRequested;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        if (_top is not null)
            _top.BackRequested -= OnBackRequested;
        _top = null;
    }

    /// <summary>안드로이드 뒤로 버튼: 창 닫기 → 이전 화면 → 홈 순서. 홈에서는 앱이 알아서 (닫기).</summary>
    private void OnBackRequested(object? sender, RoutedEventArgs e)
    {
        if (_vm?.HandleBack() == true)
            e.Handled = true;
    }
}
