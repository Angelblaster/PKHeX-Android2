using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PKHeX.Core;
using PKHeX.Mobile.Services;

namespace PKHeX.Mobile.ViewModels;

/// <summary>
/// 가방(인벤토리) 편집 — 1세대 ~ Z-A 공통. PKHeX.Core 의 PlayerBag 을 그대로 쓰고,
/// 저장 규칙은 PC판 SAV_Inventory 와 동일하게 적용합니다. (주머니에 들어갈 수 있는 아이템만, 개수는 IsQuantitySane 으로 보정)
/// 바꿀 때마다 세이브에 바로 반영(CopyTo)합니다.
/// </summary>
public sealed partial class BagViewModel(MainViewModel main) : ViewModelBase
{
    private PlayerBag? _bag;
    private string[] _itemNames = [];
    private bool _hasNew;
    private EntityContext _context;
    private bool _fixedTable; // SV/Z-A: 아이템마다 고정 칸 → 개수 0 은 목록에서 숨김

    public ObservableCollection<PouchViewModel> Pouches { get; } = [];
    public LiveHexViewModel Live => main.Live;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPouch))]
    private PouchViewModel? _selected;

    public bool HasBag => Pouches.Count > 0;
    public bool HasPouch => Selected is not null;
    internal PlayerBag? Bag => _bag;
    internal string ItemName(int id) => id >= 0 && id < _itemNames.Length ? _itemNames[id] : $"(#{id})";

    public string Summary => _bag is null ? "세이브를 열면 가방을 편집할 수 있어요." : $"{Pouches.Count}개 주머니 · 아이템 {Pouches.Sum(p => p.Rows.Count)}종";

    partial void OnSelectedChanged(PouchViewModel? oldValue, PouchViewModel? newValue)
    {
        if (oldValue is not null) oldValue.IsSelected = false;
        if (newValue is not null) newValue.IsSelected = true;
    }

    public void Reload()
    {
        Pouches.Clear();
        Selected = null;
        _bag = null;
        if (main.Sav is not { } sav)
        {
            Notify();
            return;
        }
        PlayerBag bag;
        try { bag = sav.Inventory; }
        catch (Exception) { Notify(); return; }
        if (bag.Pouches.Count == 0)
        {
            Notify();
            return;
        }

        _bag = bag;
        _itemNames = [.. GameInfo.Strings.GetItemStrings(sav.Context, sav.Version)];
        for (int i = 0; i < _itemNames.Length; i++)
        {
            if (string.IsNullOrEmpty(_itemNames[i]))
                _itemNames[i] = $"(아이템 #{i:000})";
        }
        var item0 = bag.Pouches[0].Items.Length > 0 ? bag.Pouches[0].Items[0] : null;
        _hasNew = item0 is IItemNewFlag;
        _fixedTable = sav is SAV9SV or SAV9ZA;
        _context = sav.Context;

        foreach (var pouch in bag.Pouches)
        {
            // PC판과 같은 정리: 주머니에 들어갈 수 없는 아이템 / 범위를 넘는 ID 제거
            pouch.Sanitize(_itemNames.Length - 1, HaX);
            Pouches.Add(new PouchViewModel(this, pouch, _fixedTable));
        }
        Selected = Pouches.FirstOrDefault();
        Notify();
    }

    private void Notify()
    {
        OnPropertyChanged(nameof(HasBag));
        OnPropertyChanged(nameof(Summary));
    }

    /// <summary>화면의 행 → 주머니 데이터 → 세이브. (PC판 SetBag + Bag.CopyTo)</summary>
    internal void Commit(PouchViewModel pvm)
    {
        if (_bag is null || main.Sav is not { } sav)
            return;
        var pouch = pvm.Pouch;
        var items = pouch.Items;
        // 고정 표(2세대 기술머신 등)는 '번호 0 빈칸'을 무시하고 칸 위치로 저장되므로,
        // 지운 아이템은 번호를 남긴 채 개수 0 으로 써야 실제로 지워져요.
        var previous = _fixedTable ? items.Where(i => i.Index != 0).Select(i => i.Index).ToList() : null;
        var written = new HashSet<int>();
        int ctr = 0;
        foreach (var row in pvm.Rows)
        {
            if (ctr >= items.Length)
                break;
            int id = row.ItemId;
            if (id <= 0)
                continue;
            int count = row.Count;
            if (!_bag.IsQuantitySane(pouch.Type, id, ref count, _hasNew, HaX))
                continue;
            if (count != row.Count)
                row.SetCountSilently(count);
            // 원래 있던 아이템이면 플래그(NEW/즐겨찾기 등)를 유지
            var item = row.Original is { } orig && orig.Index == id ? orig with { Count = count } : pouch.GetEmpty(id, count);
            items[ctr++] = item;
            written.Add(id);
        }
        if (previous is not null)
        {
            foreach (var id in previous)
            {
                if (ctr >= items.Length) break;
                if (written.Add(id))
                    items[ctr++] = pouch.GetEmpty(id, 0);
            }
        }
        for (int i = ctr; i < items.Length; i++)
            items[i] = pouch.GetEmpty();

        // 2세대 기술머신 주머니: PKHeX 는 개수 0 인 칸을 건너뛰고 쓰기 때문에, 저장 전에 그 영역을 0 으로 비워 둬요.
        if (sav is SAV2 sav2 && pouch.Type == InventoryType.TMHMs)
        {
            var ofs = new SAV2Offsets(sav2).PouchTMHM;
            var len = _bag.Info.GetItems(InventoryType.TMHMs).Length;
            if (ofs >= 0)
                sav2.Data.Slice(ofs, len).Clear();
        }

        _bag.CopyTo(sav);
        main.MarkDirty();
        OnPropertyChanged(nameof(Summary));
    }

    internal bool IsLegal(InventoryType type, int id, int count) => _bag is null || id <= 0 || _bag.IsLegal(type, id, count);
    internal int MaxCount(InventoryType type, int id) => _bag is null ? 999 : HaX ? _bag.MaxQuantityHaX : _bag.GetMaxCount(type, id);
    /// <summary>PKHaX 모드: 모든 아이템을 아무 주머니에나, 개수 한도(65535, 1~2세대 255)까지</summary>
    internal static bool HaX => PKHeXRuntime.HaX;
    internal int ItemCount => _itemNames.Length;
    /// <summary>개수 칸 최대값 (일반 999, HaX 는 저장 가능한 최대)</summary>
    public int CountLimit => HaX && _bag is not null ? _bag.MaxQuantityHaX : 999;
    internal bool FixedTable => _fixedTable;

    /// <summary>아이템 그림 (세대별 번호 변환은 SpriteProvider 가 처리)</summary>
    internal Bitmap? ItemSprite(int id) => SpriteProvider.GetItem(id, _context);
    internal void Toast(string msg, bool error = false) => main.Toast(msg, error);
}

