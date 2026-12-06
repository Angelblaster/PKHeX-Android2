using System;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PKHeX.Core;
using PKHeX.Mobile.Controls;
using PKHeX.Mobile.ViewModels;
using PKHeX.Mobile.Views;

/// <summary>
/// UITEST=1: 화면 컨트롤 → 뷰모델 값 반영 확인 (숫자칸 입력, 고르기 창 선택, 라디오/칩, 화면 이동, 뒤로 가기)
/// </summary>
public static class UiTest
{
    private static int _fail;

    private static void Check(string name, bool ok, string detail = "")
    {
        if (!ok) _fail++;
        Console.WriteLine($"{(ok ? "OK  " : "FAIL")} {name}{(detail.Length > 0 ? " — " + detail : "")}");
    }

    private static async Task Pump(int n = 10)
    {
        for (int i = 0; i < n; i++) { Dispatcher.UIThread.RunJobs(); await Task.Delay(20); }
    }

    public static async Task RunAsync(SaveFile sav)
    {
        var vm = new MainViewModel();
        while (!vm.IsReady) { Dispatcher.UIThread.RunJobs(); await Task.Delay(20); }
        vm.SetSave(sav, null, "main");
        var shell = new ShellView();
        var window = new Window { Width = 320, Height = 860, Content = shell, DataContext = vm };
        window.Show();
        await Pump();
        Check("좁은 화면 = Compact", vm.Layout == LayoutMode.Compact);
        Check("홈 제목 = PKHeX 모바일", vm.ScreenTitle == "PKHeX 모바일", vm.ScreenTitle);
        var gs = PKHeX.Mobile.Services.PKHeXRuntime.GetVersionName(GameVersion.GS);
        var sv = PKHeX.Mobile.Services.PKHeXRuntime.GetVersionName(GameVersion.SV);
        Check("게임 묶음 이름 GS / SV", gs == "금·은" && sv == "스칼렛·바이올렛", $"GS={gs}, SV={sv}, DP={PKHeX.Mobile.Services.PKHeXRuntime.GetVersionName(GameVersion.DP)}, HGSS={PKHeX.Mobile.Services.PKHeXRuntime.GetVersionName(GameVersion.HGSS)}, FRLG={PKHeX.Mobile.Services.PKHeXRuntime.GetVersionName(GameVersion.FRLG)}");

        // 박스 → 칸 두 번 누르기 → 편집기
        vm.Navigate(Screen.Box);
        await Pump();
        vm.Box.TapCommand.Execute(vm.Box.Slots[1]);
        Check("첫 탭은 선택만", vm.CurrentScreen == Screen.Box && vm.Box.HasOrigin);
        vm.Box.TapCommand.Execute(vm.Box.Slots[1]);
        await Pump();
        Check("두 번째 탭은 편집기", vm.CurrentScreen == Screen.Editor);

        var editorView = shell.GetVisualDescendants().OfType<EditorView>().First();
        var numbers = editorView.GetVisualDescendants().OfType<NumberBox>().ToList();

        // 레벨 (int) 입력
        var levelBox = numbers.First(n => n.Value == vm.Editor.Level);
        levelBox.Text = "50";
        await Pump();
        Check("숫자칸 → 레벨(int)", vm.Editor.Level == 50, $"Level={vm.Editor.Level}");
        levelBox.Text = "150";
        await Pump();
        Check("범위 넘으면 100으로", vm.Editor.Level == 100 && levelBox.Text == "100", $"Level={vm.Editor.Level}, Text={levelBox.Text}");
        Check("수정됨 표시", vm.Editor.IsModified);

        // 경험치 (uint)
        var expBox = numbers.First(n => n.Value == vm.Editor.EXP);
        expBox.Text = "1000";
        await Pump();
        Check("숫자칸 → 경험치(uint)", vm.Editor.EXP == 1000 || vm.Editor.Level < 100, $"EXP={vm.Editor.EXP} Lv={vm.Editor.Level}");

        // 능력치 묶음: 노력치 300 → 252
        vm.Editor.Section = 1;
        await Pump();
        var evBox = editorView.GetVisualDescendants().OfType<NumberBox>()
            .First(n => n.IsEffectivelyVisible && n.DataContext is StatRowViewModel s && ReferenceEquals(s, vm.Editor.Stats[0]) && n.Value == s.EV);
        evBox.Text = "300";
        await Pump();
        var ev = vm.Editor.Stats[0].EV;
        Check("노력치 300 → 최대치로", ev <= vm.Editor.MaxEV && evBox.Text == ev.ToString(), $"EV={ev} Text={evBox.Text}");

        // 고르기 창: 포켓몬 바꾸기
        vm.Editor.Section = 0;
        await Pump();
        var speciesField = editorView.GetVisualDescendants().OfType<PickerField>().First(p => p.Title == "포켓몬 고르기");
        speciesField.GetType().GetMethod("OnClick", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(speciesField, null);
        await Pump();
        Check("고르기 창 열림", vm.Picker is not null);
        if (vm.Picker is { } picker)
        {
            picker.Query = "ㅍㅋㅊ";
            var pika = picker.Results.FirstOrDefault(r => r.Text == "피카츄");
            Check("초성 검색 ㅍㅋㅊ → 피카츄", pika is not null, string.Join(",", picker.Results.Take(5).Select(r => r.Text)));
            picker.PickCommand.Execute(pika);
            await Pump();
            Check("고르면 종류 바뀜", vm.Editor.Entity.Species == 25, $"Species={vm.Editor.Entity.Species}");
            Check("고르면 창 닫힘", vm.Picker is null);
        }

        // 특성 (순번으로 고르는 칸)
        var abilityField = editorView.GetVisualDescendants().OfType<PickerField>().First(p => p.Title == "특성");
        abilityField.GetType().GetMethod("OnClick", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(abilityField, null);
        await Pump();
        if (vm.Picker is { } ap)
        {
            var target = ap.Results.Last();
            ap.PickCommand.Execute(target);
            await Pump();
            Check("특성 순번 고르기", vm.Editor.AbilityIndex == target.Index, $"AbilityIndex={vm.Editor.AbilityIndex} 기대 {target.Index}");
        }

        // 원래 칸에 저장
        vm.Box.WriteEditorCommand.Execute(null);
        await Pump();
        Check("칸에 저장", sav.GetBoxSlotAtIndex(0, 1).Species == 25 && !vm.Editor.IsModified);

        // 뒤로 가기: 편집기 → 박스 → 홈
        Check("뒤로 1", vm.HandleBack() && vm.CurrentScreen == Screen.Box);
        Check("뒤로 2", vm.HandleBack() && vm.CurrentScreen == Screen.Home);
        Check("저장 안 했으면 홈에서 한 번 막음", vm.IsDirty && vm.HandleBack() && vm.ToastIsError);
        Check("한 번 더 누르면 앱에 맡김 (나가기)", !vm.HandleBack());

        // 도감 필터 라디오 (정수 ↔ 라디오)
        vm.Navigate(Screen.Dex);
        await Pump(20);
        var dexView = shell.GetVisualDescendants().OfType<DexView>().First();
        var radios = dexView.GetVisualDescendants().OfType<RadioButton>().Where(r => r.GroupName == "dexFilter").ToList();
        radios[3].IsChecked = true;
        await Pump();
        Check("도감 필터 라디오 → Filter=3", vm.Dex.Filter == 3, $"Filter={vm.Dex.Filter}");
        radios[0].IsChecked = true;
        await Pump();
        Check("도감 필터 라디오 → Filter=0", vm.Dex.Filter == 0);

        // 박스/파티 세그먼트
        vm.Navigate(Screen.Box);
        await Pump();
        var boxPane = shell.GetVisualDescendants().OfType<BoxPane>().First();
        var party = boxPane.GetVisualDescendants().OfType<RadioButton>().First(r => r.GroupName == "boxparty" && r.IsChecked != true);
        party.IsChecked = true;
        await Pump();
        Check("파티로 전환", vm.Box.ShowParty && vm.Box.Slots.Count == 6);

        // 확인 창: 취소하면 안 지워짐
        vm.Box.TapCommand.Execute(vm.Box.Slots[0]);
        var task = vm.Box.DeleteSelectedCommand.ExecuteAsync(null);
        await Pump();
        Check("지우기 전에 확인 창", vm.Confirm is not null);
        vm.Confirm?.CancelCommand.Execute(null);
        await task;
        Check("취소하면 그대로", sav.PartyCount == 2);

        // 넓은 화면으로 바뀌면 편집기 → 박스
        vm.Navigate(Screen.Editor);
        window.Width = 1480; window.Height = 924;
        await Pump(20);
        Check("넓은 화면 = Expanded", vm.Layout == LayoutMode.Expanded, vm.Layout.ToString());
        Check("편집기 화면 → 박스+편집기", vm.CurrentScreen == Screen.Box && vm.ShowEditorPane);

        window.Close();
        Console.WriteLine(_fail == 0 ? "UITEST 모두 통과" : $"UITEST 실패 {_fail}개");
    }
}
