using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PKHeX.Core;
using PKHeX.Core.Searching;
using PKHeX.Mobile.Services;

namespace PKHeX.Mobile.ViewModels;

/// <summary>
/// 이상한 소포(이벤트) 데이터베이스 — PC판 SAV_MysteryGiftDB 이식.
/// PKHeX.Core 에 내장된 4세대~Z-A 이벤트(EncounterEvent.GetAllEvents)를 쓰고,
/// PC판 기본 설정처럼 '지금 세이브의 게임에 존재할 수 있는 이벤트만' 거릅니다.
/// 고르면 ConvertToPKM(세이브) → 세이브 형식으로 변환 → 적법성 검사 후 편집기/박스로 보냅니다.
/// </summary>
public sealed partial class GiftDbViewModel(MainViewModel main) : ViewModelBase
{
    private List<MysteryGift> _raw = [];
    private Dictionary<MysteryGift, bool> _legal = new(ReferenceEqualityComparer.Instance);
    internal bool IsLegal(MysteryGift g) => _legal.TryGetValue(g, out var v) && v;
    private SaveFile? _loadedFor;

    public ObservableCollection<GiftRowViewModel> Results { get; } = [];
    public ObservableCollection<ComboItem> SpeciesChoices { get; } = [];

    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private string _search = "";
    [ObservableProperty] private ComboItem? _species;
    [ObservableProperty] private int _generation;   // 0 전체, 1=4세대 … 6=9세대
    [ObservableProperty] private int _shinyFilter;  // 0 전체, 1 이로치, 2 일반
    [ObservableProperty] private int _eggFilter;    // 0 전체, 1 알, 2 알 아님
    [ObservableProperty] private bool _showFilters;
    [ObservableProperty] private bool _legalOnly = true; // 기본: 이 세이브에서 적법하게 만들어지는 이벤트만
    [ObservableProperty] private string _summary = "세이브를 열면 그 게임에서 받을 수 있는 이벤트를 보여 줘요.";

    public bool HasSave => main.Sav is not null;

    partial void OnSearchChanged(string value) => Apply();
    partial void OnSpeciesChanged(ComboItem? value) => Apply();
    partial void OnGenerationChanged(int value) => Apply();
    partial void OnShinyFilterChanged(int value) => Apply();
    partial void OnEggFilterChanged(int value) => Apply();
    partial void OnLegalOnlyChanged(bool value) => Apply();

    public void OnSaveChanged()
    {
        OnPropertyChanged(nameof(HasSave));
        _loadedFor = null;
        _raw = [];
        Results.Clear();
        SpeciesChoices.Clear();
    }

    /// <summary>탭을 처음 열 때 불러오기 (데이터가 커서 미리 읽지 않음)</summary>
    public async Task EnsureLoadedAsync()
    {
        if (main.Sav is not { } sav || ReferenceEquals(_loadedFor, sav) || IsLoading)
            return;
        IsLoading = true;
        Summary = "이벤트를 불러와서 하나씩 적법성을 검사하는 중… (처음 한 번만)";
        try
        {
            var (list, legalMap) = await Task.Run(() =>
            {
                IEnumerable<MysteryGift> db = EncounterEvent.GetAllEvents();
                var filter = EntityPresenceFilters.GetFilterGift<MysteryGift>(sav.Context, sav.Generation);
                if (filter is not null)
                    db = db.Where(filter);
                var arr = db.ToList();
                foreach (var mg in arr)
                    mg.GiftUsed = false;
                // 모든 이벤트를 이 세이브용으로 미리 만들어서 적법성 검사 (적법성 최우선)
                var legal = new Dictionary<MysteryGift, bool>(ReferenceEqualityComparer.Instance);
                foreach (var mg in arr)
                {
                    // PID·개체값이 무작위인 이벤트가 있어서 몇 번 시도해 봄
                    bool ok = false;
                    for (int attempt = 0; attempt < 3 && !ok; attempt++)
                    {
                        try { ok = Create(sav, mg, out _, out var l) is not null && l; }
                        catch (Exception) { break; }
                    }
                    legal[mg] = ok;
                }
                return (arr, legal);
            });
            _raw = list;
            _legal = legalMap;
            _loadedFor = sav;

            SpeciesChoices.Clear();
            SpeciesChoices.Add(new ComboItem("(전체)", -1));
            var present = list.Select(g => (int)g.Species).ToHashSet();
            foreach (var c in GameInfo.FilteredSources.Species.Where(c => present.Contains(c.Value)))
                SpeciesChoices.Add(c);
            Apply();
        }
        catch (Exception ex)
        {
            Summary = "불러오기 실패: " + ex.Message;
        }
        finally
        {
            IsLoading = false;
        }
    }

