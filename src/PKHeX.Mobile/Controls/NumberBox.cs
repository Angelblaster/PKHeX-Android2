using System;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Input.TextInput;
using Avalonia.Interactivity;

namespace PKHeX.Mobile.Controls;

/// <summary>
/// 숫자 입력칸. 폰에서는 숫자 키패드가 뜨고, 입력하는 즉시 값이 반영돼요.
/// 범위를 넘으면 화면 쪽(뷰모델)이 고친 값으로 곧바로 바뀌어서 '최대가 얼마인지' 바로 보여요.
/// </summary>
public sealed class NumberBox : TextBox
{
    protected override Type StyleKeyOverride => typeof(TextBox);

    public static readonly StyledProperty<long> ValueProperty =
        AvaloniaProperty.Register<NumberBox, long>(nameof(Value), defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<long> MinimumProperty =
        AvaloniaProperty.Register<NumberBox, long>(nameof(Minimum), 0);

    public static readonly StyledProperty<long> MaximumProperty =
        AvaloniaProperty.Register<NumberBox, long>(nameof(Maximum), uint.MaxValue);

    private bool _syncing;

    public NumberBox()
    {
        Classes.Add("number");
        TextInputOptions.SetContentType(this, TextInputContentType.Digits);
        Text = "0";
    }

    public long Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public long Minimum { get => GetValue(MinimumProperty); set => SetValue(MinimumProperty, value); }
    public long Maximum { get => GetValue(MaximumProperty); set => SetValue(MaximumProperty, value); }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (_syncing)
            return;
        if (change.Property == ValueProperty)
        {
            var v = Value.ToString(CultureInfo.InvariantCulture);
            if (Text != v && !(IsFocused && Parse(Text) == Value))
            {
                _syncing = true;
                Text = v;
                CaretIndex = v.Length;
                _syncing = false;
            }
        }
        else if (change.Property == TextProperty)
        {
            if (Parse(Text) is { } parsed)
            {
                var clamped = Math.Clamp(parsed, Minimum, Maximum);
                _syncing = true;
                SetCurrentValue(ValueProperty, clamped);
                _syncing = false;
                if (clamped != parsed)
                {
                    // 범위를 넘으면 바로 고쳐서 보여 줌
                    var t = clamped.ToString(CultureInfo.InvariantCulture);
                    _syncing = true;
                    Text = t;
                    CaretIndex = t.Length;
                    _syncing = false;
                }
                // 뷰모델이 값을 바꿨으면(예: 노력치 합계 제한) 그 값으로 맞춤
                if (Value != clamped)
                {
                    var t = Value.ToString(CultureInfo.InvariantCulture);
                    _syncing = true;
                    Text = t;
                    CaretIndex = t.Length;
                    _syncing = false;
                }
            }
        }
    }

    private static long? Parse(string? text)
        => long.TryParse(text?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : null;

    protected override void OnGotFocus(FocusChangedEventArgs e)
    {
        base.OnGotFocus(e);
        SelectAll();
    }

    protected override void OnLostFocus(FocusChangedEventArgs e)
    {
        base.OnLostFocus(e);
        var t = Value.ToString(CultureInfo.InvariantCulture);
        if (Text != t)
        {
            _syncing = true;
            Text = t;
            _syncing = false;
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key is Key.Enter)
        {
            FocusSink.Dismiss(this);
            e.Handled = true;
            return;
        }
        base.OnKeyDown(e);
    }
}
