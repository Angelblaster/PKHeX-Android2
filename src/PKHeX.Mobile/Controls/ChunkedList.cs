using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Specialized;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Threading;

namespace PKHeX.Mobile.Controls;

/// <summary>
/// 가상화(보이는 줄만 만드는) 목록인데, 폭이 넓으면 한 줄에 여러 칸을 놓아요.
/// 폴드2 커버 화면은 1열, 탭 S8 울트라는 2~3열. 수천 개(이벤트·도감)도 가볍게 넘겨요.
/// </summary>
public sealed class ChunkedList : ListBox
{
    protected override Type StyleKeyOverride => typeof(ListBox);

    public static readonly StyledProperty<IEnumerable?> SourceProperty =
        AvaloniaProperty.Register<ChunkedList, IEnumerable?>(nameof(Source));

    public static readonly StyledProperty<double> MinCellWidthProperty =
        AvaloniaProperty.Register<ChunkedList, double>(nameof(MinCellWidth), 320);

    public static readonly StyledProperty<int> MaxColumnsProperty =
        AvaloniaProperty.Register<ChunkedList, int>(nameof(MaxColumns), 3);

    public static readonly StyledProperty<double> CellSpacingProperty =
        AvaloniaProperty.Register<ChunkedList, double>(nameof(CellSpacing), 8);

    public static readonly StyledProperty<IDataTemplate?> CellTemplateProperty =
        AvaloniaProperty.Register<ChunkedList, IDataTemplate?>(nameof(CellTemplate));

    public IEnumerable? Source { get => GetValue(SourceProperty); set => SetValue(SourceProperty, value); }
    public double MinCellWidth { get => GetValue(MinCellWidthProperty); set => SetValue(MinCellWidthProperty, value); }
    public int MaxColumns { get => GetValue(MaxColumnsProperty); set => SetValue(MaxColumnsProperty, value); }
    public double CellSpacing { get => GetValue(CellSpacingProperty); set => SetValue(CellSpacingProperty, value); }
    public IDataTemplate? CellTemplate { get => GetValue(CellTemplateProperty); set => SetValue(CellTemplateProperty, value); }

    private int _columns = 1;
    private INotifyCollectionChanged? _watched;
    private bool _rebuildQueued;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == SourceProperty)
        {
            if (_watched is not null) _watched.CollectionChanged -= OnSourceChanged;
            _watched = Source as INotifyCollectionChanged;
            if (_watched is not null) _watched.CollectionChanged += OnSourceChanged;
            Rebuild();
        }
        else if (change.Property == CellTemplateProperty || change.Property == MinCellWidthProperty || change.Property == MaxColumnsProperty)
        {
            UpdateTemplate();
            Rebuild();
        }
    }

    private void OnSourceChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        // 한꺼번에 많이 바뀔 때(필터 다시 걸기 등) 한 번만 다시 만들도록 모아서 처리
        if (_rebuildQueued) return;
        _rebuildQueued = true;
        Dispatcher.UIThread.Post(() =>
        {
            _rebuildQueued = false;
            Rebuild();
        }, DispatcherPriority.Background);
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        var width = e.NewSize.Width - Padding.Left - Padding.Right;
        int cols = width <= 0 ? 1 : Math.Clamp((int)Math.Floor((width + CellSpacing) / (MinCellWidth + CellSpacing)), 1, Math.Max(1, MaxColumns));
        if (cols == _columns && ItemTemplate is not null) return;
        _columns = cols;
        UpdateTemplate();
        Rebuild();
    }

    private void UpdateTemplate()
    {
        var cell = CellTemplate;
        int cols = _columns;
        double sp = CellSpacing;
        ItemTemplate = new FuncDataTemplate<object[]>((_, _) =>
        {
            var row = new ItemsControl
            {
                ItemTemplate = cell,
                ItemsPanel = new FuncTemplate<Panel?>(() => new UniformGrid { Columns = cols, Rows = 1 }),
            };
            row[!ItemsControl.ItemsSourceProperty] = new Binding(".");
            // 칸 사이 간격 (마지막 칸 오른쪽은 비움)
            row.ContainerPrepared += (_, a) =>
            {
                if (a.Container is Control c)
                    c.Margin = new Thickness(0, 0, a.Index < cols - 1 ? sp : 0, 0);
            };
            return row;
        });
    }

    private void Rebuild()
    {
        if (Source is null)
        {
            ItemsSource = null;
            return;
        }
        var chunks = new List<object[]>();
        var cur = new List<object>(_columns);
        foreach (var o in Source)
        {
            cur.Add(o);
            if (cur.Count == _columns)
            {
                chunks.Add([.. cur]);
                cur.Clear();
            }
        }
        if (cur.Count > 0)
            chunks.Add([.. cur]);
        ItemsSource = chunks;
    }
}
