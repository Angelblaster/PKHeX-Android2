using Avalonia;
using Avalonia.Media;

namespace PKHeX.Mobile;

public static class AppFonts
{
    /// <summary>앱 기본 글꼴: SUIT (OFL-1.1). 한글 11,172자를 모두 담고 있어요.</summary>
    public const string Family = "avares://PKHeX.Mobile/Assets/Fonts#SUIT";

    /// <summary>
    /// SUIT 에 없는 일본어(가나·한자)용 대체 글꼴: Noto Sans JP 일부 (OFL-1.1).
    /// 안드로이드에서 시스템 글꼴로 넘어가지 못해 일본어 이름·'日本語'가 빈칸으로 보였어요.
    /// </summary>
    public const string JapaneseFallback = "avares://PKHeX.Mobile/Assets/Fonts#Noto Sans JP";

    public static AppBuilder UseAppFonts(this AppBuilder builder) => builder.With(new FontManagerOptions
    {
        DefaultFamilyName = Family,
        FontFallbacks =
        [
            new FontFallback { FontFamily = new FontFamily(JapaneseFallback) },
        ],
    });
}
