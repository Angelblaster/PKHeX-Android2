using System;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PKHeX.Core;
using PKHeX.Core.AutoMod;
using PKHeX.Mobile.Services;

namespace PKHeX.Mobile.ViewModels;

/// <summary>ALM(Auto Legality Mod) 도구: 쇼다운 세트 가져오기, 박스 일괄 적법화, 내보내기</summary>
public sealed partial class ToolsViewModel(MainViewModel main) : ViewModelBase
{
    [ObservableProperty] private string _showdownText = "";
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private string _progress = "";

    public string AppVersion => "PKHeX 모바일 · " + (typeof(ToolsViewModel).Assembly
        .GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
        .OfType<System.Reflection.AssemblyInformationalVersionAttribute>().FirstOrDefault()?.InformationalVersion.Split('+')[0] ?? "?");
    public string AlmVersion => $"ALM {typeof(APILegality).Assembly.GetName().Version} · PKHeX.Core {typeof(SaveFile).Assembly.GetName().Version}";

    [RelayCommand]
    private async Task Paste()
    {
        var text = await main.Files.GetClipboardAsync();
        if (!string.IsNullOrWhiteSpace(text))
            ShowdownText = text;
    }

    [RelayCommand]
    private async Task Import()
    {
        if (main.Sav is not { } sav)
        {
            main.Toast("먼저 세이브를 열거나 새로 만들어 주세요.", true);
            return;
        }
        var sets = ShowdownParsing.GetShowdownSets(ShowdownText).Where(s => s.Species != 0).ToList();
        if (sets.Count == 0)
        {
            main.Toast("쇼다운 세트를 찾지 못했어요. (영어/한국어 쇼다운 형식)", true);
            return;
        }

        IsBusy = true;
        try
        {
            if (sets.Count == 1)
            {
                Progress = "생성 중…";
                var res = await Task.Run(() => sav.GetLegalFromSet(sets[0]));
                main.Box.ClearOrigin();
                main.Editor.Load(res.Created);
                main.ShowEditor();
                main.Toast(Describe(res.Status));
                return;
            }

            // 여러 마리: 현재 박스의 빈 칸부터 채움
            int box = main.Box.CurrentBox, placed = 0, failed = 0;
            int slot = 0;
            foreach (var set in sets)
            {
                while (slot < sav.BoxSlotCount && sav.GetBoxSlotAtIndex(box, slot).Species != 0)
                    slot++;
                if (slot >= sav.BoxSlotCount)
                    break;
                Progress = $"{placed + failed + 1} / {sets.Count} 생성 중…";
                var res = await Task.Run(() => sav.GetLegalFromSet(set));
                if (res.Status is LegalizationResult.Regenerated)
                {
                    sav.SetBoxSlotAtIndex(res.Created, box, slot++);
                    placed++;
                }
                else
                {
                    failed++;
                }
            }
            main.MarkDirty();
            main.Box.Refresh();
            main.Toast(failed == 0 ? $"{placed}마리를 박스에 넣었어요." : $"{placed}마리 성공, {failed}마리 실패");
        }
        catch (Exception ex)
        {
            main.Toast("가져오기 실패: " + ex.Message, true);
        }
        finally
        {
            IsBusy = false;
            Progress = "";
        }
    }

    private static string Describe(LegalizationResult r) => r switch
    {
        LegalizationResult.Regenerated => "적법한 포켓몬을 만들었어요!",
        LegalizationResult.Timeout => "시간 초과 — 일부 항목이 부적법할 수 있어요.",
        LegalizationResult.VersionMismatch => "PKHeX 와 ALM 버전이 맞지 않아요.",
        _ => "적법한 조합을 찾지 못했어요. 세트를 확인해 주세요.",
    };

