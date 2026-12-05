using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reflection;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PKHeX.Core;
using PKHeX.Mobile.Services;

namespace PKHeX.Mobile.ViewModels;

/// <summary>
/// 인게임 도감 편집 (1세대 ~ Z-A). 종마다 '봤다/잡았다'는 SaveFile 공통 API(SetSeen/SetCaught)를 쓰고,
/// 일괄 작업은 그 세대의 Zukan 이 지원하면 PKHeX 의 SeenAll/CompleteDex 등을 그대로 호출합니다.
/// (폼·성별·언어 같은 세대별 세부 항목은 Zukan 일괄 기능이 처리)
/// </summary>
public sealed partial class DexViewModel(MainViewModel main) : ViewModelBase
{
    private List<DexRowViewModel> _all = [];
    public ObservableCollection<DexRowViewModel> Rows { get; } = [];
    public LiveHexViewModel Live => main.Live;

    [ObservableProperty] private string _search = "";
    [ObservableProperty] private int _filter; // 0 전체, 1 못 봄, 2 봄(안 잡음), 3 잡음

    public bool HasDex => main.Sav is { HasPokeDex: true } && _all.Count > 0;
    public bool NoDex => !HasDex;
    public int Total => _all.Count;
    public int SeenCount => _all.Count(r => r.Seen);
    public int CaughtCount => _all.Count(r => r.Caught);
    public double SeenRatio => Total == 0 ? 0 : (double)SeenCount / Total;
    public double CaughtRatio => Total == 0 ? 0 : (double)CaughtCount / Total;
    public string Summary => main.Sav is { HasPokeDex: true } sav
        ? $"봤다 {_all.Count(r => r.Seen)} · 잡았다 {_all.Count(r => r.Caught)} / {_all.Count}"
        : "도감이 있는 세이브를 열면 편집할 수 있어요.";
    public bool SupportsShiny => GetZukan() is { } z && z.GetType().GetMethod("CompleteDex", [typeof(bool)]) is not null;

    partial void OnSearchChanged(string value) => ApplyFilter();
    partial void OnFilterChanged(int value) => ApplyFilter();

    public void Reload()
    {
        _all = [];
        if (main.Sav is { HasPokeDex: true } sav)
        {
            // 이 게임 도감에 실제로 실리는 종만: 세이브 사본에서 도감을 완성시켜 보고 잡힌 종만 남김
            // (SV·소드실드처럼 HOME 전송만 되는 종은 도감 칸이 없음)
            HashSet<ushort>? inDex = null;
            try
            {
                var probe = sav.Clone();
                var z = GetZukan(probe);
                var m = z?.GetType().GetMethod("CompleteDex", [typeof(bool)]);
                if (m is not null)
                {
                    m.Invoke(z, [false]);
                    inDex = [];
                    for (ushort sp = 1; sp <= probe.MaxSpeciesID; sp++)
                        if (probe.GetCaught(sp)) inDex.Add(sp);
                    if (inDex.Count == 0) inDex = null;
                }
            }
            catch (Exception) { inDex = null; }

            var names = GameInfo.Strings.specieslist;
            for (ushort sp = 1; sp <= sav.MaxSpeciesID; sp++)
            {
                if (!sav.Personal.IsSpeciesInGame(sp) || (inDex is not null && !inDex.Contains(sp)))
                    continue;
                _all.Add(new DexRowViewModel(this, sav, sp, sp < names.Length ? names[sp] : $"#{sp}"));
            }
        }
        ApplyFilter();
        Notify();
    }

    private void ApplyFilter()
    {
        var q = Search.Trim();
        IEnumerable<DexRowViewModel> list = _all;
        if (q.Length > 0)
            list = list.Where(r => r.Name.Contains(q, StringComparison.CurrentCultureIgnoreCase) || r.Number.Contains(q));
        list = Filter switch
        {
            1 => list.Where(r => !r.Seen),
            2 => list.Where(r => r.Seen && !r.Caught),
            3 => list.Where(r => r.Caught),
            _ => list,
        };
        Rows.Clear();
        foreach (var r in list) Rows.Add(r);
    }

    internal void Notify()
    {
        OnPropertyChanged(nameof(HasDex));
        OnPropertyChanged(nameof(NoDex));
        OnPropertyChanged(nameof(Summary));
        OnPropertyChanged(nameof(SupportsShiny));
        NotifyCounts();
    }

    private void NotifyCounts()
    {
        OnPropertyChanged(nameof(Total));
        OnPropertyChanged(nameof(SeenCount));
        OnPropertyChanged(nameof(CaughtCount));
        OnPropertyChanged(nameof(SeenRatio));
        OnPropertyChanged(nameof(CaughtRatio));
    }

    internal void Toast(string msg, bool error = false) => main.Toast(msg, error);

    internal void Changed()
    {
        main.MarkDirty();
        OnPropertyChanged(nameof(Summary));
        NotifyCounts();
    }

    private object? GetZukan() => main.Sav is { } s ? GetZukan(s) : null;

    /// <summary>세대별 도감 객체 (대부분 'Zukan', 4세대는 'Dex')</summary>
    internal static object? GetZukan(SaveFile sav)
    {
        var t = sav.GetType();
        return (t.GetProperty("Zukan") ?? t.GetProperty("Dex"))?.GetValue(sav);
    }

