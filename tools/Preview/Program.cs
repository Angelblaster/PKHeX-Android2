using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Styling;
using Avalonia.Threading;
using PKHeX.Core;
using PKHeX.Core.AutoMod;
using PKHeX.Mobile;
using PKHeX.Mobile.Services;
using PKHeX.Mobile.ViewModels;
using PKHeX.Mobile.Views;

// 사용법:
//   dotnet run --project tools/Preview -- shots            → 기기 크기 스크린샷 (shots/*.png)
//   ONLY=fold_box,s8u_land dotnet run ...                  → 일부만
//   DEXTEST=1 / BAGTEST=1 / DEXEDIT=1 / GIFTTEST=1 / ENCTEST=1 → 적법성·편집 회귀 검사 (Tests.cs)
var outDir = args.Length > 0 ? args[0] : "shots";
Directory.CreateDirectory(outDir);

await PKHeXRuntime.InitializeAsync();
if (await Tests.RunCliTestsAsync())
    return;

AppBuilder.Configure<App>()
    .UseSkia()
    .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
    .UseAppFonts()
    .SetupWithoutStarting();

// ───────── 데모 세이브 ─────────
var sav = BlankSaveFile.Get(GameVersion.SL, "앤젤", LanguageID.Korean);
string[] sets =
[
    "Pikachu @ Light Ball\nAbility: Lightning Rod\nTera Type: Electric\nEVs: 252 Atk / 4 SpD / 252 Spe\nJolly Nature\n- Volt Tackle\n- Surf\n- Fake Out\n- Protect",
    "Garchomp @ Choice Scarf\nAbility: Rough Skin\nShiny: Yes\nTera Type: Ground\nEVs: 252 Atk / 4 SpD / 252 Spe\nJolly Nature\n- Earthquake\n- Outrage\n- Stone Edge\n- Poison Jab",
    "Gholdengo @ Choice Specs\nAbility: Good as Gold\nTera Type: Steel\nEVs: 252 SpA / 4 SpD / 252 Spe\nModest Nature\n- Make It Rain\n- Shadow Ball\n- Nasty Plot\n- Recover",
    "Meowscarada @ Focus Sash\nAbility: Protean\nTera Type: Grass\nJolly Nature\n- Flower Trick\n- Knock Off\n- U-turn\n- Sucker Punch",
    "Dragonite @ Heavy-Duty Boots\nAbility: Multiscale\nShiny: Yes\nTera Type: Normal\nAdamant Nature\n- Dragon Dance\n- Extreme Speed\n- Earthquake\n- Roost",
    "Kingambit @ Leftovers\nAbility: Supreme Overlord\nTera Type: Dark\nAdamant Nature\n- Kowtow Cleave\n- Sucker Punch\n- Iron Head\n- Swords Dance",
    "Eevee\nAbility: Adaptability\nTera Type: Normal\n- Tackle",
    "Sprigatito\nTera Type: Grass\n- Leafage",
    "Fuecoco\nTera Type: Fire\n- Ember",
    "Quaxly\nTera Type: Water\n- Water Gun",
    "Gardevoir @ Choice Scarf\nAbility: Trace\nTera Type: Fairy\nTimid Nature\n- Moonblast\n- Psychic\n- Mystical Fire\n- Trick",
    "Iron Valiant @ Booster Energy\nAbility: Quark Drive\nTera Type: Fairy\nNaive Nature\n- Moonblast\n- Close Combat\n- Knock Off\n- Encore",
];
PKHeXRuntime.OnSaveLoaded(sav);
int slotNo = 0;
foreach (var text in sets)
{
    var res = sav.GetLegalFromSet(new ShowdownSet(text));
    sav.SetBoxSlotAtIndex(res.Created, 0, slotNo++);
}
var bad = sav.GetBoxSlotAtIndex(0, 0).Clone();
bad.IV_ATK = 31; bad.CurrentLevel = 1; bad.Move1 = (ushort)Move.Judgment;
sav.SetBoxSlotAtIndex(bad, 0, 14);
sav.SetPartySlotAtIndex(sav.GetBoxSlotAtIndex(0, 1), 0);
sav.SetPartySlotAtIndex(sav.GetBoxSlotAtIndex(0, 4), 1);

