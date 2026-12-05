using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using PKHeX.Mobile.ViewModels;

namespace PKHeX.Mobile.Controls;

/// <summary>
/// 화면을 처음 열 때 만들고, 다시 올 때는 만든 걸 그대로 보여 줘요 (스크롤 위치·입력 유지, 시작 속도 ↑).
/// </summary>
public sealed class ScreenHost : Panel
{
    public static readonly StyledProperty<Screen> CurrentProperty =
        AvaloniaProperty.Register<ScreenHost, Screen>(nameof(Current));

    public Screen Current { get => GetValue(CurrentProperty); set => SetValue(CurrentProperty, value); }

    /// <summary>화면 → 화면을 만드는 함수. 같은 함수(같은 키)를 공유하면 한 화면을 여러 목적지가 같이 써요.</summary>
    public Func<Screen, (string Key, Func<Control> Create)>? Resolver { get; set; }

    private readonly Dictionary<string, Control> _views = [];

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == CurrentProperty)
            Show();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Show();
    }

    public void Show()
    {
        if (Resolver is null)
            return;
        var (key, create) = Resolver(Current);
        if (!_views.TryGetValue(key, out var view))
        {
            view = create();
            _views[key] = view;
            Children.Add(view);
        }
        foreach (var (k, v) in _views)
            v.IsVisible = k == key;
    }
}
