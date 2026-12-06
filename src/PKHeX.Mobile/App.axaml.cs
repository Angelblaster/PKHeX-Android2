using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using PKHeX.Mobile.ViewModels;
using PKHeX.Mobile.Views;

namespace PKHeX.Mobile;

public partial class App : Application
{
    private static bool _handlersRegistered;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
        if (_handlersRegistered) return;
        _handlersRegistered = true;
        // 값이 바뀌어 입력칸 글자가 바뀌어도(커서 이동) 화면이 그 칸으로 멋대로 스크롤되지 않게:
        // 지금 입력 중인 칸만 화면에 맞춰 스크롤해요.
        Control.RequestBringIntoViewEvent.AddClassHandler<TextBox>((tb, e) =>
        {
            if (!tb.IsKeyboardFocusWithin)
                e.Handled = true;
        });
    }

    public override void OnFrameworkInitializationCompleted()
    {
        // 화면(액티비티)이 다시 만들어져도 편집 중인 세이브는 그대로 (한 번만 만듦)
        var vm = MainViewModel.Current ?? new MainViewModel();
        switch (ApplicationLifetime)
        {
            case IClassicDesktopStyleApplicationLifetime desktop:
                desktop.MainWindow = new MainWindow { DataContext = vm };
                break;
            case IActivityApplicationLifetime activity:
                activity.MainViewFactory = () => new ShellView { DataContext = vm };
                break;
            case ISingleViewApplicationLifetime single:
                single.MainView = new ShellView { DataContext = vm };
                break;
        }
        base.OnFrameworkInitializationCompleted();
    }
}
