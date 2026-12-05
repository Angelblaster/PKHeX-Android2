using System;
using System.Collections.Concurrent;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using PKHeX.Core;
using PKHeX.Drawing.PokeSprite;

namespace PKHeX.Mobile.Services;

/// <summary>
/// PKHeX 원본 스프라이트(68x56 'Big' 세트)를 리소스에서 읽어 캐시합니다.
/// 이름 규칙은 PKHeX.Drawing.PokeSprite 의 SpriteName 을 그대로 사용합니다.
/// </summary>
public static class SpriteProvider
{
    private const string Root = "avares://PKHeX.Mobile/Sprites/";
    private static readonly ConcurrentDictionary<string, Bitmap?> Cache = new();

    static SpriteProvider() => SpriteName.AllowShinySprite = true;

    private static Bitmap? Load(string path) => Cache.GetOrAdd(path, static p =>
    {
        var uri = new Uri(Root + p);
        if (!AssetLoader.Exists(uri))
            return null;
        using var s = AssetLoader.Open(uri);
        return new Bitmap(s);
    });

    // SpriteName 결과("_25_8") -> 파일명("a_25-8.png")
    private static string ToFile(char prefix, string resource) => $"pkm/{prefix}_" + resource[1..].Replace('_', '-') + ".png";

    public static Bitmap? GetPokemon(ushort species, byte form, byte gender, uint formArg, bool shiny, EntityContext context)
    {
        if (species == 0)
            return null;
        var name = SpriteName.GetResourceStringSprite(species, form, gender, formArg, context, shiny);
        return Load(ToFile('a', name))
               ?? (shiny ? Load(ToFile('b', name)) : null)
               ?? (shiny ? GetPokemon(species, form, gender, formArg, false, context) : null)
               ?? Load($"pkm/a_{species}.png")
               ?? Load("pkm/b_unknown.png");
    }

    public static Bitmap? GetPokemon(PKM pk)
    {
        if (pk.Species == 0)
            return null;
        if (pk.IsEgg)
            return Load(pk.Species == (ushort)Species.Manaphy ? "pkm/b_490-e.png" : "pkm/a_egg.png");
        uint formArg = pk is IFormArgument f ? f.FormArgument : 0;
        return GetPokemon(pk.Species, pk.Form, pk.Gender, formArg, pk.IsShiny, pk.Context);
    }

    public static Bitmap? GetItem(int item, EntityContext context)
    {
        if (item <= 0)
            return null;
        // 1~3세대 아이템 번호는 지금 번호와 달라서 4세대 이후 번호로 바꿔서 그림을 찾음
        if (context is EntityContext.Gen3 or EntityContext.Gen2)
        {
            item = context is EntityContext.Gen3 ? ItemConverter.GetItemFuture3((ushort)item) : ItemConverter.GetItemFuture2((byte)item);
            if (!ItemConverter.IsItemTransferable34((ushort)item))
                return Load("item/bitem_unk.png");
            context = EntityContext.Gen4;
        }
        else if (context is EntityContext.Gen1)
        {
            return null;
        }
        var lump = HeldItemLumpUtil.GetIsLump(item, context);
        return lump switch
        {
            HeldItemLumpImage.TechnicalMachine => Load("item/bitem_tm.png"),
            HeldItemLumpImage.TechnicalRecord => Load("item/bitem_tr.png"),
            _ => Load($"item/bitem_{item}.png") ?? Load("item/bitem_unk.png"),
        };
    }

    public static Bitmap? GetBall(byte ball) => Load($"ball/_ball{ball}.png");
    public static Bitmap? Egg => Load("pkm/a_egg.png");
    public static Bitmap? ShinyStar => Load("overlay/rare_icon_alt.png");
    public static Bitmap? ShinySquare => Load("overlay/rare_icon_alt_2.png");
    public static Bitmap? Alpha => Load("overlay/alpha.png");
    public static Bitmap? Valid => Load("overlay/valid.png");
    public static Bitmap? Warn => Load("overlay/warn.png");
}
