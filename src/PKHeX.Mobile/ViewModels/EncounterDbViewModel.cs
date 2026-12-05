using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PKHeX.Core;
using PKHeX.Core.Searching;
using PKHeX.Mobile.Services;

namespace PKHeX.Mobile.ViewModels;

/// <summary>
/// 인카운터(만남) 데이터베이스 — PC판 SAV_Encounters 이식.
/// EncounterMovesetGenerator 로 '이 포켓몬(·기술)을 얻을 수 있는 모든 만남'을 찾고,
/// 결과마다 이 세이브용 포켓몬을 만들어 적법성을 검사합니다. (기본: 적법만 보기)
/// </summary>
public sealed partial class EncounterDbViewModel(MainViewModel main) : ViewModelBase
{
    public const int MaxResults = 3000;
    private CancellationTokenSource? _cts;
    private List<EncounterRowViewModel> _all = [];

    public ObservableCollection<EncounterRowViewModel> Results { get; } = [];
    public IReadOnlyList<ComboItem> SpeciesList => GameInfo.FilteredSources.Species;
    public IReadOnlyList<ComboItem> MoveList => GameInfo.FilteredSources.Moves;
    public ObservableCollection<ComboItem> VersionList { get; } = [];

    [ObservableProperty] private ComboItem? _species;
    [ObservableProperty] private ComboItem? _move1;
    [ObservableProperty] private ComboItem? _move2;
    [ObservableProperty] private ComboItem? _version;
    [ObservableProperty] private int _shinyFilter;  // 0 전체, 1 이로치 고정, 2 이로치 아님
    [ObservableProperty] private int _eggFilter;    // 0 전체, 1 알, 2 알 아님
    [ObservableProperty] private bool _typeWild = true;
    [ObservableProperty] private bool _typeStatic = true;
    [ObservableProperty] private bool _typeTrade = true;
    [ObservableProperty] private bool _typeGift = true;
    [ObservableProperty] private bool _typeEgg = true;
    [ObservableProperty] private bool _legalOnly = true;
    [ObservableProperty] private bool _showFilters;
    [ObservableProperty] private bool _isSearching;
    [ObservableProperty] private string _summary = "포켓몬(또는 기술)을 고르고 검색을 눌러 주세요.";

    public bool HasSave => main.Sav is not null;

    partial void OnLegalOnlyChanged(bool value) => ApplyView();

    public void OnSaveChanged()
    {
        _cts?.Cancel();
        _all = [];
        Results.Clear();
        VersionList.Clear();
        VersionList.Add(new ComboItem("(이 세이브에서 가능한 모든 게임)", 0));
        foreach (var g in GameInfo.FilteredSources.Games)
            if (g.Value > 0) VersionList.Add(g);
        Version = VersionList[0];
        OnPropertyChanged(nameof(HasSave));
        OnPropertyChanged(nameof(SpeciesList));
        OnPropertyChanged(nameof(MoveList));
        Summary = "포켓몬(또는 기술)을 고르고 검색을 눌러 주세요.";
    }

    [RelayCommand]
    private void ResetFilters()
    {
        Species = null; Move1 = null; Move2 = null;
        Version = VersionList.FirstOrDefault();
        ShinyFilter = EggFilter = 0;
        TypeWild = TypeStatic = TypeTrade = TypeGift = TypeEgg = true;
        LegalOnly = true;
    }

    private EncounterTypeGroup[] GetTypes()
    {
        var list = new List<EncounterTypeGroup>();
        if (TypeEgg) list.Add(EncounterTypeGroup.Egg);
        if (TypeGift) list.Add(EncounterTypeGroup.Mystery);
        if (TypeStatic) list.Add(EncounterTypeGroup.Static);
        if (TypeTrade) list.Add(EncounterTypeGroup.Trade);
        if (TypeWild) list.Add(EncounterTypeGroup.Slot);
        return [.. list];
    }

    [RelayCommand]
    private void Cancel() => _cts?.Cancel();

