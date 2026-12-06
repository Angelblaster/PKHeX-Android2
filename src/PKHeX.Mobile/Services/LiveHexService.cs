using System;
using System.Linq;
using PKHeX.Core;
using PKHeX.Core.Injection;

namespace PKHeX.Mobile.Services;

/// <summary>
/// santacrab2/PKHeX-Plugins 의 LiveHeX(sys-botbase) 를 모바일용으로 감싼 서비스.
/// PC판 LiveHexUI 의 연결 검증 흐름을 그대로 따릅니다. (USB-botbase 는 안드로이드에서 미지원)
/// </summary>
public sealed class LiveHexService
{
    public const int DefaultPort = 6000;

    private PokeSysBotMini? _bot;
    public bool Connected => _bot?.Connected == true;
    public LiveHeXVersion Version => _bot?.Version ?? LiveHeXVersion.Unknown;
    public string GameName { get; private set; } = "";
    public string GameVersion { get; private set; } = "";

    /// <summary>스위치 타이틀 ID → 빈 세이브를 만들 때 쓸 게임 버전</summary>
    private static GameVersion? GetVersionFromTitle(string titleId) => titleId.Trim().ToUpperInvariant() switch
    {
        "010003F003A34000" => Core.GameVersion.GP,
        "0100187003A36000" => Core.GameVersion.GE,
        "0100ABF008968000" => Core.GameVersion.SW,
        "01008DB008C2C000" => Core.GameVersion.SH,
        "0100000011D90000" => Core.GameVersion.BD,
        "010018E011D92000" => Core.GameVersion.SP,
        "01001F5010DFA000" => Core.GameVersion.PLA,
        "0100A3D008C5C000" => Core.GameVersion.SL,
        "01008F6008C5E000" => Core.GameVersion.VL,
        "0100F43008C44000" => Core.GameVersion.ZA,
        "0100554023408000" or "0100EB702342C000" or "01004B3023412000" or "01007F8023416000" or "010092302342A000" or "01006FA0233F8000" => Core.GameVersion.FR,
        "010034D02340E000" or "01002B5023434000" or "010087C02342E000" or "0100FD6023430000" or "01005C7023432000" or "0100F1E0233FA000" => Core.GameVersion.LG,
        _ => null,
    };

    /// <summary>
    /// 연결하고 게임/버전을 검증합니다. 세이브가 없거나 다른 게임이면 감지된 게임의 빈 세이브를 만들어 돌려줍니다.
    /// </summary>
    public SaveFile Connect(string ip, int port, SaveFile? current)
    {
        Disconnect();

        // 3DS(NTR) 는 세이브 종류로만 판별 가능
        if (current is not null && !RamOffsets.IsSwitchTitle(current))
            return ConnectNTR(ip, port, current);

        var com = RamOffsets.GetCommunicator(current ?? BlankSaveFile.Get(Core.GameVersion.SL), InjectorCommunicationType.SocketNetwork);
        com.IP = ip;
        com.Port = port;
        com.Connect();
        if (!com.Connected || com is not ICommunicatorNX nx)
            throw new InvalidOperationException("스위치에 연결하지 못했어요. IP 주소와 sys-botbase 실행 여부를 확인해 주세요.");

        try
        {
            var botbase = nx.GetBotbaseVersion();
            if (!System.Version.TryParse(botbase.Trim(), out var bv) || bv < InjectionBase.BotbaseVersion)
                throw new InvalidOperationException($"sys-botbase 버전이 맞지 않아요. {InjectionBase.BotbaseVersion} 이상이 필요해요. (현재: {botbase.Trim()})");

            var titleId = nx.GetTitleID().Trim();
            GameName = nx.GetGameInfo("name").Trim();
            GameVersion = nx.GetGameInfo("version").Trim();

            var sav = current;
            if (sav is null || !InjectionBase.SaveCompatibleWithTitle(sav, titleId))
            {
                var ver = GetVersionFromTitle(titleId)
                          ?? throw new InvalidOperationException($"지원하지 않는 게임이에요. ({GameName} / {titleId})");
                sav = BlankSaveFile.Get(ver, "PKHeX", LanguageID.Korean);
            }

            var lv = InjectionBase.GetVersionFromTitle(titleId, GameVersion);
            if (lv is LiveHeXVersion.Unknown)
            {
                var valid = RamOffsets.GetValidVersions(sav);
                throw new InvalidOperationException($"지원하지 않는 게임 버전이에요. 감지: {GameVersion}\n지원 범위: {valid[0]} ~ {valid[^1]}");
            }

            var bot = new PokeSysBotMini(lv, nx);
            var data = bot.ReadSlot(0, 0);
            if (lv is >= LiveHeXVersion.ZA_v101 and <= LiveHeXVersion.ZA_v202 && data.Length > 344)
                data = data[..344];
            var pk = sav.GetDecryptedPKM(data.ToArray());
            if (!IsValidSlot(pk))
            {
                var found = DetectInterference(nx);
                if (found.Length != 0)
                    throw new InvalidOperationException($"{string.Join(", ", found)} 이(가) 실행 중이라 메모리 주소가 어긋났어요.\n홈브류에서 종료하거나 끄고 스위치를 재부팅한 뒤 다시 접속해 주세요.");
                throw new InvalidOperationException("박스 데이터를 읽지 못했어요.\n" + InterferenceHint);
            }

            _bot = bot;
            TryReadTrainer(sav);
            return sav;
        }
        catch
        {
            com.Disconnect();
            throw;
        }
    }

