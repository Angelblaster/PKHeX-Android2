using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PKHeX.Core;
using PKHeX.Mobile.Services;

namespace PKHeX.Mobile.ViewModels;

/// <summary>고르기 창의 한 줄</summary>
public sealed class PickerEntry(string text, object? value, int index, bool isCurrent)
{
    public string Text { get; } = text;
    public object? Value { get; } = value;
    public int Index { get; } = index;
    public bool IsCurrent { get; } = isCurrent;
}

/// <summary>
/// 검색되는 목록 고르기 창 (포켓몬 종류·기술·아이템·장소 등 수백~수천 개).
/// 초성 검색 지원: "ㅍㅋㅊ" → 피카츄
/// </summary>
public sealed partial class PickerViewModel : ObservableObject
{
    private readonly PickerEntry[] _all;
    private readonly Action<PickerEntry> _onPick;

    public string Title { get; }
    public bool ShowSearch { get; }
    public event Action? Closed;

    [ObservableProperty] private string _query = "";
    [ObservableProperty] private IReadOnlyList<PickerEntry> _results;
    [ObservableProperty] private string _countText = "";

    public PickerViewModel(string title, IEnumerable source, object? current, int currentIndex, Action<PickerEntry> onPick)
    {
        Title = title;
        _onPick = onPick;
        var list = new List<PickerEntry>();
        int i = 0;
        foreach (var o in source)
        {
            bool isCur = current is not null ? Equals(o, current) || (o is ComboItem c && current is ComboItem cc && c.Value == cc.Value) : i == currentIndex;
            list.Add(new PickerEntry(TextOf(o), o, i, isCur));
            i++;
        }
        _all = [.. list];
        ShowSearch = _all.Length > 12;
        _results = _all;
        UpdateCount();
    }

    public static string TextOf(object? o) => o switch
    {
        null => "",
        ComboItem c => c.Text,
        string s => s,
        _ => o.ToString() ?? "",
    };

    /// <summary>처음 열었을 때 지금 값이 보이도록 스크롤할 위치</summary>
    public PickerEntry? CurrentEntry => _all.FirstOrDefault(e => e.IsCurrent);

    partial void OnQueryChanged(string value)
    {
        var q = value.Trim();
        if (q.Length == 0)
        {
            Results = _all;
        }
        else
        {
            Results = _all
                .Select(e => (e, s: HangulSearch.Score(e.Text, q)))
                .Where(x => x.s != int.MaxValue)
                .OrderBy(x => x.s)
                .ThenBy(x => x.e.Index)
                .Select(x => x.e)
                .ToArray();
        }
        UpdateCount();
    }

    private void UpdateCount() => CountText = Results.Count == _all.Length ? $"{_all.Length}개" : $"{Results.Count} / {_all.Length}개";

    [RelayCommand]
    private void Pick(PickerEntry? entry)
    {
        if (entry is null) return;
        _onPick(entry);
        Closed?.Invoke();
    }

    [RelayCommand]
    private void PickFirst()
    {
        if (Results.Count > 0)
            Pick(Results[0]);
    }

    [RelayCommand]
    private void Close() => Closed?.Invoke();
}