    [RelayCommand]
    private async Task LegalizeBox()
    {
        if (main.Sav is not { } sav) return;
        IsBusy = true;
        Progress = "박스 적법화 중…";
        try
        {
            int box = main.Box.CurrentBox;
            var (count, fallback) = await Task.Run(() => AlmService.LegalizeBox(sav, box));
            if (count > 0) main.MarkDirty();
            main.Box.Refresh();
            main.Toast(count == 0 ? "적법화가 필요한 포켓몬이 없어요."
                : fallback == 0 ? $"{count}마리를 적법화했어요. (어버이·언어 그대로)"
                : $"{count}마리를 적법화했어요. 그중 {fallback}마리는 어버이·언어를 지킬 수 없어 기본 트레이너로 만들었어요.");
        }
        catch (MissingMethodException)
        {
            main.Toast("적법화 실패: PKHeX 와 ALM 버전이 맞지 않아요. 앱 업데이트가 필요해요.", true);
        }
        catch (Exception ex)
        {
            main.Toast("적법화 실패: " + ex.Message, true);
        }
        finally
        {
            IsBusy = false;
            Progress = "";
        }
    }

    // ───────── 살아있는 도감 ─────────
    [ObservableProperty] private bool _dexIncludeForms;
    [ObservableProperty] private bool _dexShiny;
    [ObservableProperty] private bool _dexOverwrite;

    [RelayCommand]
    private async Task LivingDex()
    {
        if (main.Sav is not { } sav)
        {
            main.Toast("먼저 세이브를 열거나 새로 만들어 주세요.", true);
            return;
        }
        if (DexOverwrite && !await main.AskAsync("박스를 덮어쓸까요?", "1번 박스부터 차례로 덮어써요. 원래 있던 포켓몬은 사라져요.", "덮어쓰기", danger: true))
            return;
        IsBusy = true;
        var max = sav.MaxSpeciesID;
        using var poll = new System.Threading.CancellationTokenSource();
        _ = Task.Run(async () =>
        {
            while (!poll.IsCancellationRequested)
            {
                var n = ModLogic.TrackingCount;
                Avalonia.Threading.Dispatcher.UIThread.Post(() => Progress = $"살아있는 도감 생성 중… {n} / {max}");
                await Task.Delay(300);
            }
        });
        try
        {
            var cfg = new LivingDexConfig { IncludeForms = DexIncludeForms, SetShiny = DexShiny, SetAlpha = false, TransferVersion = sav.Version };
            var dex = await Task.Run(() => sav.GenerateLivingDex(sav.Personal, cfg).ToList());
            poll.Cancel();

            int placed = 0, box = 0, slot = 0;
            foreach (var pk in dex)
            {
                while (box < sav.BoxCount && !DexOverwrite && sav.GetBoxSlotAtIndex(box, slot).Species != 0)
                    Advance(ref box, ref slot, sav.BoxSlotCount);
                if (box >= sav.BoxCount)
                    break;
                sav.SetBoxSlotAtIndex(pk, box, slot);
                placed++;
                Advance(ref box, ref slot, sav.BoxSlotCount);
            }
            main.MarkDirty();
            main.Box.Refresh();
            var left = dex.Count - placed;
            main.Toast(left == 0 ? $"도감 {placed}마리를 박스에 넣었어요." : $"{placed}마리를 넣었고, 박스가 모자라 {left}마리는 못 넣었어요.");
        }
        catch (Exception ex)
        {
            main.Toast("도감 생성 실패: " + ex.Message, true);
        }
        finally
        {
            poll.Cancel();
            IsBusy = false;
            Progress = "";
        }
    }

    private static void Advance(ref int box, ref int slot, int perBox)
    {
        if (++slot < perBox) return;
        slot = 0;
        box++;
    }

    // ───────── 트레이너 정보 (세이브) ─────────
    public bool HasSave => main.Sav is not null;

    public void OnSaveChanged()
    {
        OnPropertyChanged(nameof(HasSave));
        OnPropertyChanged(nameof(TrainerName));
        OnPropertyChanged(nameof(TrainerTID));
        OnPropertyChanged(nameof(TrainerSID));
        OnPropertyChanged(nameof(TrainerFemale));
        OnPropertyChanged(nameof(Money));
        OnPropertyChanged(nameof(HasMoney));
        OnPropertyChanged(nameof(PlayTime));
        OnPropertyChanged(nameof(PlayHours));
        OnPropertyChanged(nameof(PlayMinutes));
        OnPropertyChanged(nameof(PlaySeconds));
    }