var gsav = BlankSaveFile.Get(GameVersion.GD, "앤젤", LanguageID.Korean);
PKHeXRuntime.OnSaveLoaded(gsav);
var gdex = gsav.GenerateLivingDex(gsav.Personal, new LivingDexConfig { TransferVersion = GameVersion.GD }).Take(20).ToList();
for (int i = 0; i < gdex.Count; i++) gsav.SetBoxSlotAtIndex(gdex[i], 0, i);
PKHeXRuntime.OnSaveLoaded(sav);
const string LongGoldName = "Pokemon - Gold Version (K) (Playable Original) (All Text Translated).sav";
// 실제 파일처럼 다시 읽어 봄 (버전이 GS 묶음으로 나옴). 빈 한국어 세이브라 못 읽으면 그냥 원래 것으로
var gsavFile = SaveUtil.GetSaveFile(gsav.Write(), LongGoldName) ?? gsav;
Console.WriteLine($"long-name save: {gsavFile.GetType().Name} version={gsavFile.Version}");
gsavFile.SetPartySlotAtIndex(gsavFile.GetBoxSlotAtIndex(0, 2), 0);
PKHeXRuntime.OnSaveLoaded(sav);

var only = Environment.GetEnvironmentVariable("ONLY")?.Split(',', StringSplitOptions.RemoveEmptyEntries).ToHashSet();
bool Want(string n) => only is null || only.Contains(n) || only.Any(o => o.EndsWith('*') && n.StartsWith(o[..^1]));

async Task Shot(string name, double w, double h, Action<MainViewModel>? setup = null, ThemeVariant? theme = null, SaveFile? useSav = null, bool noSave = false, string? fileName = null)
{
    if (!Want(name)) return;
    var vm = new MainViewModel();
    while (!vm.IsReady) { Dispatcher.UIThread.RunJobs(); await Task.Delay(20); }
    if (!noSave)
        vm.SetSave(useSav ?? sav, null, fileName ?? (useSav is null ? "main" : "Pokemon - Gold.sav"));
    Application.Current!.RequestedThemeVariant = theme ?? ThemeVariant.Light;
    var window = new Window { Width = w, Height = h, Content = new ShellView(), DataContext = vm };
    window.Show();
    for (int i = 0; i < 4; i++) { Dispatcher.UIThread.RunJobs(); await Task.Delay(30); }
    setup?.Invoke(vm);
    for (int i = 0; i < 16; i++) { Dispatcher.UIThread.RunJobs(); await Task.Delay(30); }
    for (int i = 0; i < 400 && (vm.Gifts.IsLoading || vm.Encounters.IsSearching || vm.Tools.IsBusy); i++) { Dispatcher.UIThread.RunJobs(); await Task.Delay(50); }
    for (int i = 0; i < 16; i++) { Dispatcher.UIThread.RunJobs(); await Task.Delay(30); }
    AvaloniaHeadlessPlatform.ForceRenderTimerTick();
    var frame = window.CaptureRenderedFrame();
    frame?.Save(Path.Combine(outDir, name + ".png"));
    Console.WriteLine($"saved {name} ({w}x{h})");
    window.Close();
}

void Pick(MainViewModel vm, int idx) => vm.Box.TapCommand.Execute(vm.Box.Slots[idx]);