public sealed partial class PouchViewModel : ObservableObject
{
    private readonly BagViewModel _owner;
    public InventoryPouch Pouch { get; }
    public ObservableCollection<BagRowViewModel> Rows { get; } = [];
    public IReadOnlyList<ComboItem> Choices { get; }

    [ObservableProperty] private bool _isSelected;

    public PouchViewModel(BagViewModel owner, InventoryPouch pouch, bool fixedTable)
    {
        _owner = owner;
        Pouch = pouch;
        // PKHaX 모드: 이 게임의 모든 아이템 이름을 어느 주머니에서나 고를 수 있게 (PC판 HaX 와 같음)
        IEnumerable<int> valid = BagViewModel.HaX
            ? Enumerable.Range(1, Math.Max(0, owner.ItemCount - 1))
            : pouch.GetAllItems().ToArray().Select(i => (int)i);
        Choices = valid.Where(id => id != 0)
            .Select(id => new ComboItem(owner.ItemName(id), id))
            .OrderBy(c => c.Text, StringComparer.CurrentCulture)
            .ToArray();
        foreach (var it in pouch.Items)
        {
            if (it.Index == 0 || (fixedTable && it.Count == 0))
                continue;
            Rows.Add(new BagRowViewModel(this, it));
        }
    }

    public string Name => Pouch.Type switch
    {
        InventoryType.Items => "도구",
        InventoryType.KeyItems => "중요한 물건",
        InventoryType.TMHMs => "기술머신",
        InventoryType.Medicine => "회복",
        InventoryType.Berries => "나무열매",
        InventoryType.Balls => "볼",
        InventoryType.BattleItems => "배틀",
        InventoryType.MailItems => "메일",
        InventoryType.PCItems => "PC 보관함",
        InventoryType.FreeSpace => "프리 스페이스",
        InventoryType.ZCrystals => "Z크리스탈",
        InventoryType.Candy => "사탕",
        InventoryType.Treasure => "보물",
        InventoryType.Ingredients => "재료",
        InventoryType.MegaStones => "메가스톤",
        _ => Pouch.Type.ToString(),
    };

