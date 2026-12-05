using System;
using System.Collections;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using PKHeX.Mobile.ViewModels;

namespace PKHeX.Mobile.Controls;

/// <summary>
/// 눌러서 검색 목록에서 고르는 칸 (콤보박스 대신). 수천 개짜리 목록도 초성으로 바로 찾을 수 있어요.
/// SelectedItem(값) 또는 UseIndex=True 이면 SelectedIndex(순번)로 연결해요.
/// </summary>
public sealed class PickerField : Button
{
    protected override Type StyleKeyOverride => typeof(Button);

    public static readonly StyledProperty<IEnumerable?> ItemsSourceProperty =
        AvaloniaProperty.Register<PickerField, IEnumerable?>(nameof(ItemsSource));

    public static readonly StyledProperty<object?> SelectedItemProperty =
        AvaloniaProperty.Register<PickerField, object?>(nameof(SelectedItem), defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<int> SelectedIndexProperty =
        AvaloniaProperty.Register<PickerField, int>(nameof(SelectedIndex), -1, defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<bool> UseIndexProperty =
        AvaloniaProperty.Register<PickerField, bool>(nameof(UseIndex));

    public static readonly StyledProperty<string> TitleProperty =
        AvaloniaProperty.Register<PickerField, string>(nameof(Title), "고르기");

    public static readonly StyledProperty<string> PlaceholderProperty =
        AvaloniaProperty.Register<PickerField, string>(nameof(Placeholder), "선택 안 함");

    private static readonly Geometry Chevron = Geometry.Parse("M6,9.5 L12,15.5 L18,9.5");
    private readonly TextBlock _text;

    public PickerField()
    {
        Classes.Add("field");
        HorizontalAlignment = HorizontalAlignment.Stretch;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        _text = new TextBlock
        {
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var icon = new LineIcon { Data = Chevron, Width = 16, Height = 16, Opacity = 0.6, Margin = new Thickness(6, 0, 0, 0) };
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        grid.Children.Add(_text);
        Grid.SetColumn(icon, 1);
        grid.Children.Add(icon);
        Content = grid;
        UpdateText();
    }

    public IEnumerable? ItemsSource { get => GetValue(ItemsSourceProperty); set => SetValue(ItemsSourceProperty, value); }
    public object? SelectedItem { get => GetValue(SelectedItemProperty); set => SetValue(SelectedItemProperty, value); }
    public int SelectedIndex { get => GetValue(SelectedIndexProperty); set => SetValue(SelectedIndexProperty, value); }
    public bool UseIndex { get => GetValue(UseIndexProperty); set => SetValue(UseIndexProperty, value); }
    public string Title { get => GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public string Placeholder { get => GetValue(PlaceholderProperty); set => SetValue(PlaceholderProperty, value); }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ItemsSourceProperty || change.Property == SelectedItemProperty ||
            change.Property == SelectedIndexProperty || change.Property == UseIndexProperty ||
            change.Property == PlaceholderProperty)
            UpdateText();
    }

    private object? ItemAt(int index)
    {
        if (index < 0 || ItemsSource is null) return null;
        if (ItemsSource is IList list) return index < list.Count ? list[index] : null;
        int i = 0;
        foreach (var o in ItemsSource)
        {
            if (i++ == index) return o;
        }
        return null;
    }

    private void UpdateText()
    {
        var item = UseIndex ? ItemAt(SelectedIndex) : SelectedItem;
        var text = PickerViewModel.TextOf(item);
        bool empty = string.IsNullOrWhiteSpace(text);
        _text.Text = empty ? Placeholder : text;
        _text.Opacity = empty ? 0.55 : 1;
    }

    protected override void OnClick()
    {
        base.OnClick();
        if (ItemsSource is null || MainViewModel.Current is not { } main)
            return;
        var picker = new PickerViewModel(Title, ItemsSource, UseIndex ? null : SelectedItem, UseIndex ? SelectedIndex : -1, entry =>
        {
            if (UseIndex)
                SetCurrentValue(SelectedIndexProperty, entry.Index);
            else
                SetCurrentValue(SelectedItemProperty, entry.Value);
            UpdateText();
        });
        main.ShowPicker(picker);
    }
}
