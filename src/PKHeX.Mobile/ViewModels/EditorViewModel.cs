using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PKHeX.Core;
using PKHeX.Core.AutoMod;
using PKHeX.Mobile.Services;

namespace PKHeX.Mobile.ViewModels;

/// <summary>
/// 포켓몬 1마리 편집기. 화면 값은 곧바로 PKM 에 반영되고, 능력치/스프라이트/적법성은 자동 갱신됩니다.
/// </summary>
public sealed partial class EditorViewModel : ViewModelBase
{
    private readonly MainViewModel _main;
    private PKM _pk;
    private bool _loading;
    private CancellationTokenSource? _legalityCts;

    public EditorViewModel(MainViewModel main)
    {
        _main = main;
        _pk = EntityBlank.GetBlank(EntityContext.Gen9);
        Stats = new ObservableCollection<StatRowViewModel>(StatRowViewModel.CreateAll(this));
        Moves = new ObservableCollection<MoveSlotViewModel>(Enumerable.Range(0, 4).Select(i => new MoveSlotViewModel(this, i, false)));
        Relearn = new ObservableCollection<MoveSlotViewModel>(Enumerable.Range(0, 4).Select(i => new MoveSlotViewModel(this, i, true)));
        Markings = new ObservableCollection<MarkingViewModel>(Enumerable.Range(0, 6).Select(i => new MarkingViewModel(this, i)));
        OTMemory = new MemoryViewModel(this, false);
        HTMemory = new MemoryViewModel(this, true);
    }

    // ───────── 기타: 마크 / 소유자 / 추억 ─────────
    public ObservableCollection<MarkingViewModel> Markings { get; }
    public MemoryViewModel OTMemory { get; }
    public MemoryViewModel HTMemory { get; }
    public bool HasMarkings => _pk is IAppliedMarkings { MarkingCount: > 0 };
    public bool HasHandler => _pk.Format >= 6;

    public string HandlerName
    {
        get => Shown(_pk.HandlingTrainerName);
        set { value = Stored(value); if (_loading || value == _pk.HandlingTrainerName) return; _pk.HandlingTrainerName = value; Touch(nameof(HandlerName)); }
    }

    public int HandlerFriendship
    {
        get => _pk.HandlingTrainerFriendship;
        set { if (_loading) return; _pk.HandlingTrainerFriendship = (byte)Math.Clamp(value, 0, 255); Touch(nameof(HandlerFriendship)); }
    }

    /// <summary>현재 소유자: false = 어버이(OT), true = 다른 트레이너(HT)</summary>
    public bool IsWithHandler
    {
        get => _pk.CurrentHandler == 1;
        set { if (_loading) return; _pk.CurrentHandler = (byte)(value ? 1 : 0); Touch(nameof(IsWithHandler)); }
    }

    private void RefreshExtras()
    {
        foreach (var m in Markings) m.Refresh();
        OTMemory.Refresh();
        HTMemory.Refresh();
    }

    public PKM Entity => _pk;
    internal bool IsLoading => _loading;
    private SaveFile? Sav => _main.Sav;

    // ───────── 목록 ─────────
    public IReadOnlyList<ComboItem> SpeciesList => GameInfo.FilteredSources.Species;
    public IReadOnlyList<ComboItem> ItemList => GameInfo.FilteredSources.Items;
    public IReadOnlyList<ComboItem> MoveList => GameInfo.FilteredSources.Moves;
    public IReadOnlyList<ComboItem> NatureList => GameInfo.FilteredSources.Natures;
    public IReadOnlyList<ComboItem> BallList => GameInfo.FilteredSources.Balls;
    public IReadOnlyList<ComboItem> VersionList => GameInfo.FilteredSources.Games;
    public IReadOnlyList<ComboItem> LanguageList => GameInfo.LanguageDataSource(_pk.Format, _pk.Context);
    public IReadOnlyList<ComboItem> TeraTypeList => GameInfo.Strings.types.Take(18).Select((t, i) => new ComboItem(t, i)).Append(new ComboItem("스텔라", TeraTypeUtil.Stellar)).ToArray();
    public IReadOnlyList<string> FormList => FormConverter.GetFormList(_pk.Species, GameInfo.Strings.types, GameInfo.Strings.forms, GameInfo.GenderSymbolUnicode, _pk.Context);
    public IReadOnlyList<ComboItem> AbilityList => GameInfo.FilteredSources.GetAbilityList(_pk.PersonalInfo);
    public IReadOnlyList<ComboItem> MetLocationList => GameInfo.GetLocationList(_pk.Version, _pk.Context);

    private static ComboItem? Find(IReadOnlyList<ComboItem> list, int value)
    {
        foreach (var c in list)
        {
            if (c.Value == value)
                return c;
        }
        return null;
    }

    // ───────── 세대별로 존재하는 항목 ─────────
    private int Fmt => _pk.Format;
    public bool HasNature => Fmt >= 3;
    public bool HasAbility => Fmt >= 3;
    public bool HasBall => Fmt >= 3;
    public bool HasPID => Fmt >= 3;
    public bool HasEC => Fmt >= 6;
    public bool HasHeldItem => Fmt >= 2;
    public bool HasFriendship => Fmt >= 2;
    public bool HasEggFlag => Fmt >= 2;
    public bool HasGender => Fmt >= 2;
    public bool HasShiny => Fmt >= 2;
    public bool HasSID => Fmt >= 3;
    public bool HasOTGender => Fmt >= 3 || _pk is PK2 { CaughtData: not 0 } || Sav is SAV2 { Version: GameVersion.C };
    public bool HasOriginGame => Fmt >= 3;
    public bool HasMetLocation => Fmt >= 3 || (_pk is PK2 pk2 && (pk2.CaughtData != 0 || Sav is SAV2 { Version: GameVersion.C }));
    public bool HasMetDate => Fmt >= 4;
    public string EVLabel => Fmt <= 2 ? "노력치(경험)" : "노력치";
    public string IVLabel => Fmt <= 2 ? "개체값(DV)" : "개체값";

    // ───────── 불러오기 ─────────
    public void Load(PKM pk)
    {
        _loading = true;
        _pk = pk.Clone();
        if (_pk.Species == 0 && Sav is { } sav)
        {
            _pk = sav.BlankPKM;
            sav.AdaptToSaveFile(_pk);
        }
        _hackedStats = HaX && _pk.Species != 0 && _pk.PartyStatsPresent && HasStoredStatsMismatch(_pk);
        OnPropertyChanged(string.Empty);
        foreach (var s in Stats) s.Refresh();
        foreach (var m in Moves) m.Refresh();
        foreach (var m in Relearn) m.Refresh();
        RefreshExtras();
        _loading = false;
        IsModified = false;
        RefreshDerived();
    }

    // ───────── PKHaX 모드 ─────────
    public bool HaX => PKHeXRuntime.HaX;

    /// <summary>PKHaX 모드가 켜지거나 꺼졌을 때: 목록을 다시 읽고, 꺼지면 HaX 전용 입력을 정리해요.</summary>
    public void OnHaXChanged()
    {
        bool wasLoading = _loading;
        _loading = true;
        if (!HaX) _hackedStats = false;
        OnPropertyChanged(string.Empty);
        foreach (var m in Moves) m.Refresh();
        foreach (var m in Relearn) m.Refresh();
        _loading = wasLoading;
        RefreshDerived();
    }

    private bool _hackedStats;
    /// <summary>실수치 직접 입력 (PC판 '능력치 직접 수정'). 켜 두면 실수치를 다시 계산하지 않아요.</summary>
    public bool HackedStats
    {
        get => _hackedStats;
        set
        {
            if (value && !HaX) value = false;
            if (_hackedStats == value) return;
            _hackedStats = value;
            OnPropertyChanged();
            if (_loading) return;
            IsModified = true;
            RefreshDerived(); // 끄면 원래 공식으로 다시 계산
        }
    }