    [RelayCommand]
    private async Task Search()
    {
        if (main.Sav is not { } sav) return;
        ushort species = (ushort)(Species?.Value ?? 0);
        var moves = new[] { Move1?.Value ?? 0, Move2?.Value ?? 0 }.Where(m => m > 0).Select(m => (ushort)m).ToArray();
        if (species == 0 && moves.Length == 0)
        {
            main.Toast("포켓몬이나 기술 중 하나는 골라 주세요. (전체 검색은 너무 오래 걸려요)", true);
            return;
        }
        var types = GetTypes();
        if (types.Length == 0)
        {
            main.Toast("만남 종류를 하나 이상 골라 주세요.", true);
            return;
        }

        _cts?.Cancel();
        var cts = _cts = new CancellationTokenSource();
        var token = cts.Token;
        IsSearching = true;
        Summary = "찾는 중…";
        Results.Clear();
        bool? egg = EggFilter switch { 1 => true, 2 => false, _ => null };
        bool? shiny = ShinyFilter switch { 1 => true, 2 => false, _ => null };
        var settings = new SearchSettings { Context = sav.Context, Generation = sav.Generation, Species = species, Version = (GameVersion)(Version?.Value ?? 0) };
        try
        {
            var rows = await Task.Run(() =>
            {
                var versions = settings.GetVersions(sav);
                IEnumerable<IEncounterInfo> res;
                lock (GeneratorLock)
                {
                    EncounterMovesetGenerator.PriorityList = types;
                    try
                    {
                        var list = new List<IEncounterInfo>();
                        var speciesRange = species != 0 ? [species] : Enumerable.Range(1, sav.MaxSpeciesID).Select(i => (ushort)i);
                        foreach (var enc in GetAll(speciesRange, sav, versions, moves, token))
                        {
                            list.Add(enc);
                            if (list.Count >= MaxResults * 2) break;
                        }
                        res = list;
                    }
                    finally
                    {
                        EncounterMovesetGenerator.ResetFilters();
                    }
                }
                if (egg is not null) res = res.Where(z => z.IsEgg == egg);
                if (shiny is not null) res = res.Where(z => z.IsShiny == shiny);
                res = res.Distinct(ReferenceEqualityComparer.Instance).Cast<IEncounterInfo>();
                var filter = EntityPresenceFilters.GetFilterGeneric<IEncounterInfo>(sav.Context);
                if (filter is not null) res = res.Where(filter);

                var outList = new List<EncounterRowViewModel>();
                foreach (var enc in res)
                {
                    if (token.IsCancellationRequested) break;
                    if (outList.Count >= MaxResults) break;
                    bool legal = false;
                    for (int i = 0; i < 3 && !legal; i++)
                    {
                        try { legal = Create(sav, enc, out _, out var l) is not null && l; }
                        catch (Exception) { break; }
                    }
                    outList.Add(new EncounterRowViewModel(this, enc, legal));
                }
                return outList;
            }, token);
            if (token.IsCancellationRequested)
            {
                Summary = "검색을 취소했어요.";
                return;
            }
            _all = rows;
            ApplyView();
        }
        catch (OperationCanceledException)
        {
            Summary = "검색을 취소했어요.";
        }
        catch (Exception ex)
        {
            Summary = "검색 실패: " + ex.Message;
        }
        finally
        {
            if (ReferenceEquals(_cts, cts)) IsSearching = false;
        }
    }

    // EncounterMovesetGenerator.PriorityList 는 전역이라 동시에 한 검색만
    private static readonly object GeneratorLock = new();

    private static IEnumerable<IEncounterInfo> GetAll(IEnumerable<ushort> speciesRange, SaveFile sav, ReadOnlyMemory<GameVersion> versions, ushort[] moves, CancellationToken token)
    {
        var pk = sav.BlankPKM;
        foreach (var s in speciesRange)
        {
            if (token.IsCancellationRequested) yield break;
            var pi = sav.Personal.GetFormEntry(s, 0);
            var fc = pi.FormCount;
            for (byte f = 0; f < fc; f++)
            {
                if (FormInfo.IsBattleOnlyForm(s, f, pk.Format))
                    continue;
                pk.Species = s;
                pk.Form = f;
                pk.SetGender(pk.GetSaneGender());
                EncounterMovesetGenerator.OptimizeCriteria(pk, sav);
                IEnumerable<IEncounterInfo> encs;
                try { encs = EncounterMovesetGenerator.GenerateEncounters(pk, moves, versions).ToList(); }
                catch (Exception) { continue; }
                foreach (var e in encs)
                    yield return e;
            }
        }
    }