var done = new System.Threading.CancellationTokenSource();
Dispatcher.UIThread.Post(async () =>
{
    try
    {
        if (await Tests.RunVmTestsAsync())
            return;
        if (Environment.GetEnvironmentVariable("UITEST") == "1")
        {
            await UiTest.RunAsync(sav);
            return;
        }
        if (Environment.GetEnvironmentVariable("PROBE") == "1")
        {
            Probe.Dump(new Button { Content = "버튼" }, "Button");
            Probe.Dump(new TextBox { Text = "글자" }, "TextBox");
            Probe.Dump(new CheckBox { Content = "체크" }, "CheckBox");
            Probe.Dump(new ToggleSwitch(), "ToggleSwitch");
            Probe.Dump(new RadioButton { Content = "라디오" }, "RadioButton");
            Probe.Dump(new ToggleButton { Content = "토글" }, "ToggleButton");
            Probe.Dump(new ListBox { ItemsSource = new[] { "a", "b" } }, "ListBox");
            Probe.Dump(new ScrollViewer { Content = new Border { Height = 900 }, Height = 100 }, "ScrollViewer");
            Probe.Dump(new ProgressBar { IsIndeterminate = true }, "ProgressBar");
            Probe.Dump(new CalendarDatePicker(), "CalendarDatePicker");
            return;
        }

        // 갤럭시 Z 폴드2 커버 화면 (접힘): 약 320 x 860 dp
        const double FW = 320, FH = 860;
        // 갤럭시 탭 S8 울트라 14.6": 1480 x 924 dp (가로) / 924 x 1480 (세로)
        const double TW = 1480, TH = 924;

        await Shot("fold_home", FW, FH);
        await Shot("fold_home_empty", FW, FH, noSave: true);
        await Shot("fold_box", FW, FH, vm => { vm.Navigate(Screen.Box); Pick(vm, 1); });
        await Shot("fold_editor", FW, FH, vm => { vm.Navigate(Screen.Box); Pick(vm, 1); vm.ShowEditor(); });
        await Shot("fold_stats", FW, FH, vm => { vm.Navigate(Screen.Box); Pick(vm, 1); vm.ShowEditor(); vm.Editor.Section = 1; });
        await Shot("fold_moves", FW, FH, vm => { vm.Navigate(Screen.Box); Pick(vm, 1); vm.ShowEditor(); vm.Editor.Section = 2; });
        await Shot("fold_origin", FW, FH, vm => { vm.Navigate(Screen.Box); Pick(vm, 1); vm.ShowEditor(); vm.Editor.Section = 3; });
        await Shot("fold_extra", FW, FH, vm => { vm.Navigate(Screen.Box); Pick(vm, 1); vm.ShowEditor(); vm.Editor.Section = 4; });
        await Shot("fold_legal", FW, FH, vm => { vm.Navigate(Screen.Box); Pick(vm, 14); vm.ShowEditor(); vm.Editor.Section = 5; });
        await Shot("fold_gen2", FW, FH, vm => { vm.Navigate(Screen.Box); Pick(vm, 3); vm.ShowEditor(); vm.Editor.Section = 1; }, useSav: gsav);
        await Shot("fold_picker", FW, FH, vm => { vm.Navigate(Screen.Box); Pick(vm, 1); vm.ShowEditor(); vm.ShowPicker(new PickerViewModel("포켓몬", vm.Editor.SpeciesList, vm.Editor.Species, -1, _ => { }) { Query = "ㅍㅋ" }); });
        await Shot("fold_bag", FW, FH, vm => { vm.Navigate(Screen.Bag); var med = vm.Bag.Pouches.First(x => x.Pouch.Type == InventoryType.Medicine); vm.Bag.Selected = med; med.GiveAllCommand.Execute(null); });
        await Shot("fold_dex", FW, FH, vm => { vm.Navigate(Screen.Dex); vm.Dex.Rows[3].Caught = true; vm.Dex.Rows[6].Seen = true; });
        await Shot("fold_trainer", FW, FH, vm => vm.Navigate(Screen.Trainer));
        await Shot("fold_gift", FW, FH, vm => vm.Navigate(Screen.Gifts));
        await Shot("fold_enc", FW, FH, vm => { vm.Navigate(Screen.Encounters); vm.Encounters.Species = vm.Encounters.SpeciesList.First(x => x.Value == 280); _ = vm.Encounters.SearchCommand.ExecuteAsync(null); });
        await Shot("fold_alm", FW, FH, vm => vm.Navigate(Screen.Alm));
        await Shot("fold_live", FW, FH, vm => vm.Navigate(Screen.LiveHex));
        await Shot("fold_settings", FW, FH, vm => vm.Navigate(Screen.Settings));
        await Shot("fold_menu", FW, FH, vm => vm.IsSaveMenuOpen = true);
        await Shot("fold_newsave", FW, FH, vm => vm.IsNewSaveOpen = true);
        await Shot("fold_confirm", FW, FH, vm => { vm.Navigate(Screen.Box); Pick(vm, 1); _ = vm.Box.DeleteSelectedCommand.ExecuteAsync(null); });
        await Shot("fold_longname", FW, FH, vm => { vm.Box.ShowParty = true; vm.Navigate(Screen.Box); Pick(vm, 0); vm.ShowEditor(); vm.Editor.Section = 1; vm.MarkDirty(); }, useSav: gsavFile, fileName: LongGoldName);
        await Shot("fold_longname_home", FW, FH, useSav: gsavFile, fileName: LongGoldName);
        await Shot("fold_gender", FW, FH, vm => { vm.Navigate(Screen.Box); Pick(vm, 3); vm.ShowEditor(); vm.Editor.Section = 0; vm.Editor.IsGenderless = true; }, useSav: gsav);
        var xsav = BlankSaveFile.Get(GameVersion.X, "Angel", LanguageID.English);
        { var px = xsav.GetLegalFromSet(new ShowdownSet("Pikachu\n- Thunderbolt")).Created; px.SetNickname("Pika\uE094\uE08E"); xsav.SetBoxSlotAtIndex(px, 0, 0); }
        var jsav = BlankSaveFile.Get(GameVersion.AS, "앤젤", LanguageID.Korean);
        { var pj = jsav.GetLegalFromSet(new ShowdownSet("Arceus\n- Judgment")).Created; pj.Language = (int)LanguageID.Japanese; pj.OriginalTrainerName = "えいが"; pj.ClearNickname(); jsav.SetBoxSlotAtIndex(pj, 0, 0); }
        await Shot("fold_jp_lang", FW, FH, vm => { vm.Navigate(Screen.Box); Pick(vm, 0); vm.ShowEditor(); vm.ShowPicker(new PickerViewModel("언어", vm.Editor.LanguageList, vm.Editor.Language, -1, _ => { })); }, useSav: jsav, fileName: "main");
        await Shot("fold_jp_ot", FW, FH, vm => { vm.Navigate(Screen.Box); Pick(vm, 0); vm.ShowEditor(); vm.Editor.Section = 0; }, useSav: jsav, fileName: "main");
        await Shot("fold_jp_trash", FW, FH, vm => { vm.Navigate(Screen.Box); Pick(vm, 0); vm.ShowEditor(); vm.Editor.OpenTrashEditorCommand.Execute("OriginalTrainer"); }, useSav: jsav, fileName: "main");
        void OpenTrash(MainViewModel vm) { vm.Navigate(Screen.Box); Pick(vm, 0); vm.ShowEditor(); vm.Editor.Section = 0; vm.Editor.OpenTrashEditorCommand.Execute("Nickname"); }
        await Shot("fold_omega", FW, FH, vm => { vm.Navigate(Screen.Box); Pick(vm, 0); vm.ShowEditor(); vm.Editor.Section = 0; }, useSav: xsav, fileName: "Pokemon X.sav");
        await Shot("fold_trash", FW, FH, OpenTrash, useSav: xsav, fileName: "Pokemon X.sav");
        await Shot("fold_trash_layer", FW, FH, vm => { OpenTrash(vm); var t = vm.TrashEditor!; t.LayerSpecies = t.SpeciesList.First(z => z.Value == 1); t.ApplyTrashCommand.Execute(null); }, useSav: xsav, fileName: "Pokemon X.sav");
        await Shot("s8u_trash", TW, TH, OpenTrash, useSav: xsav, fileName: "Pokemon X.sav");
        await Shot("fold_trash_dark", FW, FH, OpenTrash, ThemeVariant.Dark, useSav: xsav, fileName: "Pokemon X.sav");
        static void HaXOn(MainViewModel vm) { vm.IsHaX = true; vm.Confirm?.OkCommand.Execute(null); }
        await Shot("fold_hax_confirm", FW, FH, vm => { vm.Navigate(Screen.Settings); vm.IsHaX = true; });
        await Shot("fold_hax_settings", FW, FH, vm => { HaXOn(vm); vm.Navigate(Screen.Settings); vm.Toast("PKHaX 모드를 켰어요.", true); vm.ToastMessage = null; });
        await Shot("fold_hax_basics", FW, FH, vm => { HaXOn(vm); vm.Navigate(Screen.Box); Pick(vm, 1); vm.ShowEditor(); vm.Editor.Section = 0; });
        await Shot("fold_hax_stats", FW, FH, vm => { HaXOn(vm); vm.Navigate(Screen.Box); Pick(vm, 1); vm.ShowEditor(); vm.Editor.Section = 1; vm.Editor.HackedStats = true; vm.Editor.Stats.First().TotalEdit = 999; });
        await Shot("s8u_hax_editor", TW, TH, vm => { HaXOn(vm); vm.Navigate(Screen.Box); Pick(vm, 1); vm.ShowEditor(); vm.Editor.HackedStats = true; });
        { var st = PKHeX.Mobile.Services.AppSettings.Load(); st.HaX = false; st.Save(); PKHeX.Mobile.Services.PKHeXRuntime.SetHaX(false); }
        await Shot("fold_box_dark", FW, FH, vm => { vm.Navigate(Screen.Box); Pick(vm, 4); }, ThemeVariant.Dark);
        await Shot("fold_editor_dark", FW, FH, vm => { vm.Navigate(Screen.Box); Pick(vm, 1); vm.ShowEditor(); }, ThemeVariant.Dark);
        await Shot("fold_home_dark", FW, FH, theme: ThemeVariant.Dark);

        await Shot("s8u_land", TW, TH, vm => { vm.Navigate(Screen.Box); Pick(vm, 1); });
        await Shot("s8u_land_dark", TW, TH, vm => { vm.Navigate(Screen.Box); Pick(vm, 4); }, ThemeVariant.Dark);
        await Shot("s8u_port", TH, TW, vm => { vm.Navigate(Screen.Box); Pick(vm, 2); });
        await Shot("s8u_home", TW, TH);
        await Shot("s8u_home_port", TH, TW, theme: ThemeVariant.Dark);
        await Shot("s8u_bag", TW, TH, vm => { vm.Navigate(Screen.Bag); var med = vm.Bag.Pouches.First(x => x.Pouch.Type == InventoryType.Medicine); vm.Bag.Selected = med; med.GiveAllCommand.Execute(null); });
        await Shot("s8u_dex", TW, TH, vm => { vm.Navigate(Screen.Dex); vm.Dex.SeenAllCommand.Execute(null); vm.Dex.Rows[0].Caught = true; });
        await Shot("s8u_gift", TW, TH, vm => vm.Navigate(Screen.Gifts));
        await Shot("s8u_enc", TW, TH, vm => { vm.Navigate(Screen.Encounters); vm.Encounters.Species = vm.Encounters.SpeciesList.First(x => x.Value == 280); _ = vm.Encounters.SearchCommand.ExecuteAsync(null); });
        await Shot("s8u_alm", TW, TH, vm => vm.Navigate(Screen.Alm));
        await Shot("s8u_live", TW, TH, vm => vm.Navigate(Screen.LiveHex));
        await Shot("s8u_trainer", TW, TH, vm => vm.Navigate(Screen.Trainer));
        await Shot("s8u_settings", TW, TH, vm => vm.Navigate(Screen.Settings), ThemeVariant.Dark);
        await Shot("s8u_gen2", TW, TH, vm => { vm.Navigate(Screen.Box); Pick(vm, 3); }, useSav: gsav);
        await Shot("s8u_picker", TW, TH, vm => { vm.Navigate(Screen.Box); Pick(vm, 1); vm.ShowPicker(new PickerViewModel("기술 1", vm.Editor.MoveList, null, -1, _ => { }) { Query = "ㅅㄷ" }); });
        await Shot("s8u_menu", TW, TH, vm => vm.IsSaveMenuOpen = true);
        // 폴드2 펼침 (안쪽 화면, 대략 884 x 768 dp)
        await Shot("unfold_box", 884, 768, vm => { vm.Navigate(Screen.Box); Pick(vm, 1); });
        Console.WriteLine("done");
    }
    catch (Exception ex) { Console.WriteLine(ex); }
    finally { done.Cancel(); }
});
Dispatcher.UIThread.MainLoop(done.Token);
