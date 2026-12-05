using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PKHeX.Core;

namespace PKHeX.Mobile.ViewModels;

/// <summary>
/// 박스/파티 화면. 칸을 누르면 편집기로 불러오고, 그 칸을 '편집 위치'로 기억해서
/// 편집기의 [칸에 저장]이 항상 원래 칸에 써지게 해요. (박스를 넘겨도 다른 박스에 잘못 써지지 않음)
/// </summary>
public sealed partial class BoxViewModel(MainViewModel main) : ViewModelBase
{
    public ObservableCollection<SlotViewModel> Slots { get; } = [];
    public ObservableCollection<string> BoxNames { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BoxTitle))]
    private int _currentBox;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BoxTitle), nameof(IsBoxMode), nameof(Columns))]
    private bool _showParty;

    /// <summary>격자 열 개수: 박스 6, 파티 3</summary>
    public int Columns => ShowParty ? 3 : 6;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelection), nameof(SelectionTitle), nameof(SelectionDetail), nameof(SelectionSprite), nameof(SelectionIsEmpty))]
    private SlotViewModel? _selected;

    [ObservableProperty] private string _boxSummary = "";
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasIllegal))]
    private int _illegalCount;
    public bool HasIllegal => IllegalCount > 0;

    /// <summary>옮기기 모드: 선택한 칸을 다음에 누른 칸과 맞바꿈 (모바일용 끌어서 옮기기 대체)</summary>
    [ObservableProperty] private bool _moveMode;

    public bool IsBoxMode { get => !ShowParty; set => ShowParty = !value; }
    public bool HasSelection => Selected is not null;
    public bool SelectionIsEmpty => Selected is null or { IsEmpty: true };
    public string BoxTitle => ShowParty ? "파티" : CurrentBox >= 0 && CurrentBox < BoxNames.Count ? BoxNames[CurrentBox] : "박스";
    public string SelectionTitle => Selected is null ? "" : Selected.IsEmpty ? $"{Selected.Number}번 칸 · 비어 있음" : Selected.Title;
    public string SelectionDetail => Selected is null ? "" : Selected.IsEmpty ? "편집기에서 만들어 이 칸에 저장할 수 있어요" : Selected.Subtitle;
    public Avalonia.Media.Imaging.Bitmap? SelectionSprite => Selected?.Sprite;

    // ───────── 편집 위치 (편집기에 불러온 칸) ─────────
    private int _originBox = -1, _originSlot = -1;
    private bool _originParty;

    public bool HasOrigin => _originSlot >= 0 && main.Sav is not null;
    public string OriginLabel => !HasOrigin ? "편집 위치 없음" : _originParty ? $"파티 {_originSlot + 1}번" : $"{_originBox + 1}번 박스 {_originSlot + 1}번 칸";

    public void ClearOrigin()
    {
        _originBox = _originSlot = -1;
        _originParty = false;
        NotifyOrigin();
        ApplySelection();
    }

    private void SetOrigin(bool party, int box, int slot)
    {
        _originParty = party;
        _originBox = box;
        _originSlot = slot;
        NotifyOrigin();
    }

    private void NotifyOrigin()
    {
        OnPropertyChanged(nameof(HasOrigin));
        OnPropertyChanged(nameof(OriginLabel));
    }

    partial void OnCurrentBoxChanged(int value)
    {
        if (value < 0) return;
        main.OnBoxChanged(value);
        Refresh();
    }

    partial void OnShowPartyChanged(bool value) => Refresh();

    public void Reload()
    {
        BoxNames.Clear();
        if (main.Sav is { } sav && sav.HasBox)
        {
            for (int i = 0; i < sav.BoxCount; i++)
                BoxNames.Add(GetBoxName(sav, i));
        }
        ClearOrigin();
        if (CurrentBox >= BoxNames.Count)
            CurrentBox = 0;
        OnPropertyChanged(nameof(CurrentBox));
        OnPropertyChanged(nameof(BoxTitle));
        Refresh();
    }

    private static string GetBoxName(SaveFile sav, int box)
    {
        try
        {
            if (sav is IBoxDetailNameRead n)
            {
                var name = n.GetBoxName(box);
                if (!string.IsNullOrWhiteSpace(name))
                    return $"{box + 1}. {name}";
            }
        }
        catch (Exception) { /* 일부 세이브는 박스 이름이 없음 */ }
        return $"박스 {box + 1}";
    }

    public void Refresh()
    {
        var sav = main.Sav;
        int count = sav is null ? 30 : ShowParty ? 6 : sav.BoxSlotCount;
        if (Slots.Count != count)
        {
            Slots.Clear();
            for (int i = 0; i < count; i++)
                Slots.Add(new SlotViewModel(i));
        }
        int filled = 0;
        foreach (var s in Slots)
        {
            s.Entity = sav is null ? null : GetSlot(sav, s.Index);
            if (!s.IsEmpty) filled++;
        }
        ApplySelection();
        BoxSummary = sav is null ? "" : $"{filled}/{count}";
        RefreshLegality();
    }

    /// <summary>편집 위치가 지금 보고 있는 박스(또는 파티)에 있으면 그 칸을 선택 표시</summary>
    private void ApplySelection()
    {
        SlotViewModel? sel = null;
        if (HasOrigin && _originParty == ShowParty && (ShowParty || _originBox == CurrentBox) && _originSlot < Slots.Count)
            sel = Slots[_originSlot];
        foreach (var s in Slots)
            s.IsSelected = ReferenceEquals(s, sel);
        Selected = sel;
        OnPropertyChanged(nameof(SelectionTitle));
        OnPropertyChanged(nameof(SelectionDetail));
        OnPropertyChanged(nameof(SelectionSprite));
    }

    private PKM? GetSlot(SaveFile sav, int slot)
    {
        try
        {
            if (ShowParty)
                return slot < sav.PartyCount ? sav.GetPartySlotAtIndex(slot) : null;
            return sav.HasBox ? sav.GetBoxSlotAtIndex(CurrentBox, slot) : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    // ───────── 칸마다 적법성 (백그라운드) ─────────
    private CancellationTokenSource? _legalityCts;

    public void RefreshLegality()
    {
        _legalityCts?.Cancel();
        if (!main.ShowSlotLegality)
        {
            foreach (var s in Slots) s.Legality = 0;
            IllegalCount = 0;
            return;
        }
        var cts = _legalityCts = new CancellationTokenSource();
        var work = Slots.Where(s => !s.IsEmpty).Select(s => (slot: s, pk: s.Entity!.Clone())).ToList();
        foreach (var s in Slots) if (s.IsEmpty) s.Legality = 0;
        IllegalCount = 0;
        _ = Task.Run(async () =>
        {
            await Task.Delay(120, cts.Token);
            var results = new List<(SlotViewModel, int)>();
            foreach (var (slot, pk) in work)
            {
                if (cts.IsCancellationRequested) return;
                int v;
                try { v = new LegalityAnalysis(pk).Valid ? 1 : 2; }
                catch (Exception) { v = 2; }
                results.Add((slot, v));
            }
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                if (cts.IsCancellationRequested) return;
                foreach (var (slot, v) in results) slot.Legality = v;
                IllegalCount = results.Count(r => r.Item2 == 2);
            });
        }, cts.Token).ContinueWith(_ => { }, TaskScheduler.Default);
    }

    [RelayCommand]
    private void PrevBox()
    {
        if (BoxNames.Count == 0) return;
        ShowParty = false;
        CurrentBox = (CurrentBox + BoxNames.Count - 1) % BoxNames.Count;
    }

    [RelayCommand]
    private void NextBox()
    {
        if (BoxNames.Count == 0) return;
        ShowParty = false;
        CurrentBox = (CurrentBox + 1) % BoxNames.Count;
    }

    [RelayCommand]
    private void SetBox(int box)
    {
        if (box < 0 || box >= BoxNames.Count) return;
        ShowParty = false;
        CurrentBox = box;
    }

    /// <summary>
    /// 칸 누르기: 처음 누르면 선택 + 편집기로 불러오기, 이미 선택된 칸을 또 누르면 편집기 열기.
    /// 옮기기 모드에서는 선택한 칸과 맞바꿔요.
    /// </summary>
    [RelayCommand]
    private void Tap(SlotViewModel slot)
    {
        if (main.Sav is not { } sav)
        {
            main.Toast("먼저 세이브를 열거나 새로 만들어 주세요.");
            return;
        }
        if (MoveMode)
        {
            if (Selected is { } from && !ReferenceEquals(from, slot))
                Swap(sav, from.Index, slot.Index);
            MoveMode = false;
            Select(slot);
            return;
        }
        if (ReferenceEquals(Selected, slot))
        {
            main.ShowEditor();
            return;
        }
        Select(slot);
    }

    private void Select(SlotViewModel slot)
    {
        SetOrigin(ShowParty, CurrentBox, slot.Index);
        ApplySelection();
        if (!slot.IsEmpty)
            main.Editor.Load(slot.Entity!);
        else if (main.Sav is { } sav)
            main.Editor.Load(sav.BlankPKM);
    }

    [RelayCommand]
    private void OpenInEditor(SlotViewModel? slot)
    {
        if (slot is not null && !ReferenceEquals(Selected, slot))
            Select(slot);
        main.ShowEditor();
    }

    /// <summary>편집기에서 이전/다음 포켓몬으로 (빈 칸은 건너뜀, 지금 박스 안에서)</summary>
    [RelayCommand]
    private void Step(int delta)
    {
        if (main.Sav is null || Slots.Count == 0) return;
        if (!HasOrigin || _originParty != ShowParty || (!ShowParty && _originBox != CurrentBox))
        {
            // 편집 위치가 다른 박스면 그 박스로 이동
            if (HasOrigin && !_originParty) { ShowParty = false; CurrentBox = _originBox; }
            else if (HasOrigin && _originParty) ShowParty = true;
        }
        int start = HasOrigin ? _originSlot : (delta > 0 ? -1 : Slots.Count);
        for (int i = 1; i <= Slots.Count; i++)
        {
            int idx = ((start + delta * i) % Slots.Count + Slots.Count) % Slots.Count;
            if (!Slots[idx].IsEmpty)
            {
                Select(Slots[idx]);
                return;
            }
        }
        main.Toast("이 박스에 다른 포켓몬이 없어요.");
    }

    [RelayCommand]
    private void ToggleMove()
    {
        if (Selected is null or { IsEmpty: true })
        {
            main.Toast("먼저 옮길 포켓몬을 골라 주세요.");
            return;
        }
        MoveMode = !MoveMode;
        if (MoveMode)
            main.Toast("바꿀 칸을 누르세요. (빈 칸이면 그리로 옮겨요)");
    }

    private static readonly EntityImportSettings Raw = EntityImportSettings.FromFlags(default);

    private void Swap(SaveFile sav, int a, int b)
    {
        try
        {
            if (ShowParty)
            {
                if (a >= sav.PartyCount || b >= sav.PartyCount)
                {
                    main.Toast("파티는 채워진 칸끼리만 바꿀 수 있어요.", true);
                    return;
                }
                var pa = sav.GetPartySlotAtIndex(a);
                var pb = sav.GetPartySlotAtIndex(b);
                sav.SetPartySlotAtIndex(pb, a, Raw);
                sav.SetPartySlotAtIndex(pa, b, Raw);
            }
            else
            {
                var pa = sav.GetBoxSlotAtIndex(CurrentBox, a);
                var pb = sav.GetBoxSlotAtIndex(CurrentBox, b);
                sav.SetBoxSlotAtIndex(pb, CurrentBox, a, Raw);
                sav.SetBoxSlotAtIndex(pa, CurrentBox, b, Raw);
            }
            main.MarkDirty();
            Refresh();
            main.Toast($"{a + 1}번 ↔ {b + 1}번 칸을 바꿨어요.");
        }
        catch (Exception ex)
        {
            main.Toast("옮기기 실패: " + ex.Message, true);
        }
    }

    /// <summary>편집 중인 포켓몬을 편집 위치(불러온 칸)에 저장</summary>
    [RelayCommand]
    private void WriteEditor()
    {
        if (main.Sav is not { } sav)
        {
            main.Toast("먼저 세이브를 열어 주세요.", true);
            return;
        }
        if (!HasOrigin)
        {
            main.Toast("저장할 칸이 정해지지 않았어요. 박스에서 칸을 고르거나 '다른 칸에 복사'를 써 주세요.", true);
            return;
        }
        var pk = main.Editor.Export();
        if (pk.Species == 0)
        {
            main.Toast("빈 포켓몬은 저장할 수 없어요.", true);
            return;
        }
        try
        {
            if (_originParty)
            {
                int index = Math.Min(_originSlot, sav.PartyCount);
                sav.SetPartySlotAtIndex(pk, index);
                _originSlot = index;
            }
            else
            {
                sav.SetBoxSlotAtIndex(pk, _originBox, _originSlot);
            }
            main.MarkDirty();
            main.Editor.MarkSaved();
            Refresh();
            main.Toast($"{OriginLabel}에 저장했어요.");
        }
        catch (Exception ex)
        {
            main.Toast("저장 실패: " + ex.Message, true);
        }
    }

    /// <summary>편집 중인 포켓몬을 지금 박스부터 첫 빈 칸에 넣고, 그 칸을 편집 위치로</summary>
    [RelayCommand]
    private void InsertEditor()
    {
        if (main.Sav is not { } sav) { main.Toast("먼저 세이브를 열어 주세요.", true); return; }
        var pk = main.Editor.Export();
        if (pk.Species == 0) { main.Toast("빈 포켓몬은 넣을 수 없어요.", true); return; }
        int start = ShowParty ? 0 : CurrentBox;
        for (int b = 0; b < sav.BoxCount; b++)
        {
            int bb = (start + b) % sav.BoxCount;
            for (int s = 0; s < sav.BoxSlotCount; s++)
            {
                if (sav.GetBoxSlotAtIndex(bb, s).Species != 0) continue;
                sav.SetBoxSlotAtIndex(pk, bb, s);
                main.MarkDirty();
                main.Editor.MarkSaved();
                SetOrigin(false, bb, s);
                ShowParty = false;
                if (CurrentBox != bb) CurrentBox = bb; else Refresh();
                main.Toast($"{bb + 1}번 박스 {s + 1}번 칸에 넣었어요.");
                return;
            }
        }
        main.Toast("빈 칸이 없어요.", true);
    }

    [RelayCommand]
    private async Task DeleteSelected()
    {
        if (main.Sav is not { } sav || Selected is not { IsEmpty: false } slot)
            return;
        if (ShowParty && sav.PartyCount <= 1)
        {
            main.Toast("파티에는 최소 1마리가 있어야 해요.", true);
            return;
        }
        if (!await main.AskAsync("포켓몬 지우기", $"{slot.Title}을(를) 이 칸에서 지울까요?", "지우기", danger: true))
            return;
        if (ShowParty)
            sav.DeletePartySlot(slot.Index);
        else
            sav.SetBoxSlotAtIndex(sav.BlankPKM, CurrentBox, slot.Index);
        main.MarkDirty();
        Refresh();
        main.Editor.Load(sav.BlankPKM);
        main.Toast("지웠어요.");
    }

    public IEnumerable<PKM> CurrentEntities => Slots.Where(s => !s.IsEmpty).Select(s => s.Entity!);
}