    private void ApplyView()
    {
        Results.Clear();
        foreach (var r in LegalOnly ? _all.Where(r => r.IsLegal) : _all)
            Results.Add(r);
        if (_all.Count == 0)
        {
            Summary = "조건에 맞는 만남이 없어요.";
            return;
        }
        var legal = _all.Count(r => r.IsLegal);
        Summary = $"{Results.Count}개 표시 · 적법 {legal} / 전체 {_all.Count}" + (_all.Count >= MaxResults ? $" (최대 {MaxResults}개까지)" : "");
    }

    /// <summary>
    /// 만남 → 이 세이브의 포켓몬 (PC판 ClickView 와 같은 절차, 기준은 무작위(Unrestricted)).
    /// HOME 을 거쳐야 하는 경우 추적 값이 비어서만 부적법이면 무작위 추적 값을 넣고 재검사.
    /// </summary>
    public static PKM? Create(SaveFile sav, IEncounterInfo enc, out string message, out bool legal)
    {
        legal = false;
        var temp = enc.ConvertToPKM(GetTrainer(sav, enc), EncounterCriteria.Unrestricted);
        var pk = EntityConverter.ConvertToType(temp, sav.PKMType, out var c);
        if (pk is null)
        {
            message = "이 세이브 형식으로 바꿀 수 없어요: " + c.GetDisplayString(temp, sav.PKMType);
            return null;
        }
        sav.AdaptToSaveFile(pk);
        pk.RefreshChecksum();
        var la = new LegalityAnalysis(pk);
        if (!la.Valid)
            la = Repair(pk, la);
        legal = la.Valid;
        message = legal ? "적법" : "부적법 — 적법성 탭을 확인해 주세요";
        return pk;
    }

    /// <summary>
    /// 만남을 만들 트레이너. 1·2세대(버추얼 콘솔)에는 한국어판이 없으므로
    /// 한국어 세이브라면 영어판 트레이너(이름은 영문만)로 만듦 — PC판이 트레이너 DB 에서 언어를 골라 쓰는 것과 같은 취지.
    /// </summary>
    private static ITrainerInfo GetTrainer(SaveFile sav, IEncounterInfo enc)
    {
        if (enc.Generation > 2)
            return sav;
        var lang = (LanguageID)sav.Language;
        if (lang is LanguageID.Korean or LanguageID.ChineseS or LanguageID.ChineseT or LanguageID.None or LanguageID.UNUSED_6)
            lang = LanguageID.English;
        var ot = sav.OT;
        bool ascii = ot.Length is > 0 and <= 7 && ot.All(ch => ch is >= 'A' and <= 'Z' or >= 'a' and <= 'z' or >= '0' and <= '9');
        if (lang != LanguageID.Japanese && !ascii)
            ot = "PKHeX";
        return new SimpleTrainerInfo(sav, enc.Version)
        {
            OT = ot,
            Language = (int)lang,
            TID16 = sav.TID16,
            SID16 = 0,
            Gender = sav.Gender,
        };
    }

    /// <summary>
    /// 옮겨 오는 과정(HOME 등)에서 실제로 생기는 값만 보정. 아래 방법을 '따로따로' 시도해서
    /// 적법해지는 첫 방법만 남기고, 하나도 안 되면 원래대로 되돌림.
    /// ① HOME 추적 값  ② 떠올리기 기술을 PKHeX 추천값으로  ③ ①+②
    /// </summary>
    private static LegalityAnalysis Repair(PKM pk, LegalityAnalysis la)
    {
        Span<ushort> before = stackalloc ushort[4];
        pk.GetRelearnMoves(before);
        Span<ushort> suggested = stackalloc ushort[4];
        la.GetSuggestedRelearnMoves(suggested);
        bool canRelearn = !suggested.SequenceEqual(before);
        bool canTrack = pk is IHomeTrack { Tracker: 0 };
        var tracker = (ulong)Random.Shared.NextInt64(1, long.MaxValue);

        LegalityAnalysis Try(bool track, bool relearn, ReadOnlySpan<ushort> rel, ReadOnlySpan<ushort> orig)
        {
            if (pk is IHomeTrack h) h.Tracker = track ? tracker : 0;
            pk.SetRelearnMoves(relearn ? rel : orig);
            pk.RefreshChecksum();
            return new LegalityAnalysis(pk);
        }

        if (canTrack)
        {
            var r = Try(true, false, suggested, before);
            if (r.Valid) return r;
        }
        if (canRelearn)
        {
            var r = Try(false, true, suggested, before);
            if (r.Valid) return r;
        }
        if (canTrack && canRelearn)
        {
            var r = Try(true, true, suggested, before);
            if (r.Valid) return r;
        }
        return Try(false, false, suggested, before); // 원래대로
    }

