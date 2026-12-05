using System;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PKHeX.Core;

namespace PKHeX.Mobile.ViewModels;

/// <summary>마크 1개 (●▲■♥★◆). 3~6세대는 켜기/끄기, 7세대 이후는 없음→파랑→빨강 순환</summary>
public sealed partial class MarkingViewModel(EditorViewModel owner, int index) : ObservableObject
{
    private static readonly string[] Shapes = ["●", "▲", "■", "♥", "★", "◆"];
    private PKM Pk => owner.Entity;

    public string Shape => index < Shapes.Length ? Shapes[index] : "?";
    public bool IsAvailable => Pk is IAppliedMarkings m && index < m.MarkingCount;

    /// <summary>0 없음, 1 파랑(또는 켜짐), 2 빨강</summary>
    public int State => Pk switch
    {
        IAppliedMarkings<MarkingColor> c when index < c.MarkingCount => (int)c.GetMarking(index),
        IAppliedMarkings<bool> b when index < b.MarkingCount => b.GetMarking(index) ? 1 : 0,
        _ => 0,
    };

    public string Color => State switch { 1 => "#3B82F6", 2 => "#E5484D", _ => "#B9B5CC" };

    [RelayCommand]
    private void Cycle()
    {
        switch (Pk)
        {
            case IAppliedMarkings<MarkingColor> c when index < c.MarkingCount:
                c.SetMarking(index, (MarkingColor)((State + 1) % 3));
                break;
            case IAppliedMarkings<bool> b when index < b.MarkingCount:
                b.SetMarking(index, State == 0);
                break;
            default:
                return;
        }
        Refresh();
        owner.Touch();
    }

    public void Refresh() => OnPropertyChanged(string.Empty);
}

/// <summary>추억(어버이/소유자). 6세대 이후(PK6~) 에만 존재</summary>
public sealed class MemoryViewModel(EditorViewModel owner, bool handler) : ObservableObject
{
    private static MemoryStrings? _strings;
    private static GameStrings? _for;
    private static MemoryStrings Strings
    {
        get
        {
            if (_strings is null || !ReferenceEquals(_for, GameInfo.Strings))
            {
                _for = GameInfo.Strings;
                _strings = new MemoryStrings(GameInfo.Strings);
            }
            return _strings;
        }
    }

    private PKM Pk => owner.Entity;
    public string Header => handler ? "소유자(HT)의 추억" : "어버이(OT)의 추억";
    public bool IsAvailable => handler ? Pk is IMemoryHT : Pk is IMemoryOT;
    private int MemoryGen => Pk.Format >= 8 ? 8 : 6;

    public IReadOnlyList<ComboItem> MemoryList => Strings.Memory;
    public IReadOnlyList<ComboItem> ArgumentList => Strings.GetArgumentStrings(Memories.GetMemoryArgType(MemoryType, MemoryGen), MemoryGen);
    public IReadOnlyList<string> Intensities => Strings.GetMemoryQualities().ToArray();
    public IReadOnlyList<string> Feelings => Strings.GetMemoryFeelings(MemoryGen).ToArray();
    public bool HasArgument => Memories.GetMemoryArgType(MemoryType, MemoryGen) is not MemoryArgType.None;

    private byte MemoryType => Pk switch
    {
        IMemoryHT h when handler => h.HandlingTrainerMemory,
        IMemoryOT o when !handler => o.OriginalTrainerMemory,
        _ => 0,
    };

    private static ComboItem? Find(IReadOnlyList<ComboItem> list, int v) => list.FirstOrDefault(x => x.Value == v);

    public ComboItem? Memory
    {
        get => Find(MemoryList, MemoryType);
        set
        {
            if (owner.IsLoading || value is null) return;
            if (handler && Pk is IMemoryHT h) h.HandlingTrainerMemory = (byte)value.Value;
            else if (!handler && Pk is IMemoryOT o) o.OriginalTrainerMemory = (byte)value.Value;
            Refresh();
            owner.Touch();
        }
    }

    public ComboItem? Argument
    {
        get => Find(ArgumentList, Pk switch
        {
            IMemoryHT h when handler => h.HandlingTrainerMemoryVariable,
            IMemoryOT o when !handler => o.OriginalTrainerMemoryVariable,
            _ => 0,
        });
        set
        {
            if (owner.IsLoading || value is null) return;
            if (handler && Pk is IMemoryHT h) h.HandlingTrainerMemoryVariable = (ushort)value.Value;
            else if (!handler && Pk is IMemoryOT o) o.OriginalTrainerMemoryVariable = (ushort)value.Value;
            owner.Touch();
        }
    }

    public int Intensity
    {
        get => Pk switch
        {
            IMemoryHT h when handler => h.HandlingTrainerMemoryIntensity,
            IMemoryOT o when !handler => o.OriginalTrainerMemoryIntensity,
            _ => 0,
        };
        set
        {
            if (owner.IsLoading || value < 0) return;
            if (handler && Pk is IMemoryHT h) h.HandlingTrainerMemoryIntensity = (byte)value;
            else if (!handler && Pk is IMemoryOT o) o.OriginalTrainerMemoryIntensity = (byte)value;
            owner.Touch();
        }
    }

    public int Feeling
    {
        get => Pk switch
        {
            IMemoryHT h when handler => h.HandlingTrainerMemoryFeeling,
            IMemoryOT o when !handler => o.OriginalTrainerMemoryFeeling,
            _ => 0,
        };
        set
        {
            if (owner.IsLoading || value < 0) return;
            if (handler && Pk is IMemoryHT h) h.HandlingTrainerMemoryFeeling = (byte)value;
            else if (!handler && Pk is IMemoryOT o) o.OriginalTrainerMemoryFeeling = (byte)value;
            owner.Touch();
        }
    }

    public void Refresh() => OnPropertyChanged(string.Empty);
}
