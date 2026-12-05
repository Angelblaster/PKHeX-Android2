using Avalonia;
using Avalonia.Media;

namespace PKHeX.Mobile;

public static class AppFonts
{
    /// <summary>앱 기본 글꼴: SUIT (OFL-1.1). 한글 11,172자를 모두 담고 있어요.</summary>
    public const string Family = "avares://PKHeX.Mobile/Assets/Fonts#SUIT";

    public static AppBuilder UseAppFonts(this AppBuilder builder) => builder.With(new FontManagerOptions
    {
        DefaultFamilyName = Family,
    });
}
