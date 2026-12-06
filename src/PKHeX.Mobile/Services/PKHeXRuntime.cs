using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using PKHeX.Core;
using PKHeX.Core.AutoMod;

namespace PKHeX.Mobile.Services;

/// <summary>
/// PKHeX.Core / AutoLegalityMod 전역 초기화.
/// </summary>
public static class PKHeXRuntime
{
    public const string Language = "ko";
    private static Task? _init;

    public static Task InitializeAsync() => _init ??= Task.Run(Initialize);

    private static void Initialize()
    {
        GameInfo.CurrentLanguage = Language;
        LocalizeUtil.InitializeStrings(Language);

        // ALM 기본값 (PC판 PKHeX-Plugins 기본 설정과 동일하게)
        APILegality.SetMatchingBalls = true;
        APILegality.SetAllLegalRibbons = false;
        APILegality.UseTrainerData = true;
        APILegality.AllowTrainerOverride = true;
        APILegality.Timeout = 15;
        Legalizer.EnableEasterEggs = false;
        TrainerSettings.DefaultOT = "PKHeX";
    }

    /// <summary>
    /// 세이브가 바뀌면 콤보 목록(아이템/기술 등)을 그 세이브 기준으로 다시 거릅니다.
    /// </summary>
    /// <summary>
    /// PKHaX 모드 (PC판에서 PKHeX.exe 를 PKHaX.exe 로 바꿔 실행한 것과 같은 상태).
    /// 목록 제한(종·기술·아이템)과 가방 개수 제한을 풀고, 세대 간 무리한 변환도 허용해요.
    /// </summary>
    public static bool HaX { get; private set; }

    public static void SetHaX(bool value)
    {
        HaX = value;
        EntityConverter.AllowIncompatibleConversion = value
            ? EntityCompatibilitySetting.AllowIncompatibleAll
            : EntityCompatibilitySetting.DisallowIncompatible;
    }

    public static void OnSaveLoaded(SaveFile sav)
    {
        GameInfo.FilteredSources = new FilteredGameDataSource(sav, GameInfo.Sources, HaX);
        TrainerSettings.Register(sav);
    }

    public static string GetVersionName(GameVersion v)
    {
        // 세이브가 '금·은'처럼 여러 게임 묶음으로만 알려 주는 경우: 묶음 이름 대신 각 게임 이름을 이어 붙여요 (GS → 금·은)
        if (VersionGroups.TryGetValue(v, out var members))
            return JoinNames(members.Select(Single).ToArray());
        return Single(v);
    }

    /// <summary>"DP 디아루가" + "DP 펄기아" → "DP 디아루가·펄기아" (앞에 같은 말이 붙어 있으면 한 번만)</summary>
    private static string JoinNames(string[] names)
    {
        if (names.Length == 0) return "";
        var first = names[0];
        int cut = first.LastIndexOf(' ');
        if (cut > 0)
        {
            var prefix = first[..(cut + 1)];
            if (names.All(n => n.StartsWith(prefix, StringComparison.Ordinal) && n.Length > prefix.Length))
                return first + string.Concat(names.Skip(1).Select(n => "·" + n[prefix.Length..]));
        }
        return string.Join("·", names);
    }

    private static string Single(GameVersion v)
    {
        try { return GameInfo.GetVersionName(v); }
        catch (Exception) { return v.ToString(); }
    }

    private static readonly Dictionary<GameVersion, GameVersion[]> VersionGroups = new()
    {
        [GameVersion.RBY] = [GameVersion.RD, GameVersion.GN, GameVersion.BU, GameVersion.YW],
        [GameVersion.RB] = [GameVersion.RD, GameVersion.GN, GameVersion.BU],
        [GameVersion.GS] = [GameVersion.GD, GameVersion.SI],
        [GameVersion.GSC] = [GameVersion.GD, GameVersion.SI, GameVersion.C],
        [GameVersion.RS] = [GameVersion.R, GameVersion.S],
        [GameVersion.RSE] = [GameVersion.R, GameVersion.S, GameVersion.E],
        [GameVersion.FRLG] = [GameVersion.FR, GameVersion.LG],
        [GameVersion.DP] = [GameVersion.D, GameVersion.P],
        [GameVersion.DPPt] = [GameVersion.D, GameVersion.P, GameVersion.Pt],
        [GameVersion.HGSS] = [GameVersion.HG, GameVersion.SS],
        [GameVersion.BW] = [GameVersion.B, GameVersion.W],
        [GameVersion.B2W2] = [GameVersion.B2, GameVersion.W2],
        [GameVersion.XY] = [GameVersion.X, GameVersion.Y],
        [GameVersion.ORAS] = [GameVersion.OR, GameVersion.AS],
        [GameVersion.SM] = [GameVersion.SN, GameVersion.MN],
        [GameVersion.USUM] = [GameVersion.US, GameVersion.UM],
        [GameVersion.GG] = [GameVersion.GP, GameVersion.GE],
        [GameVersion.SWSH] = [GameVersion.SW, GameVersion.SH],
        [GameVersion.BDSP] = [GameVersion.BD, GameVersion.SP],
        [GameVersion.SV] = [GameVersion.SL, GameVersion.VL],
    };
}
