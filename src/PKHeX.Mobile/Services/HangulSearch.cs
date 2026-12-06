using System;

namespace PKHeX.Mobile.Services;

/// <summary>
/// 한글 검색: 그냥 포함 검색 + 초성 검색(예: "ㅍㅋㅊ" → 피카츄)을 섞어서 쓸 수 있어요.
/// "피ㅋ" 처럼 완성된 글자와 초성을 섞어도 찾아요.
/// </summary>
public static class HangulSearch
{
    private const string Choseong = "ㄱㄲㄴㄷㄸㄹㅁㅂㅃㅅㅆㅇㅈㅉㅊㅋㅌㅍㅎ";

    private static bool IsSyllable(char c) => c is >= '가' and <= '힣';
    private static bool IsJamoConsonant(char c) => c is >= 'ㄱ' and <= 'ㅎ';

    /// <summary>완성형 한글의 초성 (아니면 그대로)</summary>
    public static char InitialOf(char c) => IsSyllable(c) ? Choseong[(c - 0xAC00) / 588] : c;

    private static bool CharMatch(char q, char t)
    {
        if (q == t)
            return true;
        if (IsJamoConsonant(q) && IsSyllable(t))
            return InitialOf(t) == q;
        return char.ToUpperInvariant(q) == char.ToUpperInvariant(t);
    }

    public static bool Matches(string text, string query)
    {
        if (string.IsNullOrEmpty(query))
            return true;
        if (string.IsNullOrEmpty(text))
            return false;
        if (text.Contains(query, StringComparison.CurrentCultureIgnoreCase))
            return true;
        int n = text.Length, m = query.Length;
        for (int start = 0; start + m <= n; start++)
        {
            int j = 0;
            while (j < m && CharMatch(query[j], text[start + j]))
                j++;
            if (j == m)
                return true;
        }
        return false;
    }

    /// <summary>정렬용 점수: 앞에서 일치할수록 작음 (못 찾으면 int.MaxValue)</summary>
    public static int Score(string text, string query)
    {
        if (string.IsNullOrEmpty(query))
            return 0;
        if (text.StartsWith(query, StringComparison.CurrentCultureIgnoreCase))
            return 0;
        int idx = text.IndexOf(query, StringComparison.CurrentCultureIgnoreCase);
        if (idx >= 0)
            return 10 + idx;
        int n = text.Length, m = query.Length;
        for (int start = 0; start + m <= n; start++)
        {
            int j = 0;
            while (j < m && CharMatch(query[j], text[start + j]))
                j++;
            if (j == m)
                return 100 + start;
        }
        return int.MaxValue;
    }
}