    private SaveFile ConnectNTR(string ip, int port, SaveFile sav)
    {
        var com = RamOffsets.GetCommunicator(sav, InjectorCommunicationType.SocketNetwork);
        com.IP = ip;
        com.Port = port;
        com.Connect();
        if (!com.Connected)
            throw new InvalidOperationException("3DS(NTR)에 연결하지 못했어요.");
        foreach (var v in RamOffsets.GetValidVersions(sav).Reverse())
        {
            var bot = new PokeSysBotMini(v, com);
            var pk = sav.GetDecryptedPKM(bot.ReadSlot(0, 0).ToArray());
            if (!IsValidSlot(pk))
                continue;
            _bot = bot;
            GameName = PKHeXRuntime.GetVersionName(sav.Version);
            GameVersion = v.ToString();
            return sav;
        }
        com.Disconnect();
        throw new InvalidOperationException("호환되는 게임 버전을 찾지 못했어요.");
    }

    public const string InterferenceHint = "SaltyNX · Tesla 오버레이 · 치트(dmnt) 같은 홈브류가 켜져 있으면 LiveHeX 가 잘 안 돼요. 끄고 게임을 다시 실행해 보세요.";

    /// <summary>LiveHeX 와 충돌하는 상주 프로그램 감지 (PC판은 Tesla/dmnt 만 검사 → SaltyNX 추가)</summary>
    private static string[] DetectInterference(ICommunicatorNX nx)
    {
        (ulong Id, string Name)[] known =
        [
            (0x0000000000534C56, "SaltyNX"),
            (0x420000000007E51A, "Tesla 오버레이(ovlloader)"),
            (0x010000000000000D, "dmnt(치트)"),
        ];
        var list = new System.Collections.Generic.List<string>();
        foreach (var (id, name) in known)
        {
            try
            {
                if (nx.IsProgramRunning(id))
                    list.Add(name);
            }
            catch
            {
                // 검사 실패는 무시
            }
        }
        return [.. list];
    }

    private static bool IsValidSlot(PKM pk) => pk.Species <= pk.MaxSpeciesID && pk.ChecksumValid &&
        pk is { Species: 0, EncryptionConstant: 0 } or { Species: not 0, Language: not (int)LanguageID.None and not (int)LanguageID.UNUSED_6 };

    private void TryReadTrainer(SaveFile sav)
    {
        if (_bot is null)
            return;
        try
        {
            Span<byte> dest;
            Func<PokeSysBotMini, byte[]?> read;
            switch (sav)
            {
                case ISaveBlock8SWSH s8: dest = s8.MyStatus.Data; read = LPBasic.GetTrainerData; break;
                case ISaveBlock7Main s7: dest = s7.MyStatus.Data; read = LPBasic.GetTrainerData; break;
                case ISaveBlock6Main s6: dest = s6.Status.Data; read = LPBasic.GetTrainerData; break;
                case SAV7b lgpe: dest = lgpe.Blocks.Status.Data; read = LPLGPE.GetTrainerData; break;
                case SAV8BS bdsp: dest = bdsp.MyStatus.Data; read = LPBDSP.GetTrainerData; break;
                case SAV8LA la: dest = la.MyStatus.Data; read = LPPointer.GetTrainerDataLA; break;
                case SAV9SV sv: dest = sv.MyStatus.Data; read = LPPointer.GetTrainerDataSV; break;
                case SAV9ZA za: dest = za.MyStatus.Data; read = LPPointer.GetTrainerDataZA; break;
                default: return;
            }
            var data = read(_bot);
            if (data is { Length: > 0 })
                data.AsSpan(0, Math.Min(data.Length, dest.Length)).CopyTo(dest);
        }
        catch
        {
            // 트레이너 정보는 부가 기능이라 실패해도 무시
        }
    }

