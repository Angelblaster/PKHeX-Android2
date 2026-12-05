using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Threading;
using PKHeX.Core;
using PKHeX.Core.AutoMod;
using PKHeX.Mobile.Services;
using PKHeX.Mobile.ViewModels;

/// <summary>
/// 적법성·편집 회귀 검사. 업스트림(PKHeX / PKHeX-Plugins)을 올릴 때마다 돌려서 확인해요.
///   DEXTEST=1  게임별 살아있는 도감 적법성 + Z-A 개별 세트
///   BAGTEST=1  전 세대 가방 편집 → 세이브 반영 왕복
///   DEXEDIT=1  전 세대 도감 완성/지우기/종별 편집
///   GIFTTEST=1 게임별 이상한 소포 전체 생성 → 적법성 / '적법만 보기' 일치
///   ENCTEST=1  게임별 만남 검색 → 생성 → 적법성 / 불일치
///   BOXTEST=1  박스 편집 위치(원래 칸에 저장)·옮기기·빈 칸 넣기
/// </summary>
public static class Tests
{
    private static bool On(string name) => Environment.GetEnvironmentVariable(name) == "1";

    /// <summary>화면 없이 도는 검사. 실행했으면 true.</summary>
    public static Task<bool> RunCliTestsAsync()
    {
        if (!On("DEXTEST"))
            return Task.FromResult(false);
        DexLegality();
        return Task.FromResult(true);
    }

    /// <summary>뷰모델을 쓰는 검사 (Avalonia 디스패처 안에서). 실행했으면 true.</summary>
    public static async Task<bool> RunVmTestsAsync()
    {
        if (On("BAGTEST")) { await BagTest(); return true; }
        if (On("DEXEDIT")) { await DexEditTest(); return true; }
        if (On("GIFTTEST")) { await GiftTest(); return true; }
        if (On("ENCTEST")) { await EncTest(); return true; }
        if (On("BOXTEST")) { await BoxTest(); return true; }
        return false;
    }

    private static async Task<MainViewModel> NewVm()
    {
        var vm = new MainViewModel();
        while (!vm.IsReady) { Dispatcher.UIThread.RunJobs(); await Task.Delay(30); }
        return vm;
    }

    private static void DexLegality()
    {
        var games = (Environment.GetEnvironmentVariable("GAMES") ?? "ZA,SL,PLA,BD,SW,US,OR,B2,HG,E,C").Split(',');
        foreach (var g in games)
        {
            var ver = Enum.Parse<GameVersion>(g);
            var lang = ver is GameVersion.C or GameVersion.RD or GameVersion.BU or GameVersion.GN or GameVersion.YW ? LanguageID.English : LanguageID.Korean;
            var dsav = BlankSaveFile.Get(ver, "ANGEL", lang);
            PKHeXRuntime.OnSaveLoaded(dsav);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var dex = dsav.GenerateLivingDex(dsav.Personal, new LivingDexConfig { TransferVersion = ver }).ToList();
            var illegal = dex.Where(p => !new LegalityAnalysis(p).Valid).ToList();
            Console.WriteLine($"[{g}] LivingDex {dex.Count} generated, {dex.Count - illegal.Count} legal, {sw.Elapsed.TotalSeconds:F0}s" +
                (illegal.Count > 0 ? "  ILLEGAL: " + string.Join(", ", illegal.Take(10).Select(p => $"{(Species)p.Species}-{p.Form}")) : ""));
        }
        var zsets = new[]
        {
            "Vivillon-Pokeball\nAbility: Shield Dust\n- Bug Buzz",
            "Vivillon-Pokeball\nShiny: Yes\n- Bug Buzz",
            "Spewpa\n- Tackle",
            "Gengar @ Gengarite\nShiny: Yes\n- Shadow Ball",
            "Garchomp @ Garchompite\n- Earthquake",
        };
        var za = BlankSaveFile.Get(GameVersion.ZA, "앤젤", LanguageID.Korean);
        PKHeXRuntime.OnSaveLoaded(za);
        foreach (var t in zsets)
        {
            var set = new ShowdownSet(t);
            var res = za.GetLegalFromSet(set);
            var la = new LegalityAnalysis(res.Created);
            Console.WriteLine($"[ZA set] {t.Split('\n')[0]}{(set.Shiny ? " (shiny)" : "")}: {res.Status} legal={la.Valid} shiny={res.Created.IsShiny} form={res.Created.Form}");
        }
    }

