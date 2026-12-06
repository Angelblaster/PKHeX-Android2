using System;
using System.Text;
using PKHeX.Core;
using PKHeX.Core.AutoMod;

namespace PKHeX.Mobile.Services;

/// <summary>적법화 결과가 어떻게 나왔는지</summary>
public enum LegalizeOutcome
{
    /// <summary>어버이(이름·ID·성별)와 언어를 그대로 지키고 적법해짐</summary>
    KeptTrainer,
    /// <summary>지킬 수 없어서 ALM 기본 방식(만남 게임의 저장된 트레이너)으로 만듦</summary>
    Fallback,
    /// <summary>지킬 어버이·언어 정보가 없어서 기본 방식만 썼음</summary>
    Default,
}

/// <summary>
/// ALM 적법화 래퍼.
/// ALM 은 '고른 만남의 게임 버전'에 등록된 트레이너를 찾고, 없으면 PKHeX·54321·English 로 채워요
/// (알파사파이어 세이브인데 오메가루비 만남이 골라지는 경우 등).
/// 그래서 먼저 지금 포켓몬의 어버이·언어를 ALM 지정값(Regen: OT/TID/SID/OTGender/Language)으로 넘겨 보고,
/// 안 되면 기존 방식으로 한 번 더 해요.
/// </summary>
public static class AlmService
{
    public static (PKM Result, LegalizeOutcome Outcome) Legalize(ITrainerInfo dest, PKM pk)
    {
        if (CanKeepTrainer(pk))
        {
            var lang = (LanguageID)pk.Language;
            var kept = TryWithTrainer(dest, pk, lang, pk.OriginalTrainerName);
            if (kept is not null && IsValid(kept))
                return (kept, LegalizeOutcome.KeptTrainer);

            // 3세대 일본판: ALM 이 어버이 이름 뒤 숨은 바이트를 일본판 규칙대로 채우지 못해 항상 부적법이 돼요.
            // 영어로 만든 뒤 일본어로 바꾸고 숨은 바이트를 맞춰요.
            if (pk.Format == 3 && lang == LanguageID.Japanese)
            {
                var jp = TryGen3Japanese(dest, pk);
                if (jp is not null)
                    return (jp, LegalizeOutcome.KeptTrainer);
            }
        }

        var src = pk.Clone();
        return (dest.Legalize(src), CanKeepTrainer(pk) ? LegalizeOutcome.Fallback : LegalizeOutcome.Default);
    }

    /// <summary>박스·파티의 부적법 포켓몬을 모두 적법화. (바뀐 수, 어버이를 못 지킨 수)</summary>
    public static (int Changed, int Fallback) LegalizeBox(SaveFile sav, int box)
    {
        int changed = 0, fallback = 0;
        var data = sav.GetBoxData(box);
        for (int i = 0; i < data.Length; i++)
        {
            var pk = data[i];
            if (pk.Species == 0 || IsValid(pk))
                continue;
            var (result, outcome) = Legalize(sav, pk);
            if (!IsValid(result))
                continue;
            sav.SetBoxSlotAtIndex(result, box, i);
            changed++;
            if (outcome == LegalizeOutcome.Fallback) fallback++;
        }
        return (changed, fallback);
    }

    private static bool IsValid(PKM pk) => new LegalityAnalysis(pk).Valid;

    private static bool CanKeepTrainer(PKM pk)
        => pk.OriginalTrainerName.Length != 0
        && pk.Language is > 0 and not (int)LanguageID.UNUSED_6
        && Enum.IsDefined((LanguageID)pk.Language);

    /// <summary>ALM 지정값 줄을 붙인 세트로 적법화</summary>
    private static PKM? TryWithTrainer(ITrainerInfo dest, PKM pk, LanguageID lang, string ot)
    {
        var set = new ShowdownSet(BuildText(dest, pk, lang, ot));
        var regen = new RegenTemplate(set, dest.Generation);
        var res = dest.TryAPIConvert(regen, pk.Clone());
        if (res.Status == LegalizationResult.VersionMismatch)
            throw new MissingMethodException("PKHeX and Plugins have a version mismatch");
        return res.Status == LegalizationResult.Regenerated ? res.Created : null;
    }

    internal static string BuildText(ITrainerInfo dest, PKM pk, LanguageID lang, string ot)
    {
        var sb = new StringBuilder(new ShowdownSet(pk).Text.TrimEnd());
        // 7세대 이후 형식은 6자리 표시 ID (TID7/SID7) 로 받아요
        bool six = dest.Generation >= 7;
        uint tid = six ? pk.ID32 % 1_000_000 : pk.TID16;
        uint sid = six ? pk.ID32 / 1_000_000 : pk.SID16;
        sb.Append("\nOT: ").Append(ot.Replace('\n', ' '));
        sb.Append("\nTID: ").Append(tid);
        sb.Append("\nSID: ").Append(sid);
        sb.Append("\nOTGender: ").Append(pk.OriginalTrainerGender == 1 ? "Female" : "Male");
        sb.Append("\nLanguage: ").Append(lang);
        return sb.ToString();
    }

    private static PK3? TryGen3Japanese(ITrainerInfo dest, PKM pk)
    {
        // 영어 · 임시 이름으로 만든 다음, 일본어 · 원래 이름으로 바꿔요 (PID·개체값은 언어와 상관없음)
        if (TryWithTrainer(dest, pk, LanguageID.English, "PKHeX") is not PK3 eng)
            return null;
        var jp = (PK3)eng.Clone();
        jp.Language = (int)LanguageID.Japanese;
        jp.OriginalTrainerName = pk.OriginalTrainerName;
        FixGen3JapaneseTrainerTrash(jp);
        // 어느 언어든 종 이름 그대로면 일본어 종 이름으로, 진짜 별명이면 그 별명으로
        // (일본판에선 영어 이름이 전각 ＤＥＯＸＹＳ 처럼 바뀌어 있을 수 있어서 반각으로 맞춰 비교)
        var nick = ToHalfWidth(pk.Nickname);
        if (pk.IsNicknamed && SpeciesName.IsNicknamedAnyLanguage(pk.Species, nick, pk.Context) && pk.Nickname.Length <= jp.MaxStringLengthNickname)
            jp.SetNickname(pk.Nickname);
        else
            jp.ClearNickname();
        return IsValid(jp) ? jp : null;
    }

    private static string ToHalfWidth(string s)
    {
        var c = s.ToCharArray();
        for (int i = 0; i < c.Length; i++)
        {
            if (c[i] is >= '\uFF01' and <= '\uFF5E') c[i] = (char)(c[i] - 0xFEE0);
            else if (c[i] == '\u3000') c[i] = ' ';
        }
        return new string(c);
    }

    /// <summary>
    /// 일본판 3세대 어버이 이름 버퍼: 이름 → 0xFF 종료, 6번째 바이트 전까지 0xFF, 그 뒤는 0
    /// (세이브의 이름을 그대로 복사하는 게임 동작과 같게)
    /// </summary>
    public static void FixGen3JapaneseTrainerTrash(PK3 pk)
    {
        var t = pk.OriginalTrainerTrash;
        int end = t.IndexOf((byte)0xFF);
        if (end < 0) end = Math.Min(5, t.Length);
        for (int i = end; i < t.Length; i++)
            t[i] = i < 6 ? (byte)0xFF : (byte)0;
    }
}