    private void Apply()
    {
        if (_loadedFor is null)
            return;
        IEnumerable<MysteryGift> res = _raw;
        if (LegalOnly)
            res = res.Where(IsLegal);
        if (Species is { Value: > 0 } sp)
            res = res.Where(g => g.Species == sp.Value);
        if (Generation > 0)
            res = res.Where(g => g.Generation == Generation + 3);
        res = ShinyFilter switch { 1 => res.Where(g => g.IsShiny), 2 => res.Where(g => !g.IsShiny), _ => res };
        res = EggFilter switch { 1 => res.Where(g => g.IsEgg), 2 => res.Where(g => !g.IsEgg), _ => res };
        var q = Search.Trim();
        if (q.Length > 0)
        {
            var names = GameInfo.Strings.specieslist;
            res = res.Where(g => g.CardTitle.Contains(q, StringComparison.CurrentCultureIgnoreCase)
                                 || (g.Species < names.Length && names[g.Species].Contains(q, StringComparison.CurrentCultureIgnoreCase))
                                 || g.OriginalTrainerName.Contains(q, StringComparison.CurrentCultureIgnoreCase)
                                 || g.CardID.ToString() == q);
        }
        var arr = res.ToList();
        Results.Clear();
        foreach (var g in arr)
            Results.Add(new GiftRowViewModel(this, g));
        var legalCount = _raw.Count(IsLegal);
        Summary = $"{arr.Count}개 표시 · 적법 {legalCount} / 전체 {_raw.Count} ({PKHeXRuntime.GetVersionName(_loadedFor.Version)} 기준)";
    }

    [RelayCommand]
    private void ResetFilters()
    {
        Search = "";
        Species = SpeciesChoices.FirstOrDefault();
        Generation = ShinyFilter = EggFilter = 0;
    }

    /// <summary>이벤트 → 이 세이브의 포켓몬 (PC판 ClickView 와 동일한 절차)</summary>
    public PKM? Create(MysteryGift gift, out string message) => Create(main.Sav, gift, out message, out _);

    /// <summary>
    /// 이벤트 → 세이브 형식 포켓몬 + 적법성.
    /// HOME 에서 받는 이벤트(8세대 이후)는 실제로 HOME 추적 값이 반드시 붙어 있으므로,
    /// 값이 비어 있어서만 부적법인 경우에 한해 무작위 추적 값을 넣고 다시 검사합니다.
    /// </summary>
    public static PKM? Create(SaveFile? sav, MysteryGift gift, out string message, out bool legal)
    {
        message = "";
        legal = false;
        if (sav is null)
            return null;
        var temp = gift.ConvertToPKM(sav, EncounterCriteria.Unrestricted);
        var pk = EntityConverter.ConvertToType(temp, sav.PKMType, out var c);
        if (pk is null)
        {
            message = "이 세이브 형식으로 바꿀 수 없어요: " + c.GetDisplayString(temp, sav.PKMType);
            return null;
        }
        sav.AdaptToSaveFile(pk);
        pk.RefreshChecksum();
        var la = new LegalityAnalysis(pk);
        if (!la.Valid && pk is IHomeTrack { Tracker: 0 } home)
        {
            home.Tracker = (ulong)Random.Shared.NextInt64(1, long.MaxValue);
            pk.RefreshChecksum();
            var la2 = new LegalityAnalysis(pk);
            if (la2.Valid) la = la2;
            else { home.Tracker = 0; pk.RefreshChecksum(); }
        }
        legal = la.Valid;
        message = la.Valid ? "적법" : "부적법 — 적법성 탭을 확인해 주세요";
        return pk;
    }