    private PokeSysBotMini Bot => _bot ?? throw new InvalidOperationException("먼저 접속해 주세요.");

    public PKM ReadSlot(SaveFile sav, int box, int slot)
    {
        var data = Bot.ReadSlot(box, slot);
        var pk = sav.GetDecryptedPKM(data.ToArray());
        return pk;
    }

    public void WriteSlot(SaveFile sav, PKM pk, int box, int slot)
    {
        var converted = EntityConverter.ConvertToType(pk, sav.PKMType, out var result);
        if (converted is null)
            throw new InvalidOperationException($"이 게임 형식으로 변환할 수 없어요. ({result})");
        sav.AdaptToSaveFile(converted);
        var data = new byte[sav.SIZE_BOXSLOT];
        if (sav.SIZE_BOXSLOT >= converted.SIZE_PARTY)
            converted.WriteEncryptedDataParty(data);
        else
            converted.WriteEncryptedDataStored(data);
        Bot.SendSlot(data, box, slot);
    }

    public void ReadBox(SaveFile sav, int box)
    {
        var len = sav.BoxSlotCount * (RamOffsets.GetSlotSize(Bot.Version) + RamOffsets.GetGapSize(Bot.Version));
        var data = Bot.ReadBox(box, len);
        if (data.Length == 0)
            throw new InvalidOperationException("박스를 읽지 못했어요.\n" + InterferenceHint);
        sav.SetBoxBinary(data, box);
    }

    public void WriteBox(SaveFile sav, int box) => Bot.SendBox(sav.GetBoxBinary(box), box);

    // ───────── 게임 데이터 블록 (가방·도감) ─────────
    // PKHeX-Plugins 의 블록 표시 이름. PC판 LiveHeX '블록 편집'과 같은 이름을 씀.
    public string[] ItemBlocks => _bot?.Injector switch
    {
        LPFRLG => ["Inventory"],
        LPLGPE or null => [],
        _ => ["Items"],
    };

    public string[] DexBlocks => _bot?.Injector switch
    {
        LPFRLG => ["Pokédex"],
        LPBasic => ["Pokedex Base", "Pokedex Armor", "Pokedex Crown"],
        LPPointer => ["Pokedex"],
        _ => [],
    };

    /// <summary>스위치 RAM → 세이브 블록. 하나라도 실패하면 false.</summary>
    public bool ReadBlocks(SaveFile sav, string[] names)
    {
        if (names.Length == 0) return false;
        foreach (var name in names)
        {
            try
            {
                if (!Bot.Injector.ReadBlockFromString(Bot, sav, name, out _))
                    return false;
            }
            catch (Exception)
            {
                return false; // 이 게임/버전에 없는 블록
            }
        }
        return true;
    }

    /// <summary>세이브 블록 → 스위치 RAM. (반드시 같은 연결에서 먼저 읽은 블록만 쓸 것)</summary>
    public void WriteBlocks(SaveFile sav, string[] names)
    {
        foreach (var name in names)
        {
            if (Bot.Injector is LPBDSP)
            {
                // BDSP 는 세이브의 해당 속성(IDataIndirect) 데이터를 그대로 보냄 (PC판과 동일)
                var obj = sav.GetType().GetProperty(name)?.GetValue(sav)
                          ?? throw new InvalidOperationException($"{name} 블록을 찾지 못했어요.");
                var data = obj is IDataIndirect d ? d.Data.ToArray() : throw new InvalidOperationException($"{name} 블록 형식이 달라요.");
                Bot.Injector.WriteBlockFromString(Bot, name, data, obj);
            }
            else
            {
                Bot.Injector.WriteBlocksFromSAV(Bot, name, sav);
            }
        }
    }

    public void Disconnect()
    {
        try { _bot?.com.Disconnect(); }
        catch { /* 이미 끊긴 경우 */ }
        _bot = null;
    }
}
