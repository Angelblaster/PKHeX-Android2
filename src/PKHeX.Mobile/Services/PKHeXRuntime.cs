using System;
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
    public static void OnSaveLoaded(SaveFile sav)
    {
        GameInfo.FilteredSources = new FilteredGameDataSource(sav, GameInfo.Sources);
        TrainerSettings.Register(sav);
    }

    public static string GetVersionName(GameVersion v)
    {
        try { return GameInfo.GetVersionName(v); }
        catch (Exception) { return v.ToString(); }
    }
}