    /// <summary>적법으로 확인된 이벤트는 적법하게 나올 때까지 다시 생성 (무작위 값 때문에)</summary>
    public PKM? CreateBest(MysteryGift gift, out string msg)
    {
        PKM? last = null;
        msg = "";
        int tries = IsLegal(gift) ? 50 : 1;
        for (int i = 0; i < tries; i++)
        {
            last = Create(main.Sav, gift, out msg, out var legal);
            if (last is null || legal)
                break;
        }
        return last;
    }

    internal void ToEditor(GiftRowViewModel row)
    {
        var pk = CreateBest(row.Gift, out var msg);
        if (pk is null) { main.Toast(msg, true); return; }
        main.Box.ClearOrigin();
        main.Editor.Load(pk);
        main.ShowEditor();
        main.Toast($"{row.Title} → 편집기 ({msg})", msg.StartsWith("부적법"));
    }

    internal void ToBox(GiftRowViewModel row)
    {
        if (main.Sav is not { } sav) return;
        var pk = CreateBest(row.Gift, out var msg);
        if (pk is null) { main.Toast(msg, true); return; }
        int box = main.Box.CurrentBox;
        for (int b = 0; b < sav.BoxCount; b++)
        {
            int bb = (box + b) % sav.BoxCount;
            for (int s = 0; s < sav.BoxSlotCount; s++)
            {
                if (sav.GetBoxSlotAtIndex(bb, s).Species != 0)
                    continue;
                sav.SetBoxSlotAtIndex(pk, bb, s);
                main.MarkDirty();
                main.Box.Refresh();
                main.Toast($"{bb + 1}번 박스 {s + 1}번째에 넣었어요. ({msg})", msg.StartsWith("부적법"));
                return;
            }
        }
        main.Toast("빈 칸이 없어요.", true);
    }
}

public sealed partial class GiftRowViewModel(GiftDbViewModel owner, MysteryGift gift) : ObservableObject
{
    public MysteryGift Gift => gift;

    public Bitmap? Sprite => gift.IsEgg
        ? SpriteProvider.Egg
        : SpriteProvider.GetPokemon(gift.Species, gift.Form, gift.Gender is 0 or 1 ? gift.Gender : (byte)0, 0, gift.IsShiny, gift.Context);

    public bool IsShiny => gift.IsShiny;
    public bool IsLegal => owner.IsLegal(gift);
    public bool IsEgg => gift.IsEgg;

    public string Title => string.IsNullOrWhiteSpace(gift.CardTitle) ? "(제목 없음)" : gift.CardTitle.Replace('　', ' ').Trim();

    public string Line1
    {
        get
        {
            var s = GameInfo.Strings;
            var name = gift.Species < s.specieslist.Length ? s.specieslist[gift.Species] : $"#{gift.Species}";
            var lv = gift.Level > 0 ? $" Lv.{gift.Level}" : "";
            var item = gift.HeldItem > 0 && gift.HeldItem < s.itemlist.Length ? $" @ {s.itemlist[gift.HeldItem]}" : "";
            return (gift.IsEgg ? $"{name} (알)" : name + lv) + item;
        }
    }

    public string Line2
    {
        get
        {
            var ot = gift.IsEgg || string.IsNullOrWhiteSpace(gift.OriginalTrainerName) ? "" : $"어버이 {gift.OriginalTrainerName} · ";
            var card = gift.CardID > 0 ? $"#{gift.CardID:0000} · " : "";
            return $"{card}{ot}{gift.Generation}세대 {gift.Extension.ToUpperInvariant()}";
        }
    }

    [RelayCommand]
    private void Open() => owner.ToEditor(this);

    [RelayCommand]
    private void ToBox() => owner.ToBox(this);
}