    public bool ShowHackedStats => HaX && _pk.Species != 0;

    private static bool HasStoredStatsMismatch(PKM pk)
    {
        var c = pk.GetStats(pk.PersonalInfo); // HP, 공격, 방어, 스피드, 특공, 특방
        return c[0] != pk.Stat_HPMax || c[1] != pk.Stat_ATK || c[2] != pk.Stat_DEF
            || c[3] != pk.Stat_SPE || c[4] != pk.Stat_SPA || c[5] != pk.Stat_SPD;
    }

    /// <summary>HaX: 특성을 개체 정보와 상관없이 고르기 (4세대부터, PC판과 같음)</summary>
    public bool ShowFreeAbility => HaX && Fmt >= 4;
    public bool ShowNormalAbility => HasAbility && !ShowFreeAbility;
    public IReadOnlyList<ComboItem> AllAbilityList => GameInfo.FilteredSources.Abilities;
    public ComboItem? FreeAbility
    {
        get => Find(AllAbilityList, _pk.Ability);
        set
        {
            if (_loading || value is null || value.Value == _pk.Ability) return;
            _pk.Ability = value.Value;
            Touch(nameof(FreeAbility), nameof(AbilityIndex));
        }
    }

    /// <summary>HaX: 폼 번호를 직접 입력 (4세대부터)</summary>
    public bool ShowFreeForm => HaX && Fmt >= 4 && _pk.Species != 0;
    public long FormNumber
    {
        get => _pk.Form;
        set
        {
            if (_loading) return;
            var v = (byte)Math.Clamp(value, 0, 255);
            if (v == _pk.Form) return;
            _pk.Form = v;
            OnPropertyChanged(nameof(Form));
            OnPropertyChanged(nameof(AbilityList));
            OnPropertyChanged(nameof(AbilityIndex));
            Touch(nameof(FormNumber), nameof(HasFormArgument));
        }
    }

    /// <summary>불러온 뒤 바뀐 게 있는지 (칸에 저장하면 다시 false)</summary>
    [ObservableProperty] private bool _isModified;

    public void MarkSaved() => IsModified = false;

    public bool HasEntity => _pk.Species != 0;
    public string SpeciesName => _pk.Species == 0 ? "빈 칸" : _pk.Species < GameInfo.Strings.specieslist.Length ? GameInfo.Strings.specieslist[_pk.Species] : $"#{_pk.Species}";

    /// <summary>좁은 화면에서 보고 있는 편집기 묶음: 0 기본, 1 능력치, 2 기술, 3 만남, 4 기타, 5 적법성</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowBasics), nameof(ShowStats), nameof(ShowMoves), nameof(ShowOrigin), nameof(ShowExtra), nameof(ShowLegality))]
    private int _section;

    /// <summary>좁은 화면이면 묶음을 하나씩, 넓으면 전부 카드로 보여 줘요 (화면이 정해 줌)</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowBasics), nameof(ShowStats), nameof(ShowMoves), nameof(ShowOrigin), nameof(ShowExtra), nameof(ShowLegality))]
    private bool _isPaged;

    public bool ShowBasics => !IsPaged || Section == 0;
    public bool ShowStats => !IsPaged || Section == 1;
    public bool ShowMoves => !IsPaged || Section == 2;
    public bool ShowOrigin => !IsPaged || Section == 3;
    public bool ShowExtra => !IsPaged || Section == 4;
    public bool ShowLegality => !IsPaged || Section == 5;

    public MainViewModel Main => _main;

    // ───────── 편집 중인 포켓몬을 원하는 박스·칸에 바로 복사 ─────────
    public bool CanCopyToBox => Sav is { BoxCount: > 0 };
    public IReadOnlyList<string> CopyBoxNames => _main.Box.BoxNames;
    public IReadOnlyList<string> CopySlotNames =>
        Enumerable.Range(1, Sav?.BoxSlotCount ?? 30).Select(i => $"{i}번 칸").ToArray();

    private int _copyBox, _copySlot;
    public int CopyBox { get => _copyBox; set { if (SetProperty(ref _copyBox, value)) OnPropertyChanged(nameof(CopyTargetInfo)); } }
    public int CopySlot { get => _copySlot; set { if (SetProperty(ref _copySlot, value)) OnPropertyChanged(nameof(CopyTargetInfo)); } }

    public string CopyTargetInfo
    {
        get
        {
            if (Sav is not { } sav || _copyBox < 0 || _copyBox >= sav.BoxCount || _copySlot < 0 || _copySlot >= sav.BoxSlotCount) return "";
            var cur = sav.GetBoxSlotAtIndex(_copyBox, _copySlot);
            return cur.Species == 0 ? "빈 칸이에요" : $"지금: {GameInfo.Strings.Species[cur.Species]} Lv.{cur.CurrentLevel} (덮어써요)";
        }
    }

    private DateTime _overwriteArmed;

    [RelayCommand]
    private void CopyToBox()
    {
        if (Sav is not { } sav) { _main.Toast("먼저 세이브 파일을 열어 주세요.", true); return; }
        if (_pk.Species == 0) { _main.Toast("빈 포켓몬은 복사할 수 없어요.", true); return; }
        int box = Math.Clamp(_copyBox, 0, sav.BoxCount - 1), slot = Math.Clamp(_copySlot, 0, sav.BoxSlotCount - 1);
        var cur = sav.GetBoxSlotAtIndex(box, slot);
        if (cur.Species != 0 && DateTime.UtcNow - _overwriteArmed > TimeSpan.FromSeconds(3))
        {
            _overwriteArmed = DateTime.UtcNow;
            _main.Toast($"{box + 1}번 박스 {slot + 1}번 칸에 {GameInfo.Strings.Species[cur.Species]}가 있어요. 덮어쓰려면 3초 안에 한 번 더 눌러 주세요.", true);
            return;
        }
        _overwriteArmed = default;
        try
        {
            sav.SetBoxSlotAtIndex(Export(), box, slot);
            _main.MarkDirty();
            _main.Box.Refresh();
            OnPropertyChanged(nameof(CopyTargetInfo));
            _main.Toast($"{box + 1}번 박스 {slot + 1}번 칸에 복사했어요.");
        }
        catch (Exception ex)
        {
            _main.Toast("복사 실패: " + ex.Message, true);
        }
    }

    [RelayCommand]
    private void RefreshCopyTarget()
    {
        OnPropertyChanged(nameof(CanCopyToBox));
        OnPropertyChanged(nameof(CopySlotNames));
        if (Sav is { } sav)
        {
            if (_copyBox >= sav.BoxCount) CopyBox = 0;
            if (_copySlot >= sav.BoxSlotCount) CopySlot = 0;
        }
        OnPropertyChanged(nameof(CopyTargetInfo));
    }

    public PKM Export()
    {
        var pk = _pk.Clone();
        if (pk.Species != 0)
        {
            if (!HackedStats)
                pk.ResetPartyStats();
            pk.RefreshChecksum();
        }
        return pk;
    }

    internal void Touch(params string[] props)
    {
        if (_loading)
            return;
        foreach (var p in props)
            OnPropertyChanged(p);
        IsModified = true;
        RefreshDerived();
    }

