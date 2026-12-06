using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PKHeX.Core;
using PKHeX.Mobile.Services;

namespace PKHeX.Mobile.ViewModels;

/// <summary>앱의 화면(목적지)</summary>
public enum Screen { Home, Box, Editor, Bag, Dex, Trainer, Gifts, Encounters, Alm, LiveHex, Settings }

/// <summary>
/// 화면 폭에 따른 배치.
/// Compact: 폴드2 커버 화면 같은 좁은 폰 — 홈 허브에서 한 화면씩 들어갔다 나오는 방식.
/// Medium/Expanded: 태블릿·펼친 폴더블 — 왼쪽 레일 + 박스와 편집기를 한 화면에.
/// </summary>
public enum LayoutMode { Compact, Medium, Expanded }

public sealed record BlankGame(string Name, GameVersion Version, string Group);

/// <summary>레일/허브의 목적지 1개</summary>
public sealed partial class NavEntry(Screen screen, string title, string icon, string tone, Action<Screen> go) : ObservableObject
{
    [RelayCommand]
    private void Go() => go(Screen);

    public Screen Screen { get; } = screen;
    public string Title { get; } = title;
    public string Icon { get; } = icon;
    /// <summary>허브 타일 색: teal / coral / gold / violet / sky / green</summary>
    public string Tone { get; } = tone;

    [ObservableProperty] private bool _isSelected;
    [ObservableProperty] private string _detail = "";

    /// <summary>테마가 바뀌면 색(변환기) 다시 계산</summary>
    public void RefreshTone() => OnPropertyChanged(nameof(Tone));
}

public sealed partial class MainViewModel : ViewModelBase
{
    /// <summary>앱 전체에서 하나만 쓰는 상태 (안드로이드는 화면이 다시 만들어져도 그대로 유지)</summary>
    public static MainViewModel? Current { get; private set; }

    public AppSettings Settings { get; } = AppSettings.Load();
    public FileService Files { get; } = new();

    public BoxViewModel Box { get; }
    public EditorViewModel Editor { get; }
    public LiveHexViewModel Live { get; }
    public ToolsViewModel Tools { get; }
    public BagViewModel Bag { get; }
    public DexViewModel Dex { get; }
    public GiftDbViewModel Gifts { get; }
    public EncounterDbViewModel Encounters { get; }

    public ObservableCollection<NavEntry> Destinations { get; }
    /// <summary>넓은 화면 왼쪽 레일 (편집기는 박스 화면에 같이 있어서 뺌)</summary>
    public IReadOnlyList<NavEntry> RailItems { get; }
    /// <summary>좁은 화면 홈의 바로가기 타일</summary>
    public IReadOnlyList<NavEntry> HubItems { get; }

    public MainViewModel()
    {
        Current = this;
        PKHeXRuntime.SetHaX(Settings.HaX);
        Box = new BoxViewModel(this);
        Editor = new EditorViewModel(this);
        Live = new LiveHexViewModel(this);
        Tools = new ToolsViewModel(this);
        Bag = new BagViewModel(this);
        Dex = new DexViewModel(this);
        Gifts = new GiftDbViewModel(this);
        Encounters = new EncounterDbViewModel(this);
        Destinations =
        [
            new(Screen.Home, "홈", "IconHome", "teal", Navigate),
            new(Screen.Box, "박스", "IconBox", "teal", Navigate),
            new(Screen.Editor, "편집기", "IconEdit", "coral", Navigate),
            new(Screen.Bag, "가방", "IconBag", "gold", Navigate),
            new(Screen.Dex, "도감", "IconDex", "coral", Navigate),
            new(Screen.Trainer, "트레이너", "IconTrainer", "sky", Navigate),
            new(Screen.Gifts, "이상한 소포", "IconGift", "violet", Navigate),
            new(Screen.Encounters, "만남 검색", "IconSearch", "sky", Navigate),
            new(Screen.Alm, "ALM 생성", "IconSparkle", "violet", Navigate),
            new(Screen.LiveHex, "LiveHeX", "IconLive", "green", Navigate),
            new(Screen.Settings, "설정", "IconSettings", "teal", Navigate),
        ];
        RailItems = Destinations.Where(d => d.Screen != Screen.Editor).ToArray();
        HubItems = Destinations.Where(d => d.Screen is not Screen.Home).ToArray();
        ApplyTheme();
        UpdateNav();
        if (Application.Current is { } app)
            app.ActualThemeVariantChanged += (_, _) => OnThemeVariantChanged();
        _ = InitAsync();
    }

