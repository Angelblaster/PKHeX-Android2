using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Presenters;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;

/// <summary>PROBE=1: Fluent2 테마 컨트롤 템플릿 구조 출력 (스타일 맞추기용)</summary>
public static class Probe
{
    public static void Dump(Control c, string title)
    {
        var w = new Window { Width = 300, Height = 200, Content = new StackPanel { Children = { c } } };
        w.Show();
        Console.WriteLine("==== " + title);
        void Walk(Visual v, int d)
        {
            var name = (v as StyledElement)?.Name;
            var cls = v is StyledElement se && se.Classes.Count > 0 ? " ." + string.Join(".", se.Classes) : "";
            var extra = v switch
            {
                Border b => $" bg={b.Background} bb={b.BorderBrush} bt={b.BorderThickness} cr={b.CornerRadius}",
                ContentPresenter cp => $" bg={cp.Background} bb={cp.BorderBrush} cr={cp.CornerRadius}",
                _ => "",
            };
            Console.WriteLine(new string(' ', d * 2) + v.GetType().Name + (name is null ? "" : "#" + name) + cls + extra);
            foreach (var ch in v.GetVisualChildren()) Walk(ch, d + 1);
        }
        Walk(c, 0);
        w.Close();
    }
}