    public string Header => $"{Name} {Rows.Count}";
    public int Capacity => Pouch.Items.Length;
    public int CountLimit => _owner.CountLimit;
    public string CapacityText => _owner.FixedTable ? $"{Rows.Count}종" : $"{Rows.Count} / {Capacity}칸";
    internal BagViewModel Owner => _owner;

    internal void Changed()
    {
        _owner.Commit(this);
        OnPropertyChanged(nameof(Header));
        OnPropertyChanged(nameof(CapacityText));
    }

    [RelayCommand]
    private void Select() => _owner.Selected = this;

    [RelayCommand]
    private void AddRow()
    {
        if (!_owner.FixedTable && Rows.Count(r => r.ItemId > 0) >= Capacity)
        {
            _owner.Toast("이 주머니는 가득 찼어요.", true);
            return;
        }
        Rows.Insert(0, new BagRowViewModel(this, null));
        OnPropertyChanged(nameof(Header));
    }

    internal void Remove(BagRowViewModel row)
    {
        Rows.Remove(row);
        Changed();
    }

    // ───────── 모두 넣기 개수 (1~999, 0 = 게임별 최대) ─────────
    private int _giveCount;
    /// <summary>모두 넣기·개수 맞추기에 쓸 개수. 0 이면 아이템마다 이 게임의 최대치.</summary>
    public int GiveCount
    {
        get => _giveCount;
        set
        {
            value = Math.Clamp(value, 0, _owner.CountLimit);
            if (SetProperty(ref _giveCount, value))
                OnPropertyChanged(nameof(GiveCountHint));
        }
    }

    /// <summary>이 주머니(이 게임)에서 한 칸에 넣을 수 있는 최대 개수(아이템마다 다르면 가장 큰 값).</summary>
    public int PouchMax
    {
        get
        {
            if (_owner.Bag is not { } bag) return 999;
            if (BagViewModel.HaX) return bag.MaxQuantityHaX;
            int max = 1;
            foreach (var id in Pouch.GetAllItems())
                if (id != 0) max = Math.Max(max, bag.GetMaxCount(Pouch.Type, id));
            return Math.Min(max, 999);
        }
    }

    public string GiveCountHint => GiveCount <= 0
        ? $"개수 비움 = 최대 ({PouchMax}개까지)"
        : GiveCount > PouchMax ? $"이 게임은 최대 {PouchMax}개라 {PouchMax}개로 맞춰요" : $"{GiveCount}개씩";

    [RelayCommand] private void SetGiveCountMax() => GiveCount = 0;

    /// <summary>아이템별 실제 개수: 지정 개수와 이 게임 최대치 중 작은 값 (중요한 물건 등 1개 한정도 자동 반영).</summary>
    private int CountFor(PlayerBag bag, ushort id)
    {
        var max = Math.Max(1, _owner.MaxCount(Pouch.Type, id));
        return GiveCount <= 0 ? max : Math.Min(GiveCount, max);
    }

    /// <summary>
    /// 이 게임에서 정상적으로 얻을 수 있는 아이템만 모두 넣기.
    /// (PC판 '모두 주기'는 얻을 수 없는 아이템도 넣으므로, IItemStorage.IsLegal 로 한 번 더 거름)
    /// </summary>
    [RelayCommand]
    private void GiveAll()
    {
        if (_owner.Bag is not { } bag) return;
        _owner.Commit(this);
        var legal = new List<ushort>();
        foreach (var id in Pouch.GetAllItems())
        {
            if (id != 0 && bag.IsLegal(Pouch.Type, id, Math.Min(CountFor(bag, id), bag.GetMaxCount(Pouch.Type, id))))
                legal.Add(id);
        }
        foreach (var it in Pouch.Items)
            it.Clear();
        int given = 0;
        foreach (var id in legal)
            if (Pouch.GiveItem(bag, id, CountFor(bag, id)) >= 0) given++;
        Rebuild();
        Changed();
        _owner.Toast($"{Name} 주머니에 얻을 수 있는 아이템 {given}종을 {(GiveCount <= 0 ? "최대 개수로" : $"{GiveCount}개씩(최대치 이내)")} 넣었어요.");
    }

