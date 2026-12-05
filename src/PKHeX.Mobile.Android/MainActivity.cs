using Android.App;
using Android.Content.PM;
using Avalonia.Android;

namespace PKHeX.Mobile.Android;

[Activity(
    Label = "PKHeX Mobile 2",
    Theme = "@style/PkTheme",
    Icon = "@drawable/icon",
    MainLauncher = true,
    WindowSoftInputMode = global::Android.Views.SoftInput.AdjustResize,
    // 폴더블 접기/펴기·회전 때 화면을 새로 만들지 않고 크기만 바꿔요 (편집 중인 내용 유지)
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.UiMode |
                           ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public class MainActivity : AvaloniaMainActivity
{
}