    private async Task InitAsync()
    {
        IsReady = false;
        await PKHeXRuntime.InitializeAsync();
        IsReady = true;
        Box.Refresh();
        Editor.Load(EntityBlank.GetBlank(EntityContext.Gen9));
        RefreshHome();
    }

    [ObservableProperty] private bool _isReady;

    // ───────── 세이브 ─────────
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSave), nameof(NoSave), nameof(SaveTitle), nameof(SaveGame), nameof(SaveTrainer), nameof(SaveOT), nameof(SaveTID), nameof(SaveGeneration), nameof(TopSubtitle))]
    private SaveFile? _sav;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SaveTitle), nameof(TopSubtitle))]
    private bool _isDirty;

    /// <summary>위쪽 막대 작은 글씨: 게임 · 파일 이름</summary>
    public string TopSubtitle => Sav is null ? "세이브를 열어 주세요" : $"{SaveGame} · {_sourceName}";

    private IStorageFile? _sourceFile;
    private string _sourceName = "";

    public bool HasSave => Sav is not null;
    public bool NoSave => Sav is null;
    public string SaveTitle => Sav is null ? "세이브 없음" : _sourceName;
    public string SaveGame => Sav is { } s ? PKHeXRuntime.GetVersionName(s.Version) : "PKHeX 모바일";
    public string SaveGeneration => Sav is { } s ? $"{s.Generation}세대 · {s.GetType().Name}" : "";
    public string SaveTrainer => Sav is { } s ? $"{s.OT} · ID {s.DisplayTID:000000}" : "";
    public string SaveOT => Sav?.OT ?? "";
    public string SaveTID => Sav is { } s ? s.DisplayTID.ToString(s.Generation >= 7 ? "000000" : "00000") : "";

    public void SetSave(SaveFile sav, IStorageFile? file, string name)
    {
        PKHeXRuntime.OnSaveLoaded(sav);
        _sourceFile = file;
        _sourceName = name;
        Sav = sav;
        IsDirty = false;
        Box.ShowParty = false;
        Box.Reload();
        Live.OnSaveChanged();
        Tools.OnSaveChanged();
        Bag.Reload();
        Dex.Reload();
        Gifts.OnSaveChanged();
        Encounters.OnSaveChanged();
        if (CurrentScreen == Screen.Gifts) _ = Gifts.EnsureLoadedAsync();
        Editor.Load(sav.BlankPKM);
        OnPropertyChanged(nameof(SaveTitle));
        OnPropertyChanged(nameof(TopSubtitle));
        RefreshHome();
    }

    public void MarkDirty() => IsDirty = true;
    public void OnBoxChanged(int box) => Live.OnBoxChanged(box);

    /// <summary>저장 안 한 변경이 있으면 먼저 물어봐요.</summary>
    private async Task<bool> ConfirmDiscardAsync(string action)
    {
        if (!IsDirty || Sav is null)
            return true;
        return await AskAsync("저장하지 않은 변경이 있어요", $"지금 세이브의 변경 내용은 사라져요. 그래도 {action}?", "계속", danger: true);
    }

    [RelayCommand]
    private async Task OpenSave()
    {
        IsSaveMenuOpen = false;
        if (!await ConfirmDiscardAsync("다른 파일을 열까요"))
            return;
        try
        {
            var f = await Files.OpenAsync("세이브 또는 포켓몬 파일 열기");
            if (f is null) return;
            var sav = await Task.Run(() => SaveUtil.GetSaveFile(f.Data, f.Name));
            if (sav is null)
            {
                // 세이브가 아니면 포켓몬 파일(pk*) 로 시도
                if (FileUtil.TryGetPKM(f.Data, out var pk, Path.GetExtension(f.Name), Sav))
                {
                    LoadEntity(pk);
                    return;
                }
                Toast("지원하지 않는 파일이에요.", true);
                return;
            }
            SetSave(sav, f.File, f.Name);
            Toast($"{PKHeXRuntime.GetVersionName(sav.Version)} 세이브를 열었어요.");
        }
        catch (Exception ex)
        {
            Toast("열기 실패: " + ex.Message, true);
        }
    }

    private void LoadEntity(PKM pk)
    {
        if (Sav is { } sav)
        {
            var converted = EntityConverter.ConvertToType(pk, sav.PKMType, out _);
            if (converted is not null)
            {
                sav.AdaptToSaveFile(converted);
                pk = converted;
            }
        }
        Box.ClearOrigin();
        Editor.Load(pk);
        ShowEditor();
        Toast("포켓몬 파일을 불러왔어요.");
    }

    [RelayCommand]
    private async Task SaveFile()
    {
        IsSaveMenuOpen = false;
        if (Sav is not { } sav) return;
        try
        {
            var data = sav.Write();
            if (_sourceFile is not null)
            {
                await FileService.WriteAsync(_sourceFile, data);
                IsDirty = false;
                Toast("세이브를 저장했어요.");
            }
            else
            {
                await SaveAs();
            }
        }
        catch (Exception ex)
        {
            Toast("저장 실패: " + ex.Message + " — '다른 이름으로 저장'을 써 보세요.", true);
        }
    }

    [RelayCommand]
    private async Task SaveAs()
    {
        IsSaveMenuOpen = false;
        if (Sav is not { } sav) return;
        try
        {
            var name = string.IsNullOrEmpty(sav.Metadata.FileName) ? "main" : sav.Metadata.FileName;
            var file = await Files.SaveAsAsync("세이브 내보내기", name, sav.Write());
            if (file is null) return;
            _sourceFile = file;
            _sourceName = file.Name;
            IsDirty = false;
            OnPropertyChanged(nameof(SaveTitle));
            OnPropertyChanged(nameof(TopSubtitle));
            Toast("세이브를 내보냈어요.");
        }
        catch (Exception ex)
        {
            Toast("내보내기 실패: " + ex.Message, true);
        }
    }

    [RelayCommand]
    private async Task ExportEntity()
    {
        IsSaveMenuOpen = false;
        var pk = Editor.Export();
        if (pk.Species == 0)
        {
            Toast("편집기에 포켓몬이 없어요.", true);
            return;
        }
        try
        {
            var name = PathUtil.CleanFileName(pk.FileName);
            var data = new byte[pk.SIZE_PARTY];
            pk.WriteDecryptedDataParty(data);
            if (await Files.SaveAsAsync("포켓몬 내보내기", name, data) is not null)
                Toast("포켓몬 파일로 내보냈어요.");
        }
        catch (Exception ex)
        {
            Toast("내보내기 실패: " + ex.Message, true);
        }
    }

    public IReadOnlyList<BlankGame> BlankGames { get; } =
    [
        new("레전즈 Z-A", GameVersion.ZA, "스위치"),
        new("스칼렛", GameVersion.SL, "스위치"),
        new("바이올렛", GameVersion.VL, "스위치"),
        new("레전드 아르세우스", GameVersion.PLA, "스위치"),
        new("브릴리언트 다이아몬드", GameVersion.BD, "스위치"),
        new("샤이닝 펄", GameVersion.SP, "스위치"),
        new("소드", GameVersion.SW, "스위치"),
        new("실드", GameVersion.SH, "스위치"),
        new("레츠고 피카츄", GameVersion.GP, "스위치"),
        new("레츠고 이브이", GameVersion.GE, "스위치"),
        new("울트라썬", GameVersion.US, "3DS"),
        new("울트라문", GameVersion.UM, "3DS"),
        new("썬", GameVersion.SN, "3DS"),
        new("문", GameVersion.MN, "3DS"),
        new("오메가루비", GameVersion.OR, "3DS"),
        new("알파사파이어", GameVersion.AS, "3DS"),
        new("X", GameVersion.X, "3DS"),
        new("Y", GameVersion.Y, "3DS"),
        new("파이어레드", GameVersion.FR, "GBA"),
        new("리프그린", GameVersion.LG, "GBA"),
    ];

    [RelayCommand]
    private async Task NewBlank(BlankGame game)
    {
        IsNewSaveOpen = false;
        if (!await ConfirmDiscardAsync("빈 세이브를 만들까요"))
            return;
        var sav = BlankSaveFile.Get(game.Version, "PKHeX", LanguageID.Korean);
        SetSave(sav, null, $"새 세이브 · {game.Name}");
        Toast($"{game.Name} 빈 세이브를 만들었어요.");
    }

    // ───────── 시트(아래에서 올라오는 메뉴) ─────────
    [ObservableProperty] private bool _isSaveMenuOpen;
    [ObservableProperty] private bool _isNewSaveOpen;

    [RelayCommand] private void ToggleSaveMenu() => IsSaveMenuOpen = !IsSaveMenuOpen;
    [RelayCommand] private void OpenNewSave() { IsSaveMenuOpen = false; IsNewSaveOpen = true; }
    [RelayCommand] private void CloseSheets() { IsSaveMenuOpen = false; IsNewSaveOpen = false; }

    // ───────── 고르기 창 (종류·기술·아이템 …) ─────────
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPicker))]
    private PickerViewModel? _picker;
    public bool HasPicker => Picker is not null;

    public void ShowPicker(PickerViewModel picker)
    {
        picker.Closed += () => { if (ReferenceEquals(Picker, picker)) Picker = null; };
        Picker = picker;
    }

    // ───────── 특수 문자 편집 창 ─────────
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasTrashEditor))]
    private TrashEditorViewModel? _trashEditor;
    public bool HasTrashEditor => TrashEditor is not null;

    public void ShowTrashEditor(TrashEditorViewModel vm)
    {
        vm.Closed += () => { if (ReferenceEquals(TrashEditor, vm)) TrashEditor = null; };
        TrashEditor = vm;
    }

    // ───────── 확인 창 ─────────
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasConfirm))]
    private ConfirmViewModel? _confirm;
    public bool HasConfirm => Confirm is not null;

    public Task<bool> AskAsync(string title, string message, string ok, bool danger = false)
    {
        var c = new ConfirmViewModel(title, message, ok, danger);
        c.Done += _ => { if (ReferenceEquals(Confirm, c)) Confirm = null; };
        Confirm = c;
        return c.Result;
    }

    /// <summary>뒤로 가기(안드로이드 뒤로 버튼): 열린 창 → 이전 화면 순서로 닫아요.</summary>
    public bool HandleBack()
    {
        if (Confirm is { } c) { c.CancelCommand.Execute(null); return true; }
        if (Picker is { } p) { p.CloseCommand.Execute(null); return true; }
        if (TrashEditor is { } te) { te.CloseCommand.Execute(null); return true; }
        if (IsSaveMenuOpen || IsNewSaveOpen) { CloseSheets(); return true; }
        if (Box.MoveMode) { Box.MoveMode = false; return true; }
        if (CanGoBack) { GoBack(); return true; }
        if (CurrentScreen != Screen.Home) { Navigate(Screen.Home); return true; }
        if (IsDirty && DateTime.UtcNow - _exitArmed > TimeSpan.FromSeconds(3))
        {
            _exitArmed = DateTime.UtcNow;
            Toast("저장하지 않은 변경이 있어요. 그래도 나가려면 뒤로를 한 번 더 눌러 주세요.", true);
            return true;
        }
        return false;
    }

    private DateTime _exitArmed;

    // ───────── 화면 이동 ─────────
    private readonly List<Screen> _history = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ScreenTitle), nameof(IsHome), nameof(ShowEditorPane), nameof(ShowBackButton), nameof(ShowAppIcon))]
    private Screen _currentScreen = Screen.Home;

    public bool CanGoBack => _history.Count > 0;
    public bool IsHome => CurrentScreen == Screen.Home;
    public bool ShowBackButton => IsCompact && !IsHome;
    public bool ShowAppIcon => IsCompact && IsHome;

    public string ScreenTitle => CurrentScreen switch
    {
        Screen.Home => "PKHeX 모바일",
        Screen.Box => "박스",
        Screen.Editor => "편집기",
        _ => Destinations.First(d => d.Screen == CurrentScreen).Title,
    };

    [RelayCommand]
    public void Navigate(Screen screen)
    {
        IsSaveMenuOpen = false;
        if (!IsCompact && screen == Screen.Editor)
            screen = Screen.Box; // 넓은 화면은 박스 옆에 편집기가 항상 보여요
        if (screen == CurrentScreen)
            return;
        if (IsCompact)
        {
            if (screen == Screen.Home)
                _history.Clear();
            else
                _history.Add(CurrentScreen);
            // 같은 화면이 쌓이지 않게 (박스 → 편집기 → 박스 → … 반복 방지)
            int idx = _history.IndexOf(screen);
            if (idx >= 0) _history.RemoveRange(idx, _history.Count - idx);
        }
        else
        {
            _history.Clear();
        }
        CurrentScreen = screen;
        OnPropertyChanged(nameof(CanGoBack));
    }

    [RelayCommand]
    public void GoBack()
    {
        if (_history.Count == 0)
        {
            if (CurrentScreen != Screen.Home) CurrentScreen = Screen.Home;
            return;
        }
        var prev = _history[^1];
        _history.RemoveAt(_history.Count - 1);
        CurrentScreen = prev;
        OnPropertyChanged(nameof(CanGoBack));
    }

    partial void OnCurrentScreenChanged(Screen value)
    {
        UpdateNav();
        if (value == Screen.Gifts) _ = Gifts.EnsureLoadedAsync();
        if (value == Screen.Home) RefreshHome();
        if (value == Screen.Trainer) Tools.OnSaveChanged();
        if (value == Screen.Box) Box.RefreshLegality();
    }

    private void UpdateNav()
    {
        var sel = CurrentScreen == Screen.Editor ? Screen.Box : CurrentScreen;
        foreach (var d in Destinations)
            d.IsSelected = d.Screen == sel;
    }

    /// <summary>편집기를 보여 줘요. 좁은 화면은 편집기 화면으로, 넓은 화면은 박스+편집기 화면으로.</summary>
    public void ShowEditor() => Navigate(IsCompact ? Screen.Editor : Screen.Box);

    // ───────── 화면 폭 ─────────
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCompact), nameof(IsWide), nameof(IsExpanded), nameof(ShowEditorPane), nameof(ShowBackButton), nameof(ShowAppIcon))]
    private LayoutMode _layout = LayoutMode.Compact;

    public bool IsCompact => Layout == LayoutMode.Compact;
    public bool IsWide => Layout != LayoutMode.Compact;
    public bool IsExpanded => Layout == LayoutMode.Expanded;

    /// <summary>박스 화면 옆(또는 아래)에 편집기를 같이 보여 줄지</summary>
    public bool ShowEditorPane => IsWide && CurrentScreen == Screen.Box;

    partial void OnLayoutChanged(LayoutMode value)
    {
        if (value != LayoutMode.Compact)
        {
            _history.Clear();
            OnPropertyChanged(nameof(CanGoBack));
            if (CurrentScreen == Screen.Editor)
                CurrentScreen = Screen.Box;
        }
        UpdateNav();
    }

    // ───────── 홈 화면 요약 ─────────
    [ObservableProperty] private string _boxStat = "";
    [ObservableProperty] private string _partyStat = "";
    [ObservableProperty] private string _shinyStat = "";
    [ObservableProperty] private int _boxFilled;
    [ObservableProperty] private int _boxCapacity;
    [ObservableProperty] private string _playTime = "";
    [ObservableProperty] private string _money = "";

    /// <summary>홈에 보여 줄 파티 (최대 6)</summary>
    public ObservableCollection<SlotViewModel> PartyPreview { get; } = [];
    public bool HasParty => PartyPreview.Count > 0;

    [RelayCommand]
    private void OpenPartySlot(SlotViewModel? slot)
    {
        if (slot is null || Sav is null) return;
        Box.ShowParty = true;
        Navigate(Screen.Box);
        if (slot.Index < Box.Slots.Count)
            Box.TapCommand.Execute(Box.Slots[slot.Index]);
    }

    public void RefreshHome()
    {
        var sav = Sav;
        PartyPreview.Clear();
        if (sav is not null)
        {
            try
            {
                for (int i = 0; i < sav.PartyCount && i < 6; i++)
                    PartyPreview.Add(new SlotViewModel(i) { Entity = sav.GetPartySlotAtIndex(i) });
            }
            catch (Exception) { /* 파티가 없는 세이브 */ }
        }
        OnPropertyChanged(nameof(HasParty));
        int filled = 0, cap = 0, shiny = 0;
        if (sav is { HasBox: true })
        {
            try
            {
                cap = sav.BoxCount * sav.BoxSlotCount;
                foreach (var pk in sav.BoxData)
                {
                    if (pk.Species == 0) continue;
                    filled++;
                    if (pk.IsShiny && !pk.IsEgg) shiny++;
                }
            }
            catch (Exception) { /* 일부 세이브는 박스를 통째로 못 읽음 */ }
        }
        BoxFilled = filled;
        BoxCapacity = cap;
        BoxStat = sav is null ? "세이브를 열어 주세요" : cap == 0 ? "박스 없음" : $"{filled} / {cap}마리";
        ShinyStat = shiny > 0 ? $"이로치 {shiny}마리" : "";
        PartyStat = sav is null ? "" : $"파티 {sav.PartyCount}마리";
        OnPropertyChanged(nameof(SaveOT));
        OnPropertyChanged(nameof(SaveTID));
        OnPropertyChanged(nameof(SaveTrainer));
        try { PlayTime = sav?.PlayTimeString ?? ""; } catch (Exception) { PlayTime = ""; }
        try { Money = sav is { MaxMoney: > 0 } ? $"{sav.Money:N0}원" : ""; } catch (Exception) { Money = ""; }

        foreach (var d in Destinations)
        {
            d.Detail = d.Screen switch
            {
                Screen.Box => string.IsNullOrEmpty(ShinyStat) ? BoxStat : $"{BoxStat} · {ShinyStat}",
                Screen.Editor => Editor.Title,
                Screen.Bag => sav is null ? "세이브 필요" : Bag.HasBag ? $"주머니 {Bag.Pouches.Count}개" : "가방 없음",
                Screen.Dex => sav is null ? "세이브 필요" : Dex.HasDex ? Dex.Summary : "도감 없음",
                Screen.Trainer => sav is null ? "세이브 필요" : SaveTrainer,
                Screen.Gifts => "이벤트 포켓몬 받기",
                Screen.Encounters => "얻을 수 있는 곳 찾기",
                Screen.Alm => "쇼다운 세트 · 살아있는 도감",
                Screen.LiveHex => Live.IsConnected ? "연결됨 · " + Live.Status : "스위치·3DS 실시간 편집",
                Screen.Settings => "테마 · 앱 정보",
                _ => "",
            };
        }
    }

    // ───────── 테마 ─────────
    public int ThemeMode
    {
        get => Settings.ThemeMode;
        set
        {
            if (Settings.ThemeMode == value) return;
            Settings.ThemeMode = value;
            Settings.Save();
            ApplyTheme();
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsThemeSystem));
            OnPropertyChanged(nameof(IsThemeLight));
            OnPropertyChanged(nameof(IsThemeDark));
        }
    }

    public bool IsThemeSystem { get => ThemeMode == 0; set { if (value) ThemeMode = 0; } }
    public bool IsThemeLight { get => ThemeMode == 1; set { if (value) ThemeMode = 1; } }
    public bool IsThemeDark { get => ThemeMode == 2; set { if (value) ThemeMode = 2; } }

    public void ApplyTheme()
    {
        if (Application.Current is not { } app) return;
        app.RequestedThemeVariant = Settings.ThemeMode switch
        {
            1 => ThemeVariant.Light,
            2 => ThemeVariant.Dark,
            _ => ThemeVariant.Default,
        };
    }

    private void OnThemeVariantChanged()
    {
        foreach (var d in Destinations) d.RefreshTone();
        foreach (var s in Editor.Stats) s.Refresh();
    }

    public bool ShowSlotLegality
    {
        get => Settings.ShowSlotLegality;
        set
        {
            if (Settings.ShowSlotLegality == value) return;
            Settings.ShowSlotLegality = value;
            Settings.Save();
            OnPropertyChanged();
            Box.RefreshLegality();
        }
    }

    // ───────── PKHaX 모드 ─────────
    /// <summary>PKHaX 모드 (PC판 PKHaX.exe 와 같은 제한 해제). 켤 때는 위험 안내 후 확인을 받아요.</summary>
    public bool IsHaX
    {
        get => PKHeXRuntime.HaX;
        set
        {
            if (value == PKHeXRuntime.HaX) return;
            if (value)
                _ = EnableHaXAsync();
            else
                ApplyHaX(false);
        }
    }

    private async Task EnableHaXAsync()
    {
        // 확인 전에는 스위치를 원래대로 돌려 둬요 (취소하면 그대로 꺼진 상태)
        Avalonia.Threading.Dispatcher.UIThread.Post(() => OnPropertyChanged(nameof(IsHaX)));
        var ok = await AskAsync("PKHaX 모드를 켤까요?",
            "적법성 제한을 풀어 주는 모드예요. 게임에 없는 포켓몬·기술·아이템, 직접 입력한 실수치·특성·폼, 가방 개수 한도 초과를 그대로 저장해요.\n\n"
            + "• 이렇게 만든 데이터는 게임이 멈추거나 세이브가 망가질 수 있어요.\n"
            + "• 온라인(교환·배틀·홈)에 쓰면 이용 제한을 받을 수 있어요.\n"
            + "• 꼭 세이브를 백업한 뒤 써 주세요. 적법성 표시는 계속 보여요.",
            "알고 켤게요", danger: true);
        if (ok) ApplyHaX(true);
    }

    private void ApplyHaX(bool value)
    {
        PKHeXRuntime.SetHaX(value);
        Settings.HaX = value;
        Settings.Save();
        OnPropertyChanged(nameof(IsHaX));
        if (Sav is { } sav)
        {
            PKHeXRuntime.OnSaveLoaded(sav);
            Bag.Reload();
            Encounters.OnSaveChanged();
        }
        Editor.OnHaXChanged();
        Toast(value ? "PKHaX 모드를 켰어요. 저장 전에 백업을 꼭 확인해 주세요." : "PKHaX 모드를 껐어요. 일반 제한으로 돌아왔어요.", value);
    }

    // ───────── 알림(토스트) ─────────
    [ObservableProperty] private string? _toastMessage;
    [ObservableProperty] private bool _toastIsError;
    private CancellationTokenSource? _toastCts;

    public void Toast(string message, bool error = false)
    {
        ToastMessage = message;
        ToastIsError = error;
        _toastCts?.Cancel();
        var cts = _toastCts = new CancellationTokenSource();
        _ = Task.Delay(error ? 4500 : 2600, cts.Token).ContinueWith(_ =>
        {
            if (!cts.IsCancellationRequested)
                Avalonia.Threading.Dispatcher.UIThread.Post(() => ToastMessage = null);
        }, TaskScheduler.Default);
    }

    [RelayCommand]
    private void DismissToast() => ToastMessage = null;
}

/// <summary>확인 창 (삭제·덮어쓰기 같은 되돌릴 수 없는 작업 전에)</summary>
public sealed partial class ConfirmViewModel(string title, string message, string ok, bool danger) : ObservableObject
{
    private readonly TaskCompletionSource<bool> _tcs = new();
    public string Title { get; } = title;
    public string Message { get; } = message;
    public string OkText { get; } = ok;
    public bool IsDanger { get; } = danger;
    public Task<bool> Result => _tcs.Task;
    public event Action<bool>? Done;

    [RelayCommand] private void Ok() => Finish(true);
    [RelayCommand] private void Cancel() => Finish(false);

    private void Finish(bool v)
    {
        if (_tcs.TrySetResult(v))
            Done?.Invoke(v);
    }
}