    private void RefreshDerived()
    {
        if (_pk.Species != 0 && !HackedStats)
        {
            var stats = _pk.GetStats(_pk.PersonalInfo);
            _pk.SetStats(stats);
        }
        foreach (var s in Stats) s.Refresh();
        OnPropertyChanged(nameof(Sprite));
        OnPropertyChanged(nameof(ItemSprite));
        OnPropertyChanged(nameof(BallSprite));
        OnPropertyChanged(nameof(IsShiny));
        OnPropertyChanged(nameof(PID));
        OnPropertyChanged(nameof(EncryptionConstant));
        OnPropertyChanged(nameof(Gender));
        OnPropertyChanged(nameof(IsMale));
        OnPropertyChanged(nameof(IsFemale));
        OnPropertyChanged(nameof(IsGenderless));
        OnPropertyChanged(nameof(CanChangeGender));
        OnPropertyChanged(nameof(CanBeMale));
        OnPropertyChanged(nameof(CanBeFemale));
        OnPropertyChanged(nameof(CanBeGenderless));
        OnPropertyChanged(nameof(GenderHint));
        OnPropertyChanged(nameof(EVTotal));
        OnPropertyChanged(nameof(IVTotal));
        OnPropertyChanged(nameof(HiddenPower));
        OnPropertyChanged(nameof(HiddenPowerType));
        OnPropertyChanged(nameof(HasHiddenPower));
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(HasEntity));
        OnPropertyChanged(nameof(SpeciesName));
        OnPropertyChanged(nameof(FormatInfo));
        OnPropertyChanged(nameof(ShowHackedStats));
        OnPropertyChanged(nameof(ShowFreeForm));
        OnPropertyChanged(nameof(FormNumber));
        OnPropertyChanged(nameof(FreeAbility));
        ScheduleLegality();
    }

    // ───────── 상단 요약 ─────────
    public Bitmap? Sprite => SpriteProvider.GetPokemon(_pk);
    public Bitmap? ItemSprite => SpriteProvider.GetItem(_pk.HeldItem, _pk.Context);
    public Bitmap? BallSprite => _pk.Species == 0 ? null : SpriteProvider.GetBall(_pk.Ball);
    public Bitmap? ShinyIcon => SpriteProvider.ShinyStar;
    public string Title => _pk.Species == 0 ? "빈 칸" : $"{(_pk.IsNicknamed ? Shown(_pk.Nickname) : GameInfo.Strings.specieslist[_pk.Species])}  Lv.{_pk.CurrentLevel}";
    public string FormatInfo => $"{_pk.GetType().Name} · {PKHeXRuntime.GetVersionName(_pk.Version)}";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIllegal), nameof(ShowLegalBadge))]
    private bool _isLegal = true;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLegality), nameof(IsIllegal), nameof(ShowLegalBadge))]
    private string _legalitySummary = "";
    public bool ShowLegalBadge => IsLegal && HasLegality;
    [ObservableProperty] private string _legalityReport = "";
    [ObservableProperty] private bool _isBusy;
    public bool IsIllegal => !IsLegal && HasLegality;
    public bool HasLegality => LegalitySummary.Length > 0;

    private void ScheduleLegality()
    {
        _legalityCts?.Cancel();
        var cts = _legalityCts = new CancellationTokenSource();
        var pk = _pk.Clone();
        if (pk.Species == 0)
        {
            IsLegal = true;
            LegalitySummary = "";
            LegalityReport = "";
            return;
        }
        _ = Task.Run(async () =>
        {
            await Task.Delay(250, cts.Token);
            var la = new LegalityAnalysis(pk);
            var report = la.Report(PKHeXRuntime.Language, true);
            var valid = la.Valid;
            if (cts.IsCancellationRequested)
                return;
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                IsLegal = valid;
                LegalitySummary = valid ? "적법" : "부적법";
                LegalityReport = report;
            });
        }, cts.Token).ContinueWith(_ => { }, TaskScheduler.Default);
    }

    // ───────── 기본 정보 ─────────
    public ComboItem? Species
    {
        get => Find(SpeciesList, _pk.Species);
        set
        {
            if (_loading || value is null || value.Value == _pk.Species)
                return;
            _pk.Species = (ushort)value.Value;
            var forms = FormList.Count;
            if (_pk.Form >= forms)
                _pk.Form = 0;
            if (!_pk.IsNicknamed)
                _pk.ClearNickname();
            NormalizeGender();
            _pk.RefreshAbility(Math.Clamp(_pk.AbilityNumber >> 1, 0, 2));
            OnPropertyChanged(string.Empty);
            foreach (var m in Moves) m.Refresh();
            RefreshExtras();
            IsModified = true;
            RefreshDerived();
        }
    }

    public string Nickname
    {
        get => Shown(_pk.Nickname);
        set
        {
            value = Stored(value);
            if (_loading || value == _pk.Nickname)
                return;
            _pk.SetNickname(value);
            Touch(nameof(Nickname), nameof(IsNicknamed));
        }
    }

    public bool IsNicknamed
    {
        get => _pk.IsNicknamed;
        set
        {
            if (_loading || value == _pk.IsNicknamed)
                return;
            if (value) _pk.IsNicknamed = true;
            else _pk.ClearNickname();
            Touch(nameof(Nickname), nameof(IsNicknamed));
        }
    }

    public int Level
    {
        get => _pk.CurrentLevel;
        set
        {
            if (_loading) return;
            var lv = (byte)Math.Clamp(value, 1, 100);
            if (lv == _pk.CurrentLevel) return;
            _pk.CurrentLevel = lv;
            Touch(nameof(Level), nameof(EXP));
        }
    }

    public uint EXP
    {
        get => _pk.EXP;
        set
        {
            if (_loading || value == _pk.EXP) return;
            _pk.EXP = Math.Min(value, Experience.GetEXP(100, _pk.PersonalInfo.EXPGrowth));
            _pk.Stat_Level = _pk.CurrentLevel;
            Touch(nameof(Level), nameof(EXP));
        }
    }

    public ComboItem? Nature
    {
        get => Find(NatureList, (int)_pk.Nature);
        set
        {
            if (_loading || value is null) return;
            var old = _pk.Nature;
            _pk.Nature = (Core.Nature)value.Value;
            if (_pk.Format < 8 || _pk.StatAlignment == old)
                _pk.StatAlignment = _pk.Nature;
            if (_pk.Format <= 4) // 3~4세대는 성격이 PID 에 묶여 있음
                _pk.SetPIDNature(_pk.Nature);
            Touch(nameof(Nature), nameof(StatNature));
        }
    }

    public bool HasStatNature => _pk.Format >= 8;
    public ComboItem? StatNature
    {
        get => Find(NatureList, (int)_pk.StatAlignment);
        set
        {
            if (_loading || value is null) return;
            _pk.StatAlignment = (Core.Nature)value.Value;
            Touch(nameof(StatNature));
        }
    }

    public bool HasForms => FormList.Count > 1;
    public int Form
    {
        get => _pk.Form;
        set
        {
            if (_loading || value < 0 || value == _pk.Form) return;
            _pk.Form = (byte)value;
            _pk.RefreshAbility(Math.Clamp(_pk.AbilityNumber >> 1, 0, 2));
            OnPropertyChanged(nameof(AbilityList));
            OnPropertyChanged(nameof(AbilityIndex));
            Touch(nameof(Form), nameof(FormNumber), nameof(HasFormArgument));
        }
    }

    public bool HasFormArgument => _pk is IFormArgument && FormArgumentUtil.GetFormArgumentMax(_pk.Species, _pk.Form, _pk.Context) > 0;
    public uint FormArgument
    {
        get => _pk is IFormArgument f ? f.FormArgument : 0;
        set
        {
            if (_loading || _pk is not IFormArgument f) return;
            f.FormArgument = value;
            Touch(nameof(FormArgument));
        }
    }

    public ComboItem? HeldItem
    {
        get => Find(ItemList, _pk.HeldItem);
        set
        {
            if (_loading || value is null) return;
            _pk.HeldItem = value.Value;
            Touch(nameof(HeldItem));
        }
    }

    public int AbilityIndex
    {
        get
        {
            var n = _pk.AbilityNumber;
            if (n != 0)
                return n == 4 ? 2 : n >> 1;
            var list = AbilityList;
            for (int i = 0; i < list.Count; i++)
                if (list[i].Value == _pk.Ability) return i;
            return 0;
        }
        set
        {
            if (_loading || value < 0) return;
            _pk.RefreshAbility(value);
            Touch(nameof(AbilityIndex));
        }
    }

    public int Friendship
    {
        get => _pk.CurrentFriendship;
        set
        {
            if (_loading) return;
            _pk.CurrentFriendship = (byte)Math.Clamp(value, 0, 255);
            Touch(nameof(Friendship));
        }
    }

    /// <summary>친밀도 최대(255). 알은 친밀도 칸이 부화 걸음수라 건드리지 않아요.</summary>
    [RelayCommand]
    private void MaxFriendship()
    {
        if (_pk.IsEgg) { _main.Toast("알은 친밀도 칸이 부화까지 남은 걸음수라 최대로 할 수 없어요.", true); return; }
        _pk.CurrentFriendship = 255;
        Touch(nameof(Friendship));
    }

    [RelayCommand]
    private void MaxHandlerFriendship()
    {
        if (_pk.IsEgg) return;
        _pk.HandlingTrainerFriendship = 255;
        Touch(nameof(HandlerFriendship));
    }

    public bool IsEgg
    {
        get => _pk.IsEgg;
        set
        {
            if (_loading || value == _pk.IsEgg) return;
            _pk.IsEgg = value;
            if (value && !_pk.IsNicknamed) _pk.IsNicknamed = true;
            if (!value) _pk.ClearNickname();
            Touch(nameof(IsEgg), nameof(Nickname), nameof(IsNicknamed));
        }
    }

    public ComboItem? Language
    {
        get => Find(LanguageList, _pk.Language);
        set
        {
            if (_loading || value is null || value.Value == _pk.Language) return;
            _pk.Language = value.Value;
            if (!_pk.IsNicknamed) _pk.ClearNickname();
            Touch(nameof(Language), nameof(Nickname));
        }
    }

    public ComboItem? Ball
    {
        get => Find(BallList, _pk.Ball);
        set
        {
            if (_loading || value is null) return;
            _pk.Ball = (byte)value.Value;
            Touch(nameof(Ball));
        }
    }

    // 성별
    public byte Gender => _pk.Gender;
    public bool IsMale { get => _pk.Gender == 0; set { if (value) SetGender(0); } }
    public bool IsFemale { get => _pk.Gender == 1; set { if (value) SetGender(1); } }
    public bool IsGenderless { get => _pk.Gender == 2; set { if (value) SetGender(2); } }
    public bool CanChangeGender => _pk.PersonalInfo.IsDualGender;

    /// <summary>이 포켓몬(종·폼)이 가질 수 있는 성별인지 (0 수컷, 1 암컷, 2 성별 없음)</summary>
    public static bool IsGenderPossible(IGenderDetail pi, byte g)
        => pi.Genderless ? g == 2 : pi.OnlyMale ? g == 0 : pi.OnlyFemale ? g == 1 : g is 0 or 1;

    public bool CanBeMale => IsGenderPossible(_pk.PersonalInfo, 0);
    public bool CanBeFemale => IsGenderPossible(_pk.PersonalInfo, 1);
    public bool CanBeGenderless => IsGenderPossible(_pk.PersonalInfo, 2);

    /// <summary>성별 비율 안내 (예: 수컷 87.5% · 암컷 12.5%)</summary>
    public string GenderHint
    {
        get
        {
            if (_pk.Species == 0) return "";
            var pi = _pk.PersonalInfo;
            if (pi.Genderless) return "성별이 없는 포켓몬";
            if (pi.OnlyMale) return "수컷만 있는 포켓몬";
            if (pi.OnlyFemale) return "암컷만 있는 포켓몬";
            double female = pi.Gender switch
            {
                0x1F => 12.5,
                0x3F => 25,
                0x7F => 50,
                0xBF => 75,
                0xE1 => 87.5,
                _ => Math.Round(pi.Gender / 256.0 * 100, 1),
            };
            return $"수컷 {100 - female:0.#}% · 암컷 {female:0.#}%";
        }
    }

    private void SetGender(byte g)
    {
        if (_loading || _pk.Gender == g) return;
        if (!IsGenderPossible(_pk.PersonalInfo, g))
        {
            // PKHeX 는 원하는 성별이 나올 때까지 개체값/PID 를 계속 다시 뽑아서,
            // 불가능한 성별(예: 메가니움을 '성별 없음')을 고르면 끝나지 않아 앱이 멈췄어요 → 미리 막고 알려 줘요.
            _main.Toast(GenderRefusal(g), true);
            RevertGenderButtons();
            return;
        }
        if (!CanChangeGender || !TryApplyGender(g))
        {
            RevertGenderButtons();
            return;
        }
        Touch(nameof(GenderHint));
    }

    private string GenderRefusal(byte g)
    {
        var pi = _pk.PersonalInfo;
        var name = SpeciesName;
        var topic = Josa(name, "은", "는");
        if (pi.Genderless) return $"{topic} 성별이 없는 포켓몬이라 수컷·암컷으로 바꿀 수 없어요.";
        if (pi.OnlyMale) return $"{topic} 수컷만 있는 포켓몬이에요.";
        if (pi.OnlyFemale) return $"{topic} 암컷만 있는 포켓몬이에요.";
        return $"{topic} 수컷·암컷이 있는 포켓몬이라 '성별 없음'으로 바꿀 수 없어요.";
    }

    /// <summary>받침에 따라 조사 고르기 (메가니움은 / 피카츄는)</summary>
    private static string Josa(string word, string withFinal, string withoutFinal)
    {
        if (string.IsNullOrEmpty(word)) return withoutFinal;
        var c = word[^1];
        bool hasFinal = c is >= '\uAC00' and <= '\uD7A3' && (c - 0xAC00) % 28 != 0;
        return word + (hasFinal ? withFinal : withoutFinal);
    }

    /// <summary>거부했을 때 성별 버튼을 원래 상태로 (바인딩 중이라 한 박자 뒤에)</summary>
    private void RevertGenderButtons() => Dispatcher.UIThread.Post(() =>
    {
        OnPropertyChanged(nameof(IsMale));
        OnPropertyChanged(nameof(IsFemale));
        OnPropertyChanged(nameof(IsGenderless));
    });

    /// <summary>
    /// 가능한 성별로 바꾸기. 1~2세대는 공격 개체값이 성별을 정해서 15부터 내려가며 찾고(이로치 여부는 되도록 유지),
    /// 3세대 이후는 PKHeX 규칙대로(3~5세대 출신은 PID 다시 뽑기 — 가능한 성별만 오므로 금방 끝나요).
    /// </summary>
    private bool TryApplyGender(byte g)
    {
        if (!IsGenderPossible(_pk.PersonalInfo, g))
            return false;
        if (_pk.Gender == g)
            return true;
        if (_pk.Format <= 2)
        {
            int oldAtk = _pk.IV_ATK, fallback = -1;
            bool wasShiny = _pk.IsShiny;
            for (int atk = 15; atk >= 0; atk--)
            {
                _pk.IV_ATK = atk;
                if (_pk.Gender != g) continue;
                if (_pk.IsShiny == wasShiny) return true;
                if (fallback < 0) fallback = atk;
            }
            _pk.IV_ATK = fallback >= 0 ? fallback : oldAtk;
            return fallback >= 0;
        }
        _pk.SetSaneGender(g);
        return _pk.Gender == g;
    }

    /// <summary>
    /// 지금 성별이 이 종에게 불가능한 값이면(종을 바꿨거나 부적법 파일) 먼저 가능한 성별로 맞춰요.
    /// PID 를 다시 뽑는 작업(PID·이로치)이 지금 성별을 기준으로 뽑아서, 이걸 안 하면 끝나지 않을 수 있어요.
    /// </summary>
    private void NormalizeGender()
    {
        var pi = _pk.PersonalInfo;
        if (_pk.Species == 0 || IsGenderPossible(pi, _pk.Gender)) return;
        var g = _pk.GetSaneGender();
        if (!IsGenderPossible(pi, g))
            g = pi.Genderless ? (byte)2 : pi.OnlyFemale ? (byte)1 : (byte)0;
        TryApplyGender(g);
        if (_pk.Gender != g && _pk.Format >= 4)
            _pk.Gender = g;
    }

    // PID / 이로치
    public string PID
    {
        get => _pk.PID.ToString("X8");
        set
        {
            if (_loading) return;
            if (uint.TryParse(value, System.Globalization.NumberStyles.HexNumber, null, out var v) && v != _pk.PID)
            {
                _pk.PID = v;
                if (_pk.Format >= 6 && _pk.Generation is 3 or 4 or 5)
                    _pk.EncryptionConstant = v;
                Touch();
            }
        }
    }

    public string EncryptionConstant
    {
        get => _pk.EncryptionConstant.ToString("X8");
        set
        {
            if (_loading) return;
            if (uint.TryParse(value, System.Globalization.NumberStyles.HexNumber, null, out var v))
            {
                _pk.EncryptionConstant = v;
                Touch();
            }
        }
    }

    public bool IsShiny => _pk.IsShiny;

    [RelayCommand]
    private void ToggleShiny()
    {
        NormalizeGender();
        if (_pk is GBPKM gb)
        {
            // 1~2세대: 이로치·성별이 PID 가 아니라 개체값(DV)으로 정해져요.
            // PKHeX 의 '이로치 끄기'는 PID 를 다시 뽑는 방식이라 이 세대에선 끝없이 반복돼 앱이 멈췄어요.
            if (_pk.IsShiny) SetGBUnshiny(gb);
            else if (!SetGBShiny(gb)) return;
            Touch();
            return;
        }
        _pk.SetIsShiny(!_pk.IsShiny);
        Touch();
    }

    // 2세대 이로치 조건: 방어·스피드·특수 DV 10, 공격 DV 2·3·6·7·10·11·14·15
    private static readonly int[] GBShinyAttack = [2, 3, 6, 7, 10, 11, 14, 15];

    /// <summary>성별을 지키면서 이로치로 (공격 DV 가 성별을 정하니 성별이 바뀌지 않는 값 중 지금 값에 가장 가까운 것)</summary>
    private bool SetGBShiny(GBPKM gb)
    {
        var gender = _pk.Gender;
        int atk = gb.IV_ATK, def = gb.IV_DEF, spe = gb.IV_SPE, spc = gb.IV_SPC;
        foreach (var a in GBShinyAttack.OrderBy(v => Math.Abs(v - atk)).ThenByDescending(v => v))
        {
            gb.IV_ATK = a; gb.IV_DEF = 10; gb.IV_SPE = 10; gb.IV_SPC = 10;
            if (_pk.Gender == gender && _pk.IsShiny)
                return true;
        }
        gb.IV_ATK = atk; gb.IV_DEF = def; gb.IV_SPE = spe; gb.IV_SPC = spc;
        var who = gender == 1 ? SpeciesName + " 암컷" : SpeciesName;
        _main.Toast($"{Josa(who, "은", "는")} 이 세대에서 이로치가 될 수 없어요. (성별을 정하는 공격 개체값과 이로치 조건이 겹치지 않아요)", true);
        return false;
    }

    /// <summary>이로치 해제: 성별과 상관없는 방어 DV 만 바꿔요 (공격 DV·성별 그대로)</summary>
    private void SetGBUnshiny(GBPKM gb)
    {
        var rnd = Util.Rand;
        int v;
        do v = rnd.Next(16); while (v == 10);
        gb.IV_DEF = v;
    }

    /// <summary>
    /// 암호화 상수 다시 뽑기. 적법성 최우선:
    /// 3~5세대 출신은 PID 와 같은 값으로, 그 외엔 PKHeX 규칙(개무소 진화 분기 등)에 맞춰 뽑고,
    /// 원래 적법했는데 바꾼 뒤 부적법해지면(고정 EC 배포·특수 인카운터 등) 되돌려요.
    /// </summary>
    [RelayCommand]
    private void RandomizeEC()
    {
        var old = _pk.EncryptionConstant;
        var wasValid = new LegalityAnalysis(_pk).Valid;
        _pk.SetRandomEC();
        if (wasValid && _pk.EncryptionConstant != old)
        {
            for (int i = 0; i < 8 && !new LegalityAnalysis(_pk).Valid; i++)
                _pk.SetRandomEC();
            if (!new LegalityAnalysis(_pk).Valid)
            {
                _pk.EncryptionConstant = old;
                _main.Toast("이 포켓몬은 암호화 상수가 고정이라 바꾸면 부적법해져요. 원래 값으로 유지했어요.", true);
                Touch();
                return;
            }
        }
        if (_pk.EncryptionConstant == old)
            _main.Toast(_pk.Generation is 3 or 4 or 5 ? "3~5세대 출신은 암호화 상수가 PID 와 같아야 해서 그대로예요." : "암호화 상수를 그대로 유지했어요.");
        Touch();
    }

    [RelayCommand]
    private void RandomizePID()
    {
        if (_pk.Format <= 2) return; // 1~2세대엔 PID 가 없어요 (SetPIDGender 가 끝없이 반복)
        NormalizeGender();
        _pk.SetPIDGender(_pk.Gender);
        Touch();
    }

    // ───────── 능력치 ─────────
    public ObservableCollection<StatRowViewModel> Stats { get; }
    public int MaxIV => _pk.MaxIV;
    public int MaxEV => _pk.MaxEV;
    public int IVTotal => _pk.IVTotal;
    public int EVTotal => _pk.EVTotal;
    // ───────── 잠재파워 (2~7세대, 레츠고 제외) ─────────
    public bool HasHiddenPower => _pk.Species != 0 && _pk.Format is >= 2 and <= 7 && _pk is not PB7;

    public string HiddenPower
    {
        get
        {
            if (!HasHiddenPower) return "";
            Span<int> ivs = stackalloc int[6];
            _pk.GetIVs(ivs);
            var t = Core.HiddenPower.GetType(ivs, _pk.Context);
            return $"잠재파워: {HiddenPowerNames[t]} · 위력 {HiddenPowerPower(ivs)}";
        }
    }

    /// <summary>잠재파워 위력: 2세대 31~70, 3~5세대 30~70, 6세대 이후 60 고정.</summary>
    private int HiddenPowerPower(ReadOnlySpan<int> ivs)
    {
        if (_pk.Context.IsEraGameBoy)
        {
            // DV 순서: HP, 공격, 방어, 스피드, 특수, 특수 (0x8 비트 = 상위 비트)
            int x = ((ivs[4] >> 3) & 1) | (((ivs[3] >> 3) & 1) << 1) | (((ivs[2] >> 3) & 1) << 2) | (((ivs[1] >> 3) & 1) << 3);
            return ((5 * x) + (ivs[4] & 3)) / 2 + 31;
        }
        if (_pk.Format >= 6) return 60;
        int sum = 0;
        for (int i = 0; i < 6; i++) sum |= ((ivs[i] >> 1) & 1) << i;
        return (sum * 40 / 63) + 30;
    }

    /// <summary>잠재파워 타입 이름 (노말·페어리는 잠재파워로 나올 수 없어서 16종)</summary>
    private static readonly string[] HiddenPowerNames =
        ["격투", "비행", "독", "땅", "바위", "벌레", "고스트", "강철", "불", "물", "풀", "전기", "에스퍼", "얼음", "드래곤", "악"];

    public IReadOnlyList<ComboItem> HiddenPowerTypeList { get; } =
        HiddenPowerNames.Select((n, i) => new ComboItem(n, i)).ToArray();

    public ComboItem? HiddenPowerType
    {
        get
        {
            if (!HasHiddenPower) return null;
            Span<int> ivs = stackalloc int[6];
            _pk.GetIVs(ivs);
            return Find(HiddenPowerTypeList, Core.HiddenPower.GetType(ivs, _pk.Context));
        }
        set
        {
            if (_loading || value is null || !HasHiddenPower) return;
            Span<int> cur = stackalloc int[6];
            _pk.GetIVs(cur);
            if (Core.HiddenPower.GetType(cur, _pk.Context) == value.Value)
                return; // 화면 갱신으로 같은 타입이 다시 들어올 때는 개체값을 건드리지 않음
            ApplyHiddenPower(value.Value);
        }
    }

    /// <summary>
    /// 고른 잠재파워 타입에서 가능한 '최대 개체값'으로 맞추기.
    /// 스피드 31 은 항상 유지하고, 그 안에서 31 개수가 가장 많은 조합 → 같으면 특공 > HP > 특방 > 방어 > 공격 순으로 31을 남김.
    /// (예: 얼음 31/30/30/31/31/31, 비행 30/30/30/30/30/31)
    /// 3·4세대 출신처럼 개체값이 PID 와 묶여 있으면 바꾸는 순간 부적법이 되므로 되돌려요.
    /// </summary>
    private void ApplyHiddenPower(int type)
    {
        var old = new int[6];
        _pk.GetIVs(old);
        var wasValid = new LegalityAnalysis(_pk).Valid;

        var ivs = BestHiddenPowerIVs(type, _pk.Context, _pk.MaxIV);
        _pk.SetIVs(ivs);

        var nowValid = new LegalityAnalysis(_pk).Valid;
        if (wasValid && !nowValid)
        {
            _pk.SetIVs(old);
            var why = _pk.Generation is 3 or 4 ? "3·4세대 출신은 개체값이 PID 와 묶여 있어서"
                : _pk.Context.IsEraGameBoy ? "1·2세대는 개체값이 성별·이로치와 묶여 있어서"
                : "이 포켓몬은 개체값이 고정된 만남이라";
            _main.Toast($"{why} 바꾸면 부적법해져요. 원래 개체값으로 유지했어요.", true);
            Touch(nameof(HiddenPowerType));
            return;
        }
        Touch(nameof(HiddenPowerType));
        Span<int> now = stackalloc int[6];
        _pk.GetIVs(now);
        var note = !_pk.Context.IsEraGameBoy && HiddenPowerNeedsEvenSpeed(type) ? " · 이 타입은 스피드가 짝수여야 해서 30이에요" : "";
        _main.Toast($"잠재파워 {HiddenPowerNames[type]}: {string.Join("/", DisplayOrder(now))} (HP/공/방/특공/특방/스핏){note}");
    }

    private static IEnumerable<int> DisplayOrder(ReadOnlySpan<int> v) => [v[0], v[1], v[2], v[4], v[5], v[3]];

    /// <summary>내부 순서(HP, 공격, 방어, 스피드, 특공, 특방) 개체값.</summary>
    public static int[] BestHiddenPowerIVs(int type, EntityContext context, int maxIV)
    {
        if (context.IsEraGameBoy)
        {
            // 2세대: 공격·방어 DV 의 아래 2비트로 타입이 정해짐. 나머지는 15 유지 (위력도 최대).
            var gb = new[] { 15, 15, 15, 15, 15, 15 };
            Core.HiddenPower.SetIVs(type, gb, context);
            return gb;
        }

        // 3세대 이후: 각 개체값 마지막 비트 6개로 타입 결정, 31/30 은 위력도 최대(70)
        // 격투·바위·불꽃·에스퍼는 수식상 스피드가 짝수(30)여야만 나와서, 그때만 스피드 30을 허용해요.
        int best = PickHiddenPowerBits(type, keepSpeed: true);
        if (best < 0)
            best = PickHiddenPowerBits(type, keepSpeed: false);
        var ivs = new int[6];
        for (int i = 0; i < 6; i++)
            ivs[i] = maxIV - 1 + ((best >> i) & 1);
        return ivs;
    }

    /// <summary>스피드 31 유지(가능하면) → 31 개수 최대 → 특공 > HP > 특방 > 방어 > 공격 순으로 31.</summary>
    private static int PickHiddenPowerBits(int type, bool keepSpeed)
    {
        int[] tieOrder = [3, 4, 0, 5, 2, 1]; // 스피드, 특공, HP, 특방, 방어, 공격
        int best = -1, bestScore = -1;
        for (int bits = 0; bits < 64; bits++)
        {
            if (bits * 15 / 63 != type) continue;
            if (keepSpeed && ((bits >> 3) & 1) == 0) continue;
            int score = System.Numerics.BitOperations.PopCount((uint)bits) * 1000;
            for (int k = 0; k < tieOrder.Length; k++)
                if (((bits >> tieOrder[k]) & 1) != 0) score += 1 << (tieOrder.Length - k);
            if (score > bestScore) { bestScore = score; best = bits; }
        }
        return best;
    }

    /// <summary>스피드 31 로는 만들 수 없는 잠재파워 타입 (격투·바위·불꽃·에스퍼).</summary>
    public static bool HiddenPowerNeedsEvenSpeed(int type) => PickHiddenPowerBits(type, keepSpeed: true) < 0;

    public bool HasTeraType => _pk is ITeraType;
    public ComboItem? TeraType
    {
        get => _pk is ITeraType t ? Find(TeraTypeList, (int)t.TeraTypeOriginal) : null;
        set
        {
            if (_loading || value is null || _pk is not ITeraType t) return;
            t.TeraTypeOriginal = (MoveType)value.Value;
            t.TeraTypeOverride = (MoveType)TeraTypeUtil.OverrideNone;
            Touch(nameof(TeraType));
        }
    }

    // ───────── 대단한 특훈 (7세대 ~ Z-A) ─────────
    public bool HasHyperTrain => _pk is IHyperTrain;
    public int HyperTrainMinLevel => Math.Min(_pk.Context.GetHyperTrainMinLevel(), 100); // 레츠고는 Core 값이 101(=불가 표기)이라 100으로
    public string HyperTrainInfo => HasHyperTrain
        ? $"대단한 특훈: 레벨 {HyperTrainMinLevel} 이상에서 가능 · 특훈한 능력은 개체값 31로 계산돼요"
        : "";

    [RelayCommand]
    private void SuggestHyperTrain()
    {
        if (_pk is not IHyperTrain) return;
        if (_pk.CurrentLevel < HyperTrainMinLevel)
        {
            _main.Toast($"대단한 특훈은 레벨 {HyperTrainMinLevel} 이상부터 할 수 있어요.", true);
            return;
        }
        _pk.SetSuggestedHyperTrainingData(); // PKHeX 추천: 31이 아닌 능력만 (낮게 맞춘 공격/스피드는 유지)
        Touch();
    }

    [RelayCommand]
    private void ClearHyperTrain()
    {
        if (_pk is not IHyperTrain t) return;
        t.HyperTrainClear();
        Touch();
    }

    [RelayCommand]
    private void MaxIVs()
    {
        Span<int> ivs = stackalloc int[6];
        ivs.Fill(_pk.MaxIV);
        _pk.SetIVs(ivs);
        Touch();
    }

    /// <summary>1·2세대 노력치(경험치) 모두 최대 65535. 바꾼 뒤 부적법해지면 되돌려요.</summary>
    public bool IsGameBoyEV => Fmt <= 2 && _pk.Species != 0;

    [RelayCommand]
    private void MaxEVsGB()
    {
        if (!IsGameBoyEV) return;
        Span<int> old = stackalloc int[6];
        _pk.GetEVs(old);
        var wasValid = new LegalityAnalysis(_pk).Valid;
        Span<int> evs = stackalloc int[6];
        evs.Fill(_pk.MaxEV);
        _pk.SetEVs(evs);
        if (wasValid && !new LegalityAnalysis(_pk).Valid)
        {
            _pk.SetEVs(old);
            _main.Toast("이 포켓몬은 노력치를 최대로 하면 부적법해져요. 원래 값으로 유지했어요.", true);
        }
        Touch();
    }

    [RelayCommand]
    private void ClearEVs()
    {
        Span<int> evs = stackalloc int[6];
        _pk.SetEVs(evs);
        Touch();
    }

    // ───────── 기술 ─────────
    public ObservableCollection<MoveSlotViewModel> Moves { get; }
    public ObservableCollection<MoveSlotViewModel> Relearn { get; }
    public bool HasRelearn => _pk.Format >= 6;

    [RelayCommand]
    private void SuggestMoves()
    {
        if (_pk.Species == 0) return;
        _pk.SetMoveset();
        _pk.HealPP();
        foreach (var m in Moves) m.Refresh();
        Touch();
    }

    [RelayCommand]
    private void SuggestRelearn()
    {
        if (_pk.Species == 0 || _pk.Format < 6) return;
        var la = new LegalityAnalysis(_pk);
        Span<ushort> moves = stackalloc ushort[4];
        la.GetSuggestedRelearnMoves(moves);
        _pk.SetRelearnMoves(moves);
        foreach (var m in Relearn) m.Refresh();
        Touch();
    }

    // ───────── 트레이너 / 만난 곳 ─────────
    public string OriginalTrainer
    {
        get => Shown(_pk.OriginalTrainerName);
        set
        {
            value = Stored(value);
            if (_loading || value == _pk.OriginalTrainerName) return;
            _pk.OriginalTrainerName = value;
            Touch(nameof(OriginalTrainer));
        }
    }

    public uint DisplayTID
    {
        get => _pk.DisplayTID;
        set { if (_loading) return; _pk.DisplayTID = value; Touch(nameof(DisplayTID)); }
    }

    public uint DisplaySID
    {
        get => _pk.DisplaySID;
        set { if (_loading) return; _pk.DisplaySID = value; Touch(nameof(DisplaySID)); }
    }

    public bool OTFemale
    {
        get => _pk.OriginalTrainerGender == 1;
        set { if (_loading) return; _pk.OriginalTrainerGender = (byte)(value ? 1 : 0); Touch(nameof(OTFemale)); }
    }

    public ComboItem? Version
    {
        get => Find(VersionList, (int)_pk.Version);
        set
        {
            if (_loading || value is null) return;
            _pk.Version = (GameVersion)value.Value;
            OnPropertyChanged(nameof(MetLocationList));
            OnPropertyChanged(nameof(MetLocation));
            Touch(nameof(Version));
        }
    }

    public ComboItem? MetLocation
    {
        get => Find(MetLocationList, _pk.MetLocation);
        set
        {
            if (_loading || value is null) return;
            _pk.MetLocation = (ushort)value.Value;
            Touch(nameof(MetLocation));
        }
    }

    public int MetLevel
    {
        get => _pk.MetLevel;
        set { if (_loading) return; _pk.MetLevel = (byte)Math.Clamp(value, 0, 100); Touch(nameof(MetLevel)); }
    }

    /// <summary>Avalonia 12 의 CalendarDatePicker.SelectedDate 는 DateTime? 이에요 (DateTimeOffset 이면 변환 오류 문구가 떠요).</summary>
    public DateTime? MetDate
    {
        get => _pk.MetDate is { } d ? d.ToDateTime(TimeOnly.MinValue) : null;
        set
        {
            if (_loading || value is null) return;
            _pk.MetDate = DateOnly.FromDateTime(value.Value.Date);
            Touch(nameof(MetDate));
        }
    }

    [RelayCommand]
    private void ApplySaveTrainer()
    {
        if (Sav is not { } sav) return;
        _pk.OriginalTrainerName = sav.OT;
        _pk.OriginalTrainerGender = sav.Gender;
        _pk.ID32 = sav.ID32;
        if (_pk.Language == 0) _pk.Language = sav.Language;
        OnPropertyChanged(string.Empty);
        IsModified = true;
        RefreshDerived();
    }

    // ───────── 특수 문자 · 숨은 바이트 (PC판 Ctrl+클릭) ─────────
    // 5~7세대 이름 속 특수 문자는 게임 내부 코드라 그대로는 깨져 보여요 → 화면용 기호로 바꿔 보여 주고, 넣을 땐 되돌려요
    private string Shown(string raw) => TrashEditorViewModel.Display(raw, _pk.Context);
    private string Stored(string shown) => TrashEditorViewModel.Raw(shown, _pk.Context);

    [RelayCommand]
    private void OpenTrashEditor(string? field)
    {
        if (_pk.Species == 0 || !Enum.TryParse<NameField>(field, out var f)) return;
        var vm = new TrashEditorViewModel(_pk, f);
        vm.Saved += which =>
        {
            switch (which)
            {
                case NameField.Nickname: Touch(nameof(Nickname), nameof(IsNicknamed), nameof(SpeciesName), nameof(Title)); break;
                case NameField.OriginalTrainer: Touch(nameof(OriginalTrainer)); break;
                default: Touch(nameof(HandlerName)); break;
            }
            ScheduleLegality();
            _main.Toast("특수 문자·숨은 바이트를 저장했어요.");
        };
        _main.ShowTrashEditor(vm);
    }

    // ───────── ALM ─────────
    [RelayCommand]
    private async Task Legalize()
    {
        if (_pk.Species == 0) return;
        IsBusy = true;
        try
        {
            ITrainerInfo tr = Sav ?? TrainerSettings.GetSavedTrainerData(_pk.Context);
            var src = _pk.Clone();
            var (result, outcome) = await Task.Run(() => AlmService.Legalize(tr, src));
            Load(result);
            IsModified = true;
            bool valid = new LegalityAnalysis(result).Valid;
            _main.Toast(!valid ? "적법화를 시도했지만 아직 부적법 항목이 있어요."
                : outcome == LegalizeOutcome.KeptTrainer ? "ALM 적법화 완료! 어버이·언어는 그대로예요."
                : outcome == LegalizeOutcome.Default ? "ALM 적법화 완료!"
                : "ALM 적법화 완료! 다만 이 조합으로는 어버이·언어를 지킬 수 없어 기본 트레이너로 만들었어요.");
        }
        catch (MissingMethodException)
        {
            _main.Toast("적법화 실패: PKHeX 와 ALM 버전이 맞지 않아요. 앱 업데이트가 필요해요.", true);
        }
        catch (Exception ex)
        {
            _main.Toast("적법화 실패: " + ex.Message, true);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void SetAllRibbons()
    {
        if (_pk.Species == 0) return;
        RibbonApplicator.SetAllValidRibbons(_pk);
        Touch();
        _main.Toast("달 수 있는 적법한 리본을 모두 달았어요.");
    }

    [RelayCommand]
    private void RemoveRibbons()
    {
        if (_pk.Species == 0) return;
        RibbonApplicator.RemoveAllValidRibbons(_pk);
        Touch();
        _main.Toast("리본을 모두 뗐어요.");
    }

    [RelayCommand]
    private async Task CopyShowdown()
    {
        if (_pk.Species == 0) return;
        var text = ShowdownParsing.GetShowdownText(_pk, new BattleTemplateExportSettings(PKHeXRuntime.Language));
        await _main.Files.SetClipboardAsync(text);
        _main.Toast("쇼다운 세트를 클립보드에 복사했어요.");
    }

    [RelayCommand]
    private void Reset()
    {
        if (Sav is { } sav) Load(sav.BlankPKM);
    }
}

/// <summary>능력치 1줄 (HP/공격/…): 종족값, 개체값, 노력치, 실수치</summary>
public sealed class StatRowViewModel(EditorViewModel owner, int index, string name) : ObservableObject
{
    // PKHeX 내부 순서: HP, 공격, 방어, 스피드, 특공, 특방  /  화면 순서: HP, 공격, 방어, 특공, 특방, 스피드
    private static readonly int[] DisplayToInternal = [0, 1, 2, 4, 5, 3];

    public static IEnumerable<StatRowViewModel> CreateAll(EditorViewModel o)
    {
        string[] names = ["HP", "공격", "방어", "특공", "특방", "스피드"];
        for (int i = 0; i < 6; i++)
            yield return new StatRowViewModel(o, DisplayToInternal[i], names[i]);
    }

    private PKM Pk => owner.Entity;
    public string Name => name;

    public int Base => index switch
    {
        0 => Pk.PersonalInfo.HP, 1 => Pk.PersonalInfo.ATK, 2 => Pk.PersonalInfo.DEF,
        3 => Pk.PersonalInfo.SPE, 4 => Pk.PersonalInfo.SPA, _ => Pk.PersonalInfo.SPD,
    };

    public int IV
    {
        get => Pk.GetIV(index);
        set
        {
            if (owner.IsLoading) return;
            value = Math.Clamp(value, 0, Pk.MaxIV);
            switch (index)
            {
                case 0: Pk.IV_HP = value; break;
                case 1: Pk.IV_ATK = value; break;
                case 2: Pk.IV_DEF = value; break;
                case 3: Pk.IV_SPE = value; break;
                case 4: Pk.IV_SPA = value; break;
                default: Pk.IV_SPD = value; break;
            }
            owner.Touch();
        }
    }

    public int EV
    {
        get => Pk.GetEV(index);
        set
        {
            if (owner.IsLoading) return;
            value = Math.Clamp(value, 0, Pk.MaxEV);
            switch (index)
            {
                case 0: Pk.EV_HP = value; break;
                case 1: Pk.EV_ATK = value; break;
                case 2: Pk.EV_DEF = value; break;
                case 3: Pk.EV_SPE = value; break;
                case 4: Pk.EV_SPA = value; break;
                default: Pk.EV_SPD = value; break;
            }
            owner.Touch();
        }
    }

    public int Total => index switch
    {
        0 => Pk.Stat_HPMax, 1 => Pk.Stat_ATK, 2 => Pk.Stat_DEF,
        3 => Pk.Stat_SPE, 4 => Pk.Stat_SPA, _ => Pk.Stat_SPD,
    };

    public bool IsHacked => owner.HackedStats;

    /// <summary>HaX 실수치 직접 입력용 (0~65535)</summary>
    public long TotalEdit
    {
        get => Total;
        set
        {
            if (owner.IsLoading || !owner.HackedStats) return;
            var v = (int)Math.Clamp(value, 0, ushort.MaxValue);
            if (v == Total) return;
            switch (index)
            {
                case 0:
                    // 현재 HP 가 가득 차 있었다면 같이 맞춰 줘요
                    bool full = Pk.Stat_HPCurrent >= Pk.Stat_HPMax;
                    Pk.Stat_HPMax = v;
                    if (full || Pk.Stat_HPCurrent > v) Pk.Stat_HPCurrent = v;
                    break;
                case 1: Pk.Stat_ATK = v; break;
                case 2: Pk.Stat_DEF = v; break;
                case 3: Pk.Stat_SPE = v; break;
                case 4: Pk.Stat_SPA = v; break;
                default: Pk.Stat_SPD = v; break;
            }
            owner.Touch();
        }
    }

    /// <summary>성격 보정: +1 상승, -1 하락, 0 무보정</summary>
    public int NatureMod
    {
        get
        {
            if (index == 0) return 0;
            var n = (int)Pk.StatAlignment;
            if (n >= 25) return 0;
            int up = n / 5, down = n % 5;
            if (up == down) return 0;
            int stat = index switch { 1 => 0, 2 => 1, 3 => 2, 4 => 3, _ => 4 }; // 공,방,스,특공,특방
            return stat == up ? 1 : stat == down ? -1 : 0;
        }
    }

    // 대단한 특훈 (PKHeX 내부 순서와 같은 인덱스)
    public bool HasHyperTrain => Pk is IHyperTrain;
    public bool IsHyperTrained
    {
        get => Pk is IHyperTrain t && t.IsHyperTrained(index);
        set
        {
            if (owner.IsLoading || Pk is not IHyperTrain t || t.IsHyperTrained(index) == value) return;
            t.HyperTrainInvert(index);
            owner.Touch();
        }
    }

    public bool IsUp => NatureMod > 0;
    public bool IsDown => NatureMod < 0;
    public double BaseRatio => Math.Min(1.0, Base / 200.0);

    public void Refresh() => OnPropertyChanged(string.Empty);
}

/// <summary>기술 1칸</summary>
public sealed class MoveSlotViewModel(EditorViewModel owner, int index, bool relearn) : ObservableObject
{
    private PKM Pk => owner.Entity;
    public string Label => relearn ? $"떠올리기 {index + 1}" : $"기술 {index + 1}";

    public ComboItem? Move
    {
        get
        {
            var id = relearn ? Pk.GetRelearnMove(index) : Pk.GetMove(index);
            foreach (var m in owner.MoveList)
                if (m.Value == id) return m;
            return null;
        }
        set
        {
            if (owner.IsLoading || value is null) return;
            if (relearn)
            {
                Pk.SetRelearnMove(index, (ushort)value.Value);
            }
            else
            {
                Pk.SetMove(index, (ushort)value.Value);
                Pk.HealPPIndex(index);
            }
            Refresh();
            owner.Touch();
        }
    }

    public int PPUps
    {
        get => relearn ? 0 : index switch { 0 => Pk.Move1_PPUps, 1 => Pk.Move2_PPUps, 2 => Pk.Move3_PPUps, _ => Pk.Move4_PPUps };
        set
        {
            if (owner.IsLoading || relearn) return;
            value = Math.Clamp(value, 0, 3);
            switch (index)
            {
                case 0: Pk.Move1_PPUps = value; break;
                case 1: Pk.Move2_PPUps = value; break;
                case 2: Pk.Move3_PPUps = value; break;
                default: Pk.Move4_PPUps = value; break;
            }
            Pk.HealPPIndex(index);
            Refresh();
            owner.Touch();
        }
    }

    public int PP => relearn ? 0 : Pk.GetMovePP(Pk.GetMove(index), PPUps);
    public bool ShowPP => !relearn;
    public void Refresh() => OnPropertyChanged(string.Empty);
}
