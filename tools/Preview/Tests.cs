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
///   HAXTEST=1  PKHaX 모드: 확인 창(취소/켜기), 전체 목록, 특성·폼 자유 입력, 실수치 직접 입력 → 파티 저장 유지, 가방 한도
///   ALMTRTEST=1 적법화할 때 어버이·언어 유지 (다른 버전 만남, 3세대 일본판 데오키시스, 박스 적법화)
///   TRASHTEST=1 특수 문자 · 숨은 바이트 편집 창
///   GENDERTEST=1 불가능한 성별 고르기·종 바꾸기·PID/이로치 다시 뽑기가 멈추지 않는지 (예전엔 무한 반복 → 앱 멈춤)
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
        if (On("GENDERTEST")) { await GenderTest(); return true; }
        if (On("HAXTEST")) { await HaXTest(); return true; }
        if (On("ALMTRTEST")) { await AlmTrainerTest(); return true; }
        if (On("TRASHTEST")) { await TrashTest(); return true; }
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

    private static async Task GenderTest()
    {
        var vm = await NewVm();
        int fail = 0;
        // 한 가지씩, 10초 안에 안 끝나면 '멈춤'
        bool Run(string name, Func<bool> act, Func<string> detail)
        {
            bool ok = false, done;
            var t = Task.Run(() => { ok = act(); });
            done = t.Wait(TimeSpan.FromSeconds(10));
            var pass = done && ok;
            if (!pass) fail++;
            Console.WriteLine($"{(pass ? "OK  " : "FAIL")} {name}{(done ? "" : " — 멈춤(10초 초과)")} — {detail()}");
            if (!done) { Console.WriteLine("멈춤이 있어서 여기서 끝내요."); Environment.Exit(1); }
            return pass;
        }
        PKM Make(SaveFile s, string set) => s.GetLegalFromSet(new ShowdownSet(set)).Created;

        // 2세대 (금): 메가니움 = 수컷 87.5% (공격 개체값으로 성별)
        var gd = BlankSaveFile.Get(GameVersion.GD, "ANGEL", LanguageID.Korean);
        vm.SetSave(gd, null, "gold");
        var ed = vm.Editor;
        var mega = Make(gd, "Meganium\n- Tackle");
        ed.Load(mega);
        var before = ed.Entity.Gender;
        Run("2세대 메가니움 → 성별 없음 (거부)", () => { ed.IsGenderless = true; return ed.Entity.Gender == before; }, () => $"gender={ed.Entity.Gender}, 알림='{vm.ToastMessage}'");
        Run("2세대 메가니움 → 암컷", () => { ed.IsFemale = true; return ed.Entity.Gender == 1; }, () => $"gender={ed.Entity.Gender}, 공격DV={ed.Entity.IV_ATK}");
        Run("2세대 메가니움 → 수컷", () => { ed.IsMale = true; return ed.Entity.Gender == 0; }, () => $"gender={ed.Entity.Gender}, 공격DV={ed.Entity.IV_ATK}");
        Run("2세대 성별 비율 안내", () => ed.GenderHint.Contains("12.5"), () => ed.GenderHint);

        // 2세대 이로치 켜기/끄기 (예전엔 이로치 상태에서 다시 누르면 PID 다시 뽑기가 끝없이 반복 → 멈춤)
        ed.Load(Make(gd, "Sentret\n- Tackle"));
        for (int i = 0; i < 4; i++)
        {
            var g0 = ed.Entity.Gender; var want = !ed.Entity.IsShiny;
            Run($"2세대 꼬리선 이로치 {(want ? "켜기" : "끄기")} #{i + 1}", () => { ed.ToggleShinyCommand.Execute(null); return ed.Entity.IsShiny == want && ed.Entity.Gender == g0; },
                () => $"shiny={ed.Entity.IsShiny}, gender {g0}→{ed.Entity.Gender}, DV {ed.Entity.IV_ATK}/{ed.Entity.IV_DEF}/{ed.Entity.IV_SPE}/{ed.Entity.IV_SPA}");
        }
        ed.Load(Make(gd, "Sentret\n- Tackle")); ed.IsFemale = true;
        Run("2세대 꼬리선 암컷 → 이로치 (암컷 유지)", () => { ed.ToggleShinyCommand.Execute(null); return ed.Entity.IsShiny && ed.Entity.Gender == 1; }, () => $"shiny={ed.Entity.IsShiny}, gender={ed.Entity.Gender}");
        ed.Load(Make(gd, "Meganium\n- Tackle")); ed.IsFemale = true;
        Run("2세대 메가니움 암컷 → 이로치 (불가, 거부)", () => { ed.ToggleShinyCommand.Execute(null); return !ed.Entity.IsShiny && ed.Entity.Gender == 1; }, () => $"shiny={ed.Entity.IsShiny}, 알림='{vm.ToastMessage}'");
        Run("2세대 PID 다시 뽑기 (아무 일 없음)", () => { ed.RandomizePIDCommand.Execute(null); return true; }, () => "");

        // 4세대 (하트골드): PID 로 성별 + 성별을 따로 저장
        var hg = BlankSaveFile.Get(GameVersion.HG, "ANGEL", LanguageID.Korean);
        vm.SetSave(hg, null, "hg");
        ed.Load(Make(hg, "Pikachu\n- Thunder Shock"));
        Run("4세대 피카츄 → 성별 없음 (거부)", () => { var g = ed.Entity.Gender; ed.IsGenderless = true; return ed.Entity.Gender == g; }, () => $"gender={ed.Entity.Gender}");
        Run("4세대 피카츄 → 반대 성별", () => { var target = (byte)(ed.Entity.Gender ^ 1); if (target == 0) ed.IsMale = true; else ed.IsFemale = true; return ed.Entity.Gender == target; }, () => $"gender={ed.Entity.Gender}");
        ed.Load(Make(hg, "Magnemite\n- Tackle"));
        Run("4세대 코일(성별 없음) → 피카츄로 종 바꾸기", () => { ed.Species = ed.SpeciesList.First(x => x.Value == 25); return ed.Entity.Species == 25 && ed.Entity.Gender is 0 or 1; }, () => $"species={ed.Entity.Species}, gender={ed.Entity.Gender}");
        ed.Load(Make(hg, "Pikachu\n- Thunder Shock"));
        Run("4세대 피카츄 → 럭키(암컷만)로 종 바꾸기", () => { ed.Species = ed.SpeciesList.First(x => x.Value == 113); return ed.Entity.Gender == 1; }, () => $"gender={ed.Entity.Gender}");

        // 5세대 (블랙2): 성별이 깨진(불가능한) 파일 → PID·이로치 다시 뽑기
        var b2 = BlankSaveFile.Get(GameVersion.B2, "ANGEL", LanguageID.Korean);
        vm.SetSave(b2, null, "b2");
        var broken = Make(b2, "Eevee\n- Tackle");
        broken.Gender = 2; // 이브이인데 '성별 없음' (부적법 파일 흉내)
        ed.Load(broken);
        Run("5세대 깨진 성별 → PID 다시 뽑기", () => { ed.RandomizePIDCommand.Execute(null); return ed.Entity.Gender is 0 or 1; }, () => $"gender={ed.Entity.Gender}");
        var broken2 = Make(b2, "Eevee\n- Tackle");
        broken2.Gender = 2;
        ed.Load(broken2);
        Run("5세대 깨진 성별 → 이로치 켜기", () => { ed.ToggleShinyCommand.Execute(null); return ed.Entity.IsShiny; }, () => $"shiny={ed.Entity.IsShiny}, gender={ed.Entity.Gender}");

        // 9세대 (스칼렛): 성별이 그냥 값 → 예전엔 '성별 없음'이 그대로 들어가 부적법
        var sl = BlankSaveFile.Get(GameVersion.SL, "ANGEL", LanguageID.Korean);
        vm.SetSave(sl, null, "sl");
        ed.Load(Make(sl, "Garchomp\n- Earthquake"));
        Run("9세대 한카리아스 → 성별 없음 (거부)", () => { var g = ed.Entity.Gender; ed.IsGenderless = true; return ed.Entity.Gender == g; }, () => $"gender={ed.Entity.Gender}");
        ed.Load(Make(sl, "Magnemite\n- Tackle"));
        Run("9세대 코일 → 수컷 (거부)", () => { ed.IsMale = true; return ed.Entity.Gender == 2; }, () => $"gender={ed.Entity.Gender}, 알림='{vm.ToastMessage}'");
        Run("9세대 코일 안내", () => ed.GenderHint == "성별이 없는 포켓몬" && !ed.CanBeMale && ed.CanBeGenderless, () => ed.GenderHint);

        Console.WriteLine(fail == 0 ? "GENDERTEST 모두 통과" : $"GENDERTEST 실패 {fail}개");
    }

    private static async Task AlmTrainerTest()
    {
        var vm = await NewVm();
        int fail = 0;
        void Check(string name, bool ok, string detail = "")
        {
            if (!ok) fail++;
            Console.WriteLine($"{(ok ? "OK  " : "FAIL")} {name}{(detail.Length > 0 ? " — " + detail : "")}");
        }
        static string Desc(PKM r) => $"OT={r.OriginalTrainerName} 성별={r.OriginalTrainerGender} ID32={r.ID32} 언어={(LanguageID)r.Language} 버전={r.Version} 적법={new LegalityAnalysis(r).Valid}";

        // 망가뜨린 포켓몬: 다른 어버이·언어 + 만난 레벨/장소 엉망
        static PKM Broken(SaveFile sav, string set, LanguageID lang, string ot, uint id32, byte otGender)
        {
            var pk = sav.GetLegalFromSet(new ShowdownSet(set)).Created;
            pk.Language = (int)lang;
            pk.OriginalTrainerName = ot;
            pk.ID32 = id32;
            pk.OriginalTrainerGender = otGender;
            pk.MetLevel = 1; pk.MetLocation = 0;
            return pk;
        }

        var cases = new (GameVersion Ver, LanguageID SaveLang, string Set, LanguageID Lang, string Ot, uint Id, byte G)[]
        {
            (GameVersion.AS, LanguageID.Korean, "Kangaskhan @ Kangaskhanite\n- Return\n- Earthquake", LanguageID.Korean, "앤젤", 1234 | (5678u << 16), 1),
            (GameVersion.SL, LanguageID.Korean, "Garchomp\n- Earthquake", LanguageID.Japanese, "エンジェル", 3_456_789_012u, 1),
            (GameVersion.E, LanguageID.Japanese, "Deoxys\n- Psycho Boost", LanguageID.Japanese, "エンジェル", 11111 | (22222u << 16), 1),
            (GameVersion.FR, LanguageID.Japanese, "Deoxys-Attack\n- Psycho Boost", LanguageID.Japanese, "エンジェル", 11111 | (22222u << 16), 0),
            (GameVersion.E, LanguageID.English, "Rayquaza\n- Fly", LanguageID.Japanese, "レックウ", 33333 | (44444u << 16), 0),
            (GameVersion.SW, LanguageID.English, "Zacian\n- Behemoth Blade", LanguageID.German, "Engel", 777_777_777u, 0),
        };
        foreach (var c in cases)
        {
            var sav = BlankSaveFile.Get(c.Ver, "ANGEL", c.SaveLang);
            vm.SetSave(sav, null, c.Ver.ToString());
            var pk = Broken(sav, c.Set, c.Lang, c.Ot, c.Id, c.G);
            var before = Desc(pk);
            var (r, outcome) = AlmService.Legalize(sav, pk);
            var la = new LegalityAnalysis(r);
            bool kept = r.OriginalTrainerName == pk.OriginalTrainerName && r.Language == pk.Language && r.ID32 == pk.ID32 && r.OriginalTrainerGender == pk.OriginalTrainerGender;
            Check($"[{c.Ver}] {c.Set.Split('\n')[0]} {c.Lang} → 어버이·언어 유지 + 적법", la.Valid && kept && outcome == LegalizeOutcome.KeptTrainer, Desc(r) + $" ({outcome})");
            if (!la.Valid) Console.WriteLine("     " + la.Report().Replace("\n", " / "));
        }

        // 지킬 정보가 없으면 기본 방식
        {
            var sav = BlankSaveFile.Get(GameVersion.SL, "ANGEL", LanguageID.Korean);
            var pk = Broken(sav, "Pikachu\n- Thunderbolt", LanguageID.Korean, "", 1, 0);
            var (r, outcome) = AlmService.Legalize(sav, pk);
            Check("어버이 이름이 비어 있으면 기본 방식", outcome == LegalizeOutcome.Default && new LegalityAnalysis(r).Valid, Desc(r));
        }

        // 편집기 적법화 버튼
        {
            var sav = BlankSaveFile.Get(GameVersion.AS, "ANGEL", LanguageID.Korean);
            vm.SetSave(sav, null, "as");
            var pk = Broken(sav, "Kangaskhan @ Kangaskhanite\n- Return", LanguageID.Korean, "앤젤", 4321, 1);
            vm.Editor.Load(pk);
            vm.Editor.LegalizeCommand.Execute(null);
            for (int i = 0; i < 400 && vm.Editor.IsBusy; i++) { Dispatcher.UIThread.RunJobs(); await Task.Delay(50); }
            Dispatcher.UIThread.RunJobs();
            var e = vm.Editor.Entity;
            Check("편집기 적법화 → 어버이·언어 유지", e.OriginalTrainerName == "앤젤" && e.Language == (int)LanguageID.Korean && e.TID16 == 4321 && new LegalityAnalysis(e).Valid, Desc(e) + $" 알림='{vm.ToastMessage}'");
        }

        // 박스 적법화
        {
            var sav = BlankSaveFile.Get(GameVersion.SL, "ANGEL", LanguageID.Korean);
            vm.SetSave(sav, null, "sl");
            var a = Broken(sav, "Garchomp\n- Earthquake", LanguageID.Korean, "앤젤", 123_456u, 1);
            var b = Broken(sav, "Pikachu\n- Thunderbolt", LanguageID.French, "Ange", 654_321u, 0);
            sav.SetBoxSlotAtIndex(a, 0, 0);
            sav.SetBoxSlotAtIndex(b, 0, 1);
            var (n, fb) = AlmService.LegalizeBox(sav, 0);
            var ra = sav.GetBoxSlotAtIndex(0, 0); var rb = sav.GetBoxSlotAtIndex(0, 1);
            Check("박스 적법화 2마리 · 어버이·언어 유지", n == 2 && fb == 0 && ra.OriginalTrainerName == "앤젤" && rb.OriginalTrainerName == "Ange" && rb.Language == (int)LanguageID.French
                && new LegalityAnalysis(ra).Valid && new LegalityAnalysis(rb).Valid, $"{n}/{fb} · {Desc(ra)} · {Desc(rb)}");
        }

        Console.WriteLine(fail == 0 ? "ALMTRTEST 모두 통과" : $"ALMTRTEST 실패 {fail}개");
    }

    private static async Task TrashTest()
    {
        var vm = await NewVm();
        int fail = 0;
        void Check(string name, bool ok, string detail = "")
        {
            if (!ok) fail++;
            Console.WriteLine($"{(ok ? "OK  " : "FAIL")} {name}{(detail.Length > 0 ? " — " + detail : "")}");
        }
        static string Hex(ReadOnlySpan<byte> d) => string.Join(' ', d.ToArray().Select(b => b.ToString("X2")));

        foreach (var ver in new[] { GameVersion.SL, GameVersion.X, GameVersion.B, GameVersion.E })
        {
            var sav = BlankSaveFile.Get(ver, "ANGEL", LanguageID.English);
            vm.SetSave(sav, null, ver.ToString());
            var ed = vm.Editor;
            ed.Load(sav.GetLegalFromSet(new ShowdownSet("Pikachu\n- Thunderbolt")).Created);
            ed.Nickname = "Pika";

            ed.OpenTrashEditorCommand.Execute("Nickname");
            var te = vm.TrashEditor;
            Check($"[{ver}] Ω 버튼 → 편집 창", te is not null && te.Text == "Pika", te?.Text ?? "(없음)");
            if (te is null) continue;
            Check($"[{ver}] 바이트 칸 = 버퍼 크기", te.Bytes.Count == ed.Entity.NicknameTrash.Length, $"{te.Bytes.Count}");

            if (te.HasSpecialChars)
            {
                var star = te.SpecialChars.First(c => c.Glyph == "★");
                te.InsertCharCommand.Execute(star);
                Check($"[{ver}] ★ 넣기 (화면엔 ★)", te.Text == "Pika★", te.Text);
                te.SaveCommand.Execute(null);
                var raw = ed.Entity.Nickname;
                Check($"[{ver}] 저장 → 닫힘 + 포켓몬에 들어감", vm.TrashEditor is null && raw.Length == 5 && raw.StartsWith("Pika"), $"마지막 글자 U+{(int)raw[^1]:X4}");
                ed.OpenTrashEditorCommand.Execute("Nickname");
                Check($"[{ver}] 편집기 닉네임 칸에도 ★ 로 보임", ed.Nickname == "Pika★" && ed.Title.StartsWith("Pika★"), ed.Nickname);
                ed.Nickname = "Ab♂";
                Check($"[{ver}] 닉네임 칸에 ♂ 입력 → 게임 코드로 저장", ed.Entity.Nickname.Length == 3 && ed.Nickname == "Ab♂", $"U+{(int)ed.Entity.Nickname[^1]:X4}");
                ed.Nickname = "Pika★";
                Check($"[{ver}] 다시 열면 ★ 로 보임", vm.TrashEditor?.Text == "Pika★", vm.TrashEditor?.Text ?? "");
                te = vm.TrashEditor!;
            }
            else
            {
                Check($"[{ver}] 특수 문자 목록 없음 (PC판과 같음)", true);
            }

            // 바이트 직접 고치기 → 문자열 바뀜
            var first = te.Bytes[0].Hex;
            var newFirst = ver == GameVersion.E ? "C1" : "51"; // Gen3: 'G'=C1? / UTF16: 'Q'
            te.Bytes[0].Hex = newFirst;
            Check($"[{ver}] 바이트 0 수정 → 문자열 첫 글자 바뀜", te.Text.Length > 0 && te.Text[0] != 'P', $"{first}→{newFirst} = '{te.Text}'");
            te.Bytes[0].Hex = "zz";
            Check($"[{ver}] 잘못된 16진은 무시", te.Bytes[0].Hex == newFirst);

            // 트래시 적용/삭제
            te.Text = "A";
            te.LayerSpecies = te.SpeciesList.First(z => z.Value == (int)Species.Bulbasaur);
            te.ApplyTrashCommand.Execute(null);
            var afterApply = te.Bytes.Select(b => b.Value).ToArray();
            Check($"[{ver}] 트래시 적용 → 이름은 그대로, 뒤에 레이어", te.Text == "A" && afterApply.Skip(2).Any(b => b != 0 && b != 0xFF), $"{Hex(afterApply)} · {te.Message}");
            te.ClearTrashCommand.Execute(null);
            var afterClear = te.Bytes.Select(b => b.Value).ToArray();
            int nameBytes = ver switch { GameVersion.E => 2, GameVersion.B => 4, _ => 2 }; // 이름 + 종료 문자
            Check($"[{ver}] 트래시 삭제 → 이름 뒤 모두 0", te.Text == "A" && afterClear.Skip(nameBytes).All(b => b == 0), Hex(afterClear));
            te.CloseCommand.Execute(null);
            Check($"[{ver}] 취소하면 포켓몬은 그대로", ed.Entity.Nickname != "A");

            // 어버이 · 소유자
            ed.OpenTrashEditorCommand.Execute("OriginalTrainer");
            Check($"[{ver}] 어버이 이름 편집 창", vm.TrashEditor?.Title.Contains("어버이") == true && vm.TrashEditor.Text == ed.OriginalTrainer, vm.TrashEditor?.Text ?? "");
            Check($"[{ver}] 뒤로 가기로 닫힘", vm.HandleBack() && vm.TrashEditor is null);
        }

        // 3세대 일본판 어버이 숨은 바이트 규칙 도우미
        {
            var pk = new PK3 { Species = 25, Language = (int)LanguageID.Japanese };
            pk.OriginalTrainerName = "エンジ";
            AlmService.FixGen3JapaneseTrainerTrash(pk);
            Check("3세대 일본판 어버이 바이트 = 이름 · FF 로 6번째까지 · 0", Hex(pk.OriginalTrainerTrash) == "54 7E 8D FF FF FF 00", Hex(pk.OriginalTrainerTrash));
        }

        Console.WriteLine(fail == 0 ? "TRASHTEST 모두 통과" : $"TRASHTEST 실패 {fail}개");
    }

    private static async Task HaXTest()
    {
        var vm = await NewVm();
        int fail = 0;
        void Check(string name, bool ok, string detail = "")
        {
            if (!ok) fail++;
            Console.WriteLine($"{(ok ? "OK  " : "FAIL")} {name}{(detail.Length > 0 ? " — " + detail : "")}");
        }
        async Task Pump() { for (int i = 0; i < 5; i++) { Dispatcher.UIThread.RunJobs(); await Task.Delay(20); } }

        if (vm.IsHaX) { vm.IsHaX = false; await Pump(); }
        var sl = BlankSaveFile.Get(GameVersion.SL, "ANGEL", LanguageID.Korean);
        vm.SetSave(sl, null, "sl");
        var ed = vm.Editor;
        int normalSpecies = ed.SpeciesList.Count, normalMoves = ed.MoveList.Count, normalItems = ed.ItemList.Count;

        // 1) 켜기 → 확인 창 → 취소하면 그대로 꺼짐
        vm.IsHaX = true; await Pump();
        Check("켜면 확인 창", vm.Confirm is not null && vm.Confirm.IsDanger, vm.Confirm?.Title ?? "(없음)");
        vm.Confirm?.CancelCommand.Execute(null); await Pump();
        Check("취소 → 꺼진 그대로", !vm.IsHaX && !PKHeXRuntime.HaX);

        // 2) 확인 → 켜짐, 목록 확장
        vm.IsHaX = true; await Pump();
        vm.Confirm?.OkCommand.Execute(null); await Pump();
        Check("확인 → 켜짐", vm.IsHaX && vm.Settings.HaX && EntityConverter.AllowIncompatibleConversion == EntityCompatibilitySetting.AllowIncompatibleAll);
        Check("종 목록 확장", ed.SpeciesList.Count > normalSpecies, $"{normalSpecies} → {ed.SpeciesList.Count}");
        Check("기술 목록 확장", ed.MoveList.Count > normalMoves, $"{normalMoves} → {ed.MoveList.Count}");
        Check("아이템 목록 확장", ed.ItemList.Count >= normalItems, $"{normalItems} → {ed.ItemList.Count}");

        // 3) 특성·폼 자유 입력
        var chomp = sl.GetLegalFromSet(new ShowdownSet("Garchomp\n- Earthquake")).Created;
        ed.Load(chomp);
        Check("특성 자유 선택 보임", ed.ShowFreeAbility && !ed.ShowNormalAbility);
        var levitate = ed.AllAbilityList.First(a => a.Value == (int)Ability.Levitate);
        ed.FreeAbility = levitate;
        Check("한카리아스 특성 = 부유", ed.Entity.Ability == (int)Ability.Levitate, $"ability={ed.Entity.Ability}");
        Check("폼 번호 입력 보임", ed.ShowFreeForm);
        ed.FormNumber = 3;
        Check("폼 번호 3", ed.Entity.Form == 3, $"form={ed.Entity.Form}");
        ed.FormNumber = 0;

        // 4) 실수치 직접 입력 → 지닌 포켓몬(파티) 저장 후에도 유지
        Check("실수치 스위치 보임", ed.ShowHackedStats && !ed.HackedStats);
        ed.HackedStats = true;
        var hp = ed.Stats.First(r => r.Name == "HP");
        var spe = ed.Stats.First(r => r.Name == "스피드");
        hp.TotalEdit = 999; spe.TotalEdit = 1234;
        ed.Stats.First(r => r.Name == "공격").IV = 0; // 다른 값을 바꿔도 다시 계산하지 않아야
        Check("직접 넣은 실수치 유지", ed.Entity.Stat_HPMax == 999 && ed.Entity.Stat_SPE == 1234 && hp.Total == 999, $"HP={ed.Entity.Stat_HPMax}, 스피드={ed.Entity.Stat_SPE}");
        var exp = ed.Export();
        Check("내보낸 데이터도 유지", exp.Stat_HPMax == 999 && exp.Stat_SPE == 1234 && exp.Stat_HPCurrent == 999);
        sl.SetPartySlotAtIndex(exp, 0);
        var back = sl.GetPartySlotAtIndex(0);
        Check("파티 칸 저장 후 유지", back.Stat_HPMax == 999 && back.Stat_SPE == 1234, $"HP={back.Stat_HPMax}, 스피드={back.Stat_SPE}");
        ed.Load(back);
        Check("다시 불러오면 자동으로 직접 입력 켜짐", ed.HackedStats);
        ed.HackedStats = false;
        Check("끄면 원래 공식으로 다시 계산", ed.Entity.Stat_HPMax != 999, $"HP={ed.Entity.Stat_HPMax}");

        // 5) 가방: 아무 아이템이나 · 개수 한도
        var bag = vm.Bag;
        var pouch = bag.Pouches.First();
        Check("가방: 주머니에 모든 아이템 후보", pouch.Choices.Count > 1000, $"{pouch.Choices.Count}개");
        Check("가방: 개수 한도 65535", pouch.CountLimit == 65535 && pouch.PouchMax == 65535, $"{pouch.CountLimit}/{pouch.PouchMax}");

        // 6) 끄기 → 원래대로
        vm.IsHaX = false; await Pump();
        Check("끄기 → 원래 목록", !vm.IsHaX && ed.SpeciesList.Count == normalSpecies && EntityConverter.AllowIncompatibleConversion == EntityCompatibilitySetting.DisallowIncompatible,
            $"종 {ed.SpeciesList.Count}");
        Check("끄면 특성·폼·실수치 입력 숨김", !ed.ShowFreeAbility && !ed.ShowFreeForm && !ed.ShowHackedStats && !ed.HackedStats);
        Check("가방 한도 복귀", vm.Bag.Pouches.First().CountLimit == 999);

        Console.WriteLine(fail == 0 ? "HAXTEST 모두 통과" : $"HAXTEST 실패 {fail}개");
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
