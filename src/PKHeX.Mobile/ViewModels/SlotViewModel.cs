using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using PKHeX.Core;
using PKHeX.Mobile.Services;

namespace PKHeX.Mobile.ViewModels;

/// <summary>박스/파티의 한 칸</summary>
public sealed partial class SlotViewModel(int index) : ViewModelBase
{
    public int Index { get; } = index;
    public string Number => (Index + 1).ToString();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Sprite), nameof(ItemSprite), nameof(IsShiny), nameof(IsEmpty), nameof(IsFilled), nameof(Title), nameof(Subtitle), nameof(IsEgg))]
    private PKM? _entity;

    [ObservableProperty] private bool _isSelected;

    /// <summary>0 모름(검사 전/빈 칸), 1 적법, 2 부적법</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIllegal))]
    private int _legality;

    public bool IsIllegal => Legality == 2;
    public bool IsEmpty => Entity is null || Entity.Species == 0;
    public bool IsFilled => !IsEmpty;
    public bool IsEgg => Entity is { Species: not 0, IsEgg: true };
    public Bitmap? Sprite => Entity is { } pk ? SpriteProvider.GetPokemon(pk) : null;
    public Bitmap? ItemSprite => Entity is { Species: not 0 } pk ? SpriteProvider.GetItem(pk.HeldItem, pk.Context) : null;
    public bool IsShiny => Entity is { Species: not 0, IsEgg: false, IsShiny: true };

    public string Title
    {
        get
        {
            if (Entity is not { Species: not 0 } pk) return "";
            var species = pk.Species < GameInfo.Strings.specieslist.Length ? GameInfo.Strings.specieslist[pk.Species] : $"#{pk.Species}";
            if (pk.IsEgg) return $"{species}의 알";
            var name = pk.IsNicknamed ? $"{TrashEditorViewModel.Display(pk.Nickname, pk.Context)} ({species})" : species;
            return $"{name} Lv.{pk.CurrentLevel}";
        }
    }

    public string Subtitle
    {
        get
        {
            if (Entity is not { Species: not 0 } pk) return "";
            var s = GameInfo.Strings;
            var parts = new System.Collections.Generic.List<string>();
            if (pk.Format >= 3 && (int)pk.Nature < s.natures.Length) parts.Add(s.natures[(int)pk.Nature]);
            if (pk.Format >= 3 && pk.Ability > 0 && pk.Ability < s.abilitylist.Length) parts.Add(s.abilitylist[pk.Ability]);
            if (pk.HeldItem > 0)
            {
                var items = s.GetItemStrings(pk.Context);
                if (pk.HeldItem < items.Length) parts.Add(items[pk.HeldItem]);
            }
            parts.Add(pk.OriginalTrainerName);
            return string.Join(" · ", parts);
        }
    }
}