    public PKM? CreateBest(IEncounterInfo enc, bool knownLegal, out string msg)
    {
        msg = "";
        if (main.Sav is not { } sav) return null;
        PKM? last = null;
        for (int i = 0; i < (knownLegal ? 50 : 1); i++)
        {
            last = Create(sav, enc, out msg, out var legal);
            if (last is null || legal) break;
        }
        return last;
    }

    internal void ToEditor(EncounterRowViewModel row)
    {
        var pk = CreateBest(row.Encounter, row.IsLegal, out var msg);
        if (pk is null) { main.Toast(msg, true); return; }
        main.Box.ClearOrigin();
        main.Editor.Load(pk);
        main.ShowEditor();
        main.Toast($"{row.Title} → 편집기 ({msg})", !row.IsLegal);
    }

    internal void ToBox(EncounterRowViewModel row)
    {
        if (main.Sav is not { } sav) return;
        var pk = CreateBest(row.Encounter, row.IsLegal, out var msg);
        if (pk is null) { main.Toast(msg, true); return; }
        int box = main.Box.CurrentBox;
        for (int b = 0; b < sav.BoxCount; b++)
        {
            int bb = (box + b) % sav.BoxCount;
            for (int s = 0; s < sav.BoxSlotCount; s++)
            {
                if (sav.GetBoxSlotAtIndex(bb, s).Species != 0) continue;
                sav.SetBoxSlotAtIndex(pk, bb, s);
                main.MarkDirty();
                main.Box.Refresh();
                main.Toast($"{bb + 1}번 박스 {s + 1}번째에 넣었어요. ({msg})", !row.IsLegal);
                return;
            }
        }
        main.Toast("빈 칸이 없어요.", true);
    }
}

public sealed partial class EncounterRowViewModel(EncounterDbViewModel owner, IEncounterInfo enc, bool legal) : ObservableObject
{
    public IEncounterInfo Encounter => enc;
    public bool IsLegal => legal;
    public bool IsShiny => enc.IsShiny;

    public Bitmap? Sprite => enc.IsEgg
        ? SpriteProvider.Egg
        : SpriteProvider.GetPokemon(enc.Species, enc.Form, 0, 0, enc.IsShiny, enc.Context);

    public string TypeName => enc switch
    {
        _ when enc.IsEgg => "알",
        MysteryGift => "이벤트",
        _ when enc.GetType().Name.Contains("Slot") => "야생",
        _ when enc.GetType().Name.Contains("Trade") => "교환",
        _ => "고정",
    };

    public string Title
    {
        get
        {
            var s = GameInfo.Strings.specieslist;
            var name = enc.Species < s.Length ? s[enc.Species] : $"#{enc.Species}";
            if (enc is MysteryGift mg && !string.IsNullOrWhiteSpace(mg.CardTitle))
                return $"{name} · {mg.CardTitle.Replace('　', ' ').Trim()}";
            return name;
        }
    }

    public string Line1
    {
        get
        {
            var lv = enc.LevelMin == enc.LevelMax ? $"Lv.{enc.LevelMin}" : $"Lv.{enc.LevelMin}~{enc.LevelMax}";
            string loc = "";
            try
            {
                var id = enc.IsEgg ? enc.EggLocation : enc.Location;
                if (id != 0)
                    loc = GameInfo.GetLocationName(enc.IsEgg, id, enc.Generation, enc.Generation, enc.Version);
            }
            catch (Exception) { /* 장소 이름 없음 */ }
            return string.IsNullOrWhiteSpace(loc) ? lv : $"{lv} · {loc}";
        }
    }

    public string Line2 => $"{TypeName} · {PKHeXRuntime.GetVersionName(enc.Version)} · {enc.Generation}세대";

    [RelayCommand]
    private void Open() => owner.ToEditor(this);

    [RelayCommand]
    private void ToBox() => owner.ToBox(this);
}
