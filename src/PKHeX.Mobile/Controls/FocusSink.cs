using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace PKHeX.Mobile.Controls;

/// <summary>입력을 끝내고 키보드를 내리기: 화면 맨 바깥(포커스 받는 빈 판)으로 포커스를 옮겨요.</summary>
public static class FocusSink
{
    public static void Dismiss(Visual from)
    {
        Control? root = from.FindAncestorOfType<Views.ShellView>();
        root ??= TopLevel.GetTopLevel(from);
        root?.Focus();
    }
}