    private static async Task BoxTest()
    {
        var vm = await NewVm();
        var s = BlankSaveFile.Get(GameVersion.SL, "ANGEL", LanguageID.Korean);
        PKHeXRuntime.OnSaveLoaded(s);
        var a = s.GetLegalFromSet(new ShowdownSet("Pikachu\n- Thunderbolt")).Created;
        var b = s.GetLegalFromSet(new ShowdownSet("Eevee\n- Tackle")).Created;
        s.SetBoxSlotAtIndex(a, 0, 0);
        s.SetBoxSlotAtIndex(b, 0, 1);
        vm.SetSave(s, null, "test");
        var box = vm.Box;
        box.TapCommand.Execute(box.Slots[0]);
        vm.Editor.Level = 77;
        box.NextBoxCommand.Execute(null); // 다른 박스로 넘겨도
        box.WriteEditorCommand.Execute(null); // 원래 칸(1번 박스 1번)에 써져야 함
        var p0 = s.GetBoxSlotAtIndex(0, 0);
        var p1box = s.GetBoxSlotAtIndex(1, 0);
        Console.WriteLine($"원래 칸 저장: 1번 박스 1번 Lv {p0.CurrentLevel} (기대 77) / 2번 박스 1번 종 {p1box.Species} (기대 0) → {(p0.CurrentLevel == 77 && p1box.Species == 0 ? "OK" : "FAIL")}");
        box.PrevBoxCommand.Execute(null);
        box.TapCommand.Execute(box.Slots[0]);
        box.ToggleMoveCommand.Execute(null);
        box.TapCommand.Execute(box.Slots[5]);
        Console.WriteLine($"옮기기: 1번 칸 {s.GetBoxSlotAtIndex(0, 0).Species} / 6번 칸 {s.GetBoxSlotAtIndex(0, 5).Species} → {(s.GetBoxSlotAtIndex(0, 0).Species == 0 && s.GetBoxSlotAtIndex(0, 5).Species == 25 ? "OK" : "FAIL")}");
        box.ClearOrigin();
        vm.Editor.Load(b);
        box.InsertEditorCommand.Execute(null);
        Console.WriteLine($"빈 칸 넣기: 1번 칸 {s.GetBoxSlotAtIndex(0, 0).Species} (기대 133) 편집 위치 '{box.OriginLabel}' → {(s.GetBoxSlotAtIndex(0, 0).Species == 133 ? "OK" : "FAIL")}");
        box.TapCommand.Execute(box.Slots[1]);
        box.StepCommand.Execute(1);
        Console.WriteLine($"다음 포켓몬: '{box.OriginLabel}' 편집기 {vm.Editor.SpeciesName}");
    }

    private static async Task DexEditTest()
    {
        var games = new[] { GameVersion.ZA, GameVersion.SL, GameVersion.BD, GameVersion.SW, GameVersion.GP, GameVersion.US, GameVersion.OR, GameVersion.X, GameVersion.B2, GameVersion.HG, GameVersion.Pt, GameVersion.E, GameVersion.FR, GameVersion.GD, GameVersion.YW };
        var dvm = await NewVm();
        foreach (var g in games)
        {
            try
            {
                var lang = g is GameVersion.YW ? LanguageID.English : LanguageID.Korean;
                var dsav = BlankSaveFile.Get(g, "ANGEL", lang);
                dvm.SetSave(dsav, null, g.ToString());
                var d = dvm.Dex;
                if (!d.HasDex) { Console.WriteLine($"[{g}] 도감 없음"); continue; }
                d.CompleteAllCommand.Execute(null);
                var full = d.Summary;
                d.ClearAllCommand.Execute(null);
                var cleared = d.Summary;
                var row = d.Rows.First(r => r.Species == 25 || r.Species == d.Rows[0].Species);
                row.Caught = true;
                Console.WriteLine($"[{g}] 완성 → {full} | 지우기 → {cleared} | {row.Name} 잡음 → seen={dsav.GetSeen(row.Species)} caught={dsav.GetCaught(row.Species)} | 이로치완성지원={d.SupportsShiny}");
            }
            catch (Exception ex) { Console.WriteLine($"[{g}] ERROR {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace?.Split('\n')[0]}"); }
        }
    }

    private static async Task EncTest()
    {
        var games = (Environment.GetEnvironmentVariable("GAMES") ?? "ZA,SL,PLA,BD,SW,GP,US,OR,B2,HG,E,C").Split(',');
        ushort[] species = [25, 133, 280, 6, 445, 150, 666, 908, 129];
        var evm = await NewVm();
        int tot = 0, tl = 0, mism = 0;
        foreach (var g in games)
        {
            var ver = Enum.Parse<GameVersion>(g);
            var lang = ver is GameVersion.C ? LanguageID.English : LanguageID.Korean;
            SaveFile esav;
            try { esav = BlankSaveFile.Get(ver, "ANGEL", lang); } catch { continue; }
            evm.SetSave(esav, null, g);
            var db = evm.Encounters;
            db.LegalOnly = false;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            int n = 0, legal = 0, mm = 0;
            foreach (var sp in species)
            {
                var item = db.SpeciesList.FirstOrDefault(x => x.Value == sp);
                if (item is null) continue;
                db.Species = item;
                await db.SearchCommand.ExecuteAsync(null);
                foreach (var r in db.Results)
                {
                    n++;
                    if (r.IsLegal) legal++;
                    if (r.IsLegal)
                    {
                        var pk = db.CreateBest(r.Encounter, true, out _);
                        if (pk is null || !new LegalityAnalysis(pk).Valid) mm++;
                    }
                }
            }
            tot += n; tl += legal; mism += mm;
            Console.WriteLine($"[{g}] 만남 {n}건 → 적법 {legal} ({(n == 0 ? 0 : legal * 100 / n)}%), 적법표시→재생성 불일치 {mm} ({sw.Elapsed.TotalSeconds:F0}s)");
        }
        Console.WriteLine($"TOTAL {tot}, legal {tl}, mismatch {mism}");
    }