    public string TrainerName
    {
        get => main.Sav?.OT ?? "";
        set { if (main.Sav is { } s && s.OT != value) { s.OT = value; main.MarkDirty(); } }
    }

    public uint TrainerTID
    {
        get => main.Sav?.DisplayTID ?? 0;
        set { if (main.Sav is { } s) { s.DisplayTID = value; main.MarkDirty(); } }
    }

    public uint TrainerSID
    {
        get => main.Sav?.DisplaySID ?? 0;
        set { if (main.Sav is { } s) { s.DisplaySID = value; main.MarkDirty(); } }
    }

    public bool TrainerFemale
    {
        get => main.Sav?.Gender == 1;
        set { if (main.Sav is { } s) { s.Gender = (byte)(value ? 1 : 0); main.MarkDirty(); } }
    }

    // 빈 세이브 등 일부 세이브는 소지금 블록이 없어 예외가 나므로 감쌈
    public bool HasMoney
    {
        get
        {
            try { return main.Sav is { } s && s.MaxMoney > 0 && s.Money >= 0; }
            catch (Exception) { return false; }
        }
    }

    public uint Money
    {
        get
        {
            try { return main.Sav?.Money ?? 0; }
            catch (Exception) { return 0; }
        }
        set
        {
            if (main.Sav is not { } s) return;
            try { s.Money = Math.Min(value, (uint)s.MaxMoney); main.MarkDirty(); }
            catch (Exception) { main.Toast("이 세이브는 소지금을 바꿀 수 없어요.", true); }
            OnPropertyChanged();
        }
    }

    public string PlayTime => main.Sav?.PlayTimeString ?? "";

    /// <summary>플레이 시간 최대 시: 1·2세대 255, 그 외 게임 표시 한도 999</summary>
    private int MaxHours => main.Sav is { Generation: <= 2 } ? 255 : 999;

    public int PlayHours
    {
        get => main.Sav?.PlayedHours ?? 0;
        set => SetPlay(s => s.PlayedHours = Math.Clamp(value, 0, MaxHours));
    }
    public int PlayMinutes
    {
        get => main.Sav?.PlayedMinutes ?? 0;
        set => SetPlay(s => s.PlayedMinutes = Math.Clamp(value, 0, 59));
    }
    public int PlaySeconds
    {
        get => main.Sav?.PlayedSeconds ?? 0;
        set => SetPlay(s => s.PlayedSeconds = Math.Clamp(value, 0, 59));
    }

    private void SetPlay(Action<SaveFile> set)
    {
        if (main.Sav is not { } s) return;
        try { set(s); main.MarkDirty(); }
        catch (Exception ex) { main.Toast("플레이 시간 변경 실패: " + ex.Message, true); }
        OnPropertyChanged(nameof(PlayHours));
        OnPropertyChanged(nameof(PlayMinutes));
        OnPropertyChanged(nameof(PlaySeconds));
        OnPropertyChanged(nameof(PlayTime));
    }

    [RelayCommand]
    private void MaxMoney()
    {
        if (main.Sav is { } s) Money = (uint)s.MaxMoney;
    }

    [RelayCommand]
    private async Task ExportBox()
    {
        var settings = new BattleTemplateExportSettings(PKHeXRuntime.Language);
        var sb = new StringBuilder();
        foreach (var pk in main.Box.CurrentEntities)
            sb.AppendLine(ShowdownParsing.GetShowdownText(pk, settings)).AppendLine();
        if (sb.Length == 0)
        {
            main.Toast("박스가 비어 있어요.");
            return;
        }
        await main.Files.SetClipboardAsync(sb.ToString().Trim());
        main.Toast("박스 전체를 쇼다운 형식으로 복사했어요.");
    }
}