    /// <summary>지금 주머니에 있는 아이템들의 개수만 한꺼번에 바꾸기.</summary>
    [RelayCommand]
    private void SetAllCounts()
    {
        if (_owner.Bag is not { } bag || Rows.Count == 0) return;
        foreach (var r in Rows)
            if (r.ItemId > 0) r.Count = CountFor(bag, (ushort)r.ItemId);
        Changed();
        _owner.Toast($"{Name} 주머니 아이템 {Rows.Count}종의 개수를 {(GiveCount <= 0 ? "최대로" : $"{GiveCount}개로(최대치 이내)")} 맞췄어요.");
    }

    [RelayCommand]
    private void SortByName()
    {
        var sorted = Rows.Where(r => r.ItemId > 0).OrderBy(r => r.Name, StringComparer.CurrentCulture).ToList();
        Rows.Clear();
        foreach (var r in sorted) Rows.Add(r);
        Changed();
    }

    private DateTime _clearArmed;

    /// <summary>
    /// 이 주머니 모두 삭제. 중요한 물건은 스토리 진행(자전거·비전머신 대용 아이템 등)에 필요할 수 있어서
    /// 3초 안에 한 번 더 눌러야 지워요.
    /// </summary>
    [RelayCommand]
    private void Clear()
    {
        if (Rows.Count == 0) { _owner.Toast($"{Name} 주머니는 이미 비어 있어요."); return; }
        if (Pouch.Type is InventoryType.KeyItems && DateTime.UtcNow - _clearArmed > TimeSpan.FromSeconds(3))
        {
            _clearArmed = DateTime.UtcNow;
            _owner.Toast("중요한 물건은 게임 진행에 필요할 수 있어요. 정말 비우려면 3초 안에 한 번 더 눌러 주세요.", true);
            return;
        }
        _clearArmed = default;
        var n = Rows.Count;
        Rows.Clear();
        Changed();
        _owner.Toast($"{Name} 주머니 아이템 {n}종을 모두 삭제했어요.");
    }

    private void Rebuild()
    {
        Rows.Clear();
        foreach (var it in Pouch.Items)
        {
            if (it.Index == 0 || (_owner.FixedTable && it.Count == 0))
                continue;
            Rows.Add(new BagRowViewModel(this, it));
        }
    }
}

public sealed partial class BagRowViewModel : ObservableObject
{
    private readonly PouchViewModel _pouch;
    private bool _silent;

    public BagRowViewModel(PouchViewModel pouch, InventoryItem? original)
    {
        _pouch = pouch;
        Original = original;
        _itemId = original?.Index ?? 0;
        _count = original?.Count ?? 1;
    }

    public InventoryItem? Original { get; }
    public IReadOnlyList<ComboItem> Choices => _pouch.Choices;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Item), nameof(Sprite), nameof(Name), nameof(IsLegal), nameof(MaxCount))]
    private int _itemId;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLegal))]
    private int _count;

    public string Name => _pouch.Owner.ItemName(ItemId);
    public Bitmap? Sprite => _pouch.Owner.ItemSprite(ItemId);
    public int MaxCount => _pouch.Owner.MaxCount(_pouch.Pouch.Type, ItemId);
    public bool IsLegal => _pouch.Owner.IsLegal(_pouch.Pouch.Type, ItemId, Count);

    public ComboItem? Item
    {
        get => Choices.FirstOrDefault(c => c.Value == ItemId);
        set
        {
            if (value is null || value.Value == ItemId) return;
            ItemId = value.Value;
            if (Count <= 0) Count = 1;
            else _pouch.Changed();
        }
    }

    partial void OnCountChanged(int value)
    {
        if (!_silent && ItemId > 0)
            _pouch.Changed();
    }

    internal void SetCountSilently(int value)
    {
        _silent = true;
        Count = value;
        _silent = false;
    }

    [RelayCommand]
    private void Max() => Count = MaxCount;

    [RelayCommand]
    private void Remove() => _pouch.Remove(this);
}