    private static async Task GiftTest()
    {
        var games = (Environment.GetEnvironmentVariable("GAMES") ?? "ZA,SL,PLA,BD,SW,GP,US,SN,OR,X,B2,W,HG,Pt,D").Split(',');
        var gvm = await NewVm();
        int totalAll = 0, illegalAll = 0, failAll = 0, mismatchAll = 0;
        foreach (var g in games)
        {
            var ver = Enum.Parse<GameVersion>(g);
            SaveFile gsav;
            try { gsav = BlankSaveFile.Get(ver, "ANGEL", LanguageID.Korean); }
            catch (Exception ex) { Console.WriteLine($"[{g}] 빈 세이브 실패 {ex.Message}"); continue; }
            gvm.SetSave(gsav, null, g);
            var db = gvm.Gifts;
            await db.EnsureLoadedAsync();
            db.LegalOnly = false;
            int flaggedLegal = db.Results.Count(r => r.IsLegal), mismatch = 0, legal = 0, illegal = 0, fail = 0;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            foreach (var row in db.Results)
            {
                PKM? pk;
                try { pk = db.CreateBest(row.Gift, out _); }
                catch (Exception) { pk = null; }
                if (pk is null) { fail++; continue; }
                var la = new LegalityAnalysis(pk);
                if (row.IsLegal && !la.Valid) mismatch++;
                if (la.Valid) legal++; else illegal++;
            }
            totalAll += db.Results.Count; illegalAll += illegal; failAll += fail; mismatchAll += mismatch;
            Console.WriteLine($"[{g}] 이벤트 {db.Results.Count}개 → 적법 {legal}, 부적법 {illegal}, 변환실패 {fail} | '적법만 보기' {flaggedLegal}, 적법표시→재생성 불일치 {mismatch} ({sw.Elapsed.TotalSeconds:F0}s)");
        }
        Console.WriteLine($"TOTAL {totalAll}, illegal {illegalAll}, fail {failAll}, mismatch {mismatchAll}");
    }

    private static async Task BagTest()
    {
        var games = new[] { GameVersion.ZA, GameVersion.SL, GameVersion.PLA, GameVersion.BD, GameVersion.SW, GameVersion.GP, GameVersion.US, GameVersion.OR, GameVersion.X, GameVersion.B2, GameVersion.HG, GameVersion.Pt, GameVersion.E, GameVersion.FR, GameVersion.GD, GameVersion.YW };
        var bvm = await NewVm();
        foreach (var g in games)
        {
            try
            {
                var lang = g is GameVersion.YW ? LanguageID.English : LanguageID.Korean;
                var bsav = BlankSaveFile.Get(g, "ANGEL", lang);
                bvm.SetSave(bsav, null, g.ToString());
                var bag = bvm.Bag;
                if (!bag.HasBag) { Console.WriteLine($"[{g}] 가방 없음"); continue; }
                var p = bag.Pouches.First(x => x.Choices.Count > 0);
                var choice = p.Choices[p.Choices.Count / 2];
                p.AddRowCommand.Execute(null);
                var row = p.Rows[0];
                row.Item = choice;
                row.Count = 5;
                var p2 = bag.Pouches.LastOrDefault(x => x != p && x.Choices.Count > 0);
                p2?.GiveAllCommand.Execute(null);
                var rbag = bsav.Inventory;
                var got = rbag.Pouches.First(x => x.Type == p.Pouch.Type).Items.FirstOrDefault(i => i.Index == choice.Value);
                var rp2 = p2 is null ? null : rbag.Pouches.First(x => x.Type == p2.Pouch.Type);
                var illegal = p.Rows.Concat(p2?.Rows ?? []).Count(r => !r.IsLegal);
                Console.WriteLine($"[{g}] {p.Name}: {choice.Text} x{got?.Count} {(got?.Count == 5 ? "OK" : "FAIL")}  |  {p2?.Name} 모두 넣기: {p2?.Rows.Count}종 → 다시 읽기 {rp2?.Items.Count(i => i.Index != 0 && i.Count > 0)}종, 부적법 표시 {illegal}");
            }
            catch (Exception ex) { Console.WriteLine($"[{g}] ERROR {ex.GetType().Name}: {ex.Message}"); }
        }
    }
}