    internal static bool TryCall(object? target, string method, params object[] args)
    {
        var m = target?.GetType().GetMethod(method, args.Select(a => a.GetType()).ToArray());
        if (m is null) return false;
        m.Invoke(target, args);
        return true;
    }

    /// <summary>Zukan 의 일괄 메서드가 있으면 호출, 없으면 false</summary>
    private bool TryZukan(string method, params object[] args) => TryCall(GetZukan(), method, args);

    private void ForEachRow(Action<DexRowViewModel> act)
    {
        foreach (var r in _all) act(r);
    }

    private void AfterBulk(string msg)
    {
        foreach (var r in _all) r.Refresh();
        ApplyFilter();
        Changed();
        main.Toast(msg);
    }

    [RelayCommand]
    private void CompleteAll()
    {
        if (!TryZukan("CompleteDex", false))
            ForEachRow(r => r.MarkCaught());
        AfterBulk("도감을 모두 '잡았다'로 채웠어요.");
    }

    [RelayCommand]
    private void CompleteAllShiny()
    {
        if (!TryZukan("CompleteDex", true))
            ForEachRow(r => r.MarkCaught());
        AfterBulk("이로치 모습까지 포함해서 도감을 채웠어요.");
    }

    [RelayCommand]
    private void SeenAll()
    {
        if (!TryZukan("SeenAll", false))
            ForEachRow(r => r.MarkSeen());
        AfterBulk("도감을 모두 '봤다'로 채웠어요.");
    }

    [RelayCommand]
    private async System.Threading.Tasks.Task ConfirmClearAll()
    {
        if (await main.AskAsync("도감 모두 지우기", "이 세이브의 도감 기록(봤다·잡았다)을 전부 지울까요?", "지우기", danger: true))
            ClearAll();
    }

    [RelayCommand]
    private void ClearAll()
    {
        bool z1 = TryZukan("CaughtNone");
        bool z2 = TryZukan("SeenNone");
        if (!z1 || !z2)
            ForEachRow(r => r.ClearEntry());
        AfterBulk("도감을 모두 지웠어요.");
    }
}

public sealed class DexRowViewModel(DexViewModel owner, SaveFile sav, ushort species, string name) : ObservableObject
{
    public ushort Species => species;
    public string Name => name;
    public string Number => species.ToString("000");
    public Bitmap? Sprite => SpriteProvider.GetPokemon(species, 0, 0, 0, false, sav.Context);

    private object? Zukan => DexViewModel.GetZukan(sav);

    /// <summary>잡았다(도감 칸 전체: 폼·성별·언어 포함)로 채우기</summary>
    internal void MarkCaught()
    {
        var z = Zukan;
        if (DexViewModel.TryCall(z, "SetDexEntryAll", species, false))
            return;
        // 5세대 등: 이 종의 PKM 하나로 도감 등록 (PKHeX 의 SetDex 가 성별/언어까지 처리)
        var pk = sav.BlankPKM;
        pk.Species = species;
        pk.Gender = pk.GetSaneGender();
        pk.Language = sav.Language;
        pk.Version = sav.Version; // 6세대: 잡은 게임(origin)에 따라 플래그 위치가 다름
        sav.AdaptToSaveFile(pk);
        if (DexViewModel.TryCall(z, "SetDex", pk))
            return;
        sav.SetSeen(species, true);
        sav.SetCaught(species, true);
    }

    internal void MarkSeen()
    {
        var z = Zukan;
        if (DexViewModel.TryCall(z, "SetSeen", species, true)) return;
        if (DexViewModel.TryCall(z, "SetSeen", species, (byte)0, false, true)) return; // 5·6세대 (성별, 이로치)
        sav.SetSeen(species, true);
    }

    internal void ClearCaughtOnly()
    {
        if (DexViewModel.TryCall(Zukan, "SetCaught", species, false)) return;
        sav.SetCaught(species, false);
    }

    internal void ClearEntry()
    {
        var z = Zukan;
        if (DexViewModel.TryCall(z, "ClearDexEntryAll", species)) return;
        ClearCaughtOnly();
        if (DexViewModel.TryCall(z, "ClearSeen", species)) return;
        if (DexViewModel.TryCall(z, "SetSeen", species, false)) return;
        sav.SetSeen(species, false);
    }

    public bool Seen
    {
        get => sav.GetSeen(species);
        set
        {
            if (value == Seen) return;
            if (value)
            {
                MarkSeen();
                if (!sav.GetSeen(species))
                    owner.Toast("이 게임은 '봄'만 따로 켤 수 없어요. '잡음'을 써 주세요.");
            }
            else
            {
                ClearEntry();
            }
            Refresh();
            owner.Changed();
        }
    }

    public bool Caught
    {
        get => sav.GetCaught(species);
        set
        {
            if (value == Caught) return;
            if (value) MarkCaught();
            else ClearCaughtOnly();
            Refresh();
            owner.Changed();
        }
    }

    public void Refresh()
    {
        OnPropertyChanged(nameof(Seen));
        OnPropertyChanged(nameof(Caught));
    }
}
