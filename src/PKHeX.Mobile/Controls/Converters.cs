using System;
using System.Globalization;
using Avalonia;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace PKHeX.Mobile.Controls;

/// <summary>정수 값 ↔ 라디오/칩 선택 (ConverterParameter 와 같으면 켜짐)</summary>
public sealed class IntEqualsConverter : IValueConverter
{
    public static readonly IntEqualsConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is not null && parameter is not null && System.Convert.ToInt32(value, CultureInfo.InvariantCulture) == System.Convert.ToInt32(parameter, CultureInfo.InvariantCulture);

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is true && parameter is not null ? System.Convert.ToInt32(parameter, CultureInfo.InvariantCulture) : BindingOperations.DoNothing;
}

/// <summary>리소스 이름 → 리소스 (아이콘 이름 문자열로 아이콘 찾기)</summary>
public sealed class ResourceConverter : IValueConverter
{
    public static readonly ResourceConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not string key || Application.Current is not { } app)
            return null;
        var prefix = parameter as string ?? "";
        return app.TryGetResource(prefix + key, app.ActualThemeVariant, out var res) ? res : null;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => BindingOperations.DoNothing;
}

/// <summary>타일 색 이름(teal/coral/gold/violet/sky/green) → 진한 색 / 옅은 색 브러시</summary>
public sealed class ToneBrushConverter : IValueConverter
{
    public static readonly ToneBrushConverter Strong = new(false);
    public static readonly ToneBrushConverter Soft = new(true);
    private readonly bool _soft;

    private ToneBrushConverter(bool soft) => _soft = soft;

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var key = value as string switch
        {
            "coral" => "Accent",
            "gold" => "Gold",
            "violet" => "Violet",
            "sky" => "Sky",
            "green" => "Good",
            _ => "Primary",
        };
        if (_soft) key += "Soft";
        if (Application.Current is { } app && app.TryGetResource(key, app.ActualThemeVariant, out var res) && res is IBrush b)
            return b;
        return Brushes.Gray;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => BindingOperations.DoNothing;
}

/// <summary>성격 보정(+1/-1/0) → 글자색 (상승 빨강, 하락 파랑)</summary>
public sealed class NatureModBrushConverter : IValueConverter
{
    public static readonly NatureModBrushConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var key = value is int i ? i > 0 ? "StatUp" : i < 0 ? "StatDown" : "Ink" : "Ink";
        if (Application.Current is { } app && app.TryGetResource(key, app.ActualThemeVariant, out var res) && res is IBrush b)
            return b;
        return Brushes.Gray;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => BindingOperations.DoNothing;
}

/// <summary>성격 보정 → 표시 기호 (▲ / ▼ / 빈칸)</summary>
public sealed class NatureModTextConverter : IValueConverter
{
    public static readonly NatureModTextConverter Instance = new();
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value is int i ? i > 0 ? "▲" : i < 0 ? "▼" : "" : "";
    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => BindingOperations.DoNothing;
}

/// <summary>마크 색 문자열(#RRGGBB) → 브러시</summary>
public sealed class HexBrushConverter : IValueConverter
{
    public static readonly HexBrushConverter Instance = new();
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is string s && Color.TryParse(s, out var c) ? new SolidColorBrush(c) : Brushes.Gray;
    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => BindingOperations.DoNothing;
}

/// <summary>숫자 → 0~1 비율 (ConverterParameter = 최댓값)</summary>
public sealed class RatioConverter : IValueConverter
{
    public static readonly RatioConverter Instance = new();
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is null || parameter is null) return 0.0;
        var v = System.Convert.ToDouble(value, CultureInfo.InvariantCulture);
        var max = System.Convert.ToDouble(parameter, CultureInfo.InvariantCulture);
        return max <= 0 ? 0.0 : Math.Clamp(v / max, 0, 1);
    }
    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => BindingOperations.DoNothing;
}

/// <summary>DateTime? ↔ DateTimeOffset? (DatePicker 용)</summary>
public sealed class DateOffsetConverter : IValueConverter
{
    public static readonly DateOffsetConverter Instance = new();
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is DateTime d ? new DateTimeOffset(DateTime.SpecifyKind(d.Date, DateTimeKind.Unspecified), TimeSpan.Zero) : null;
    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is DateTimeOffset o ? o.Date : BindingOperations.DoNothing;
}
