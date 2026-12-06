using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PKHeX.Core;

namespace PKHeX.Mobile.ViewModels;

/// <summary>특수 문자를 고칠 이름 칸</summary>
public enum NameField { Nickname, OriginalTrainer, Handler }

/// <summary>
/// 특수 문자 · 숨은 바이트(트래시) 편집 — PC판에서 이름 칸을 Ctrl+클릭하면 뜨는 창과 같은 기능.
/// 이름 문자열, 세대별 특수 문자, 버퍼 바이트(16진), 트래시 레이어(다른 종·언어 이름) 적용·삭제.
/// </summary>
public sealed partial class TrashEditorViewModel : ViewModelBase
{
    private readonly PKM _pk;
    private readonly NameField _field;
    private readonly byte[] _raw;
    private bool _editing;

    public event Action? Closed;
    /// <summary>저장했을 때 (바이트는 이미 포켓몬에 들어간 상태)</summary>
    public event Action<NameField>? Saved;

    public TrashEditorViewModel(PKM pk, NameField field)
    {
        _pk = pk;
        _field = field;
        _raw = GetTrash(pk, field).ToArray();
        Title = field switch
        {
            NameField.Nickname => "특수 문자 · 닉네임",
            NameField.OriginalTrainer => "특수 문자 · 어버이 이름",
            _ => "특수 문자 · 소유자 이름",
        };
        MaxLength = field == NameField.Nickname ? pk.MaxStringLengthNickname : pk.MaxStringLengthTrainer;
        Context = pk.Context;
        Generation = pk.Format;

        SpecialChars = GetChars(pk.Context).ToArray().Select(c => new SpecialCharItem(Display(((char)c).ToString(), Context), CharName(c, Context))).ToArray();
        Bytes = new ObservableCollection<ByteCell>(Enumerable.Select(_raw, (b, i) => new ByteCell(this, i, b)));

        SpeciesList = GameInfo.Sources.SpeciesDataSource; // 다른 종 이름도 쓸 수 있게 (PC판과 같음)
        LayerSpecies = SpeciesList.FirstOrDefault(z => z.Value == pk.Species);
        LayerGeneration = pk.Format;
        RefreshLanguages();
        LayerLanguage = LanguageList.FirstOrDefault(z => z.Value == pk.Language) ?? LanguageList.FirstOrDefault();

        _text = Display(GetString(), Context);
    }

    public string Title { get; }
    public int MaxLength { get; }
    public EntityContext Context { get; }
    public byte Generation { get; }
    public string BufferInfo => $"버퍼 {_raw.Length}바이트 · 최대 {MaxLength}글자";

    // ───────── 문자열 ─────────
    private string _text;
    public string Text
    {
        get => _text;
        set
        {
            if (value == _text) return;
            if (value.Length > MaxLength) value = value[..MaxLength];
            _text = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(TextLengthInfo));
            if (_editing) return;
            // 글자 → 바이트 (글자가 차지한 부분만 덮고, 뒤쪽 트래시는 그대로)
            _editing = true;
            var data = Encode(Raw(value, Context));
            data.AsSpan(0, Math.Min(data.Length, _raw.Length)).CopyTo(_raw);
            RefreshBytes();
            _editing = false;
        }
    }

    public string TextLengthInfo => $"{_text.Length} / {MaxLength}";

    // ───────── 특수 문자 ─────────
    public IReadOnlyList<SpecialCharItem> SpecialChars { get; }
    public bool HasSpecialChars => SpecialChars.Count != 0;
    /// <summary>5~7세대: ①~⑦ · ⑾~⒄ 는 얼굴·화살표·Zz 기호 자리예요</summary>
    public bool ShowFaceNote => HasSpecialChars && Context is EntityContext.Gen5 or EntityContext.Gen6 or EntityContext.Gen7 or EntityContext.Gen7b;
    public string FaceNote => Context is EntityContext.Gen7 or EntityContext.Gen7b
        ? "①웃음 ②화남 ③슬픔 ④보통 ⑤↗ ⑥↘ ⑦Zz · ⑾~⒄ 는 같은 순서의 반각이에요. 게임 안에선 그림 문자로 보여요."
        : "①보통 ②웃음 ③슬픔 ④화남 ⑤↗ ⑥↘ ⑦Zz · ⑾~⒄ 는 같은 순서의 반각이에요. 게임 안에선 그림 문자로 보여요.";

    [RelayCommand]
    private void InsertChar(SpecialCharItem? c)
    {
        if (c is null || Text.Length >= MaxLength) return;
        Text += c.Glyph;
    }

    // ───────── 바이트 ─────────
    public ObservableCollection<ByteCell> Bytes { get; }

    internal void OnByteEdited(int index, byte value)
    {
        if (_editing) return;
        _editing = true;
        _raw[index] = value;
        _text = Display(GetString(), Context);
        OnPropertyChanged(nameof(Text));
        OnPropertyChanged(nameof(TextLengthInfo));
        _editing = false;
    }

    private void RefreshBytes()
    {
        for (int i = 0; i < _raw.Length; i++)
            Bytes[i].Load(_raw[i]);
    }

    // ───────── 트래시 레이어 ─────────
    public IReadOnlyList<ComboItem> SpeciesList { get; }
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LayerPreview))]
    private ComboItem? _layerSpecies;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LayerPreview))]
    private ComboItem? _layerLanguage;

    private IReadOnlyList<ComboItem> _languageList = [];
    public IReadOnlyList<ComboItem> LanguageList { get => _languageList; private set => SetProperty(ref _languageList, value); }

    private long _layerGeneration;
    public long LayerGeneration
    {
        get => _layerGeneration;
        set
        {
            var v = Math.Clamp(value, 1, Latest.Generation);
            if (v == _layerGeneration) return;
            _layerGeneration = v;
            OnPropertyChanged();
            if (_languageList.Count != 0) RefreshLanguages();
            OnPropertyChanged(nameof(LayerPreview));
        }
    }

    private void RefreshLanguages()
    {
        var keep = LayerLanguage?.Value;
        LanguageList = GameInfo.LanguageDataSource((byte)_layerGeneration, Context);
        LayerLanguage = LanguageList.FirstOrDefault(z => z.Value == keep) ?? LanguageList.FirstOrDefault();
    }

    private string GetLayerString()
    {
        var species = (ushort)(LayerSpecies?.Value ?? _pk.Species);
        var language = LayerLanguage?.Value ?? _pk.Language;
        var text = SpeciesName.GetSpeciesNameGeneration(species, language, (byte)_layerGeneration);
        return string.IsNullOrEmpty(text) ? LayerSpecies?.Text ?? "" : text;
    }

    /// <summary>적용될 레이어 문자열과 바이트 미리보기</summary>
    public string LayerPreview
    {
        get
        {
            var text = GetLayerString();
            var data = Encode(text);
            return $"{Display(text, Context)} = {string.Join(' ', data.Select(z => z.ToString("X2")))}";
        }
    }

    [RelayCommand]
    private void ApplyTrash()
    {
        var data = Encode(GetLayerString());
        var current = Encode(Raw(Text, Context));
        if (data.Length <= current.Length)
        {
            Message = $"지금 이름이 이 레이어를 다 덮어서 적용할 부분이 없어요. (이름 {current.Length}바이트 · 레이어 {data.Length}바이트)";
            return;
        }
        if (data.Length > _raw.Length)
        {
            Message = "이 레이어는 버퍼보다 길어서 넣을 수 없어요.";
            return;
        }
        for (int i = current.Length; i < data.Length; i++)
            _raw[i] = data[i];
        RefreshBytes();
        Message = $"이름 뒤 {data.Length - current.Length}바이트에 레이어를 넣었어요.";
    }

    [RelayCommand]
    private void ClearTrash()
    {
        var current = Encode(Raw(Text, Context));
        for (int i = current.Length; i < _raw.Length; i++)
            _raw[i] = 0;
        RefreshBytes();
        Message = "이름 뒤 숨은 바이트를 모두 0 으로 지웠어요.";
    }

    [ObservableProperty] private string? _message;

    // ───────── 저장 / 닫기 ─────────
    [RelayCommand]
    private void Save()
    {
        _raw.CopyTo(GetTrash(_pk, _field));
        Saved?.Invoke(_field);
        Closed?.Invoke();
    }

    [RelayCommand]
    private void Close() => Closed?.Invoke();

    // ───────── 도우미 ─────────
    private static Span<byte> GetTrash(PKM pk, NameField field) => field switch
    {
        NameField.Nickname => pk.NicknameTrash,
        NameField.OriginalTrainer => pk.OriginalTrainerTrash,
        _ => pk.HandlingTrainerTrash,
    };

    private IStringConverter Converter => _pk;
    private string GetString() => Converter.GetString(_raw);

    private byte[] Encode(string text)
    {
        Span<byte> temp = stackalloc byte[_raw.Length];
        var written = Converter.SetString(temp, text, text.Length, StringConverterOption.None);
        return temp[..written].ToArray();
    }

    internal static ReadOnlySpan<ushort> GetChars(EntityContext context) => context switch
    {
        EntityContext.Gen5 => SpecialCharsGen5,
        EntityContext.Gen6 or EntityContext.Gen7 or EntityContext.Gen7b => SpecialCharsGen67,
        _ when !context.IsEraPreSwitch => SpecialCharsGen8,
        _ => [],
    };

    // 5~7세대는 게임 내부 코드(5세대 0x2460~, 6·7세대 0xE081~)로 들어 있어서 그대로는 안 보이거나 깨져요.
    // 화면에서는 기호(♂ ★ ♪ …)로 보여 주고, 얼굴·화살표·Zz 는 5세대 표기(①…⒄)로 보여 줘요. 저장할 땐 원래 코드로 되돌려요.
    private const char Gen5Base = '①';
    private const char Gen67Base = '';
    private const int SymbolStart = 7;   // × 부터
    private const int SymbolEnd = 0x1D;  // ☃ 까지
    private static readonly char[] Symbols =
        ['×', '÷', '\0', '\0', '\0', '…', '♂', '♀', '♠', '♣', '♥', '♦', '★', '◎', '○', '□', '△', '◇', '♪', '☀', '☁', '☂', '☃'];

    public static string Display(string raw, EntityContext context)
    {
        bool g5 = context == EntityContext.Gen5;
        bool g67 = context is EntityContext.Gen6 or EntityContext.Gen7 or EntityContext.Gen7b;
        if (!g5 && !g67) return raw;
        var baseChar = g5 ? Gen5Base : Gen67Base;
        var chars = raw.ToCharArray();
        for (int i = 0; i < chars.Length; i++)
        {
            int k = chars[i] - baseChar;
            if (k is < 0 or > 0x24) continue;
            if (k is >= SymbolStart and <= SymbolEnd && Symbols[k - SymbolStart] != '\0')
                chars[i] = Symbols[k - SymbolStart];
            else
                chars[i] = (char)(Gen5Base + k);
        }
        return new string(chars);
    }

    public static string Raw(string display, EntityContext context)
    {
        bool g5 = context == EntityContext.Gen5;
        bool g67 = context is EntityContext.Gen6 or EntityContext.Gen7 or EntityContext.Gen7b;
        if (!g5 && !g67) return display;
        var baseChar = g5 ? Gen5Base : Gen67Base;
        var chars = display.ToCharArray();
        for (int i = 0; i < chars.Length; i++)
        {
            var c = chars[i];
            int s = Array.IndexOf(Symbols, c);
            if (s >= 0 && c != '\0')
                chars[i] = (char)(baseChar + SymbolStart + s);
            else if (c - Gen5Base is >= 0 and <= 0x24)
                chars[i] = (char)(baseChar + (c - Gen5Base));
        }
        return new string(chars);
    }

    private static string CharName(ushort c, EntityContext context)
    {
        bool g8 = !context.IsEraPreSwitch;
        if (g8) return "";
        int k = c - (context == EntityContext.Gen5 ? Gen5Base : Gen67Base);
        bool gen7 = context is EntityContext.Gen7 or EntityContext.Gen7b;
        return k switch
        {
            0 or 0x1E => (gen7 ? "웃음" : "보통") + (k == 0 ? "" : " (반각)"),
            1 or 0x1F => (gen7 ? "화남" : "웃음") + (k == 1 ? "" : " (반각)"),
            2 or 0x20 => "슬픔" + (k == 2 ? "" : " (반각)"),
            3 or 0x21 => (gen7 ? "보통" : "화남") + (k == 3 ? "" : " (반각)"),
            4 or 0x22 => "↗ 화살표" + (k == 4 ? "" : " (반각)"),
            5 or 0x23 => "↘ 화살표" + (k == 5 ? "" : " (반각)"),
            6 or 0x24 => "Zz" + (k == 6 ? "" : " (반각)"),
            _ => "",
        };
    }

    // 원본 PKHeX(Text.cs)와 같은 목록
    private static ReadOnlySpan<ushort> SpecialCharsGen5 =>
    [
        0x2460, 0x2461, 0x2462, 0x2463, 0x2464, 0x2465, 0x2466, 0x2467, 0x2468,
        0x246C, 0x246D, 0x246E, 0x246F, 0x2470, 0x2471, 0x2472, 0x2473, 0x2474, 0x2475,
        0x2476, 0x2477, 0x2478, 0x2479, 0x247A, 0x247B, 0x247C, 0x247D,
        0x247E, 0x247F, 0x2480, 0x2481, 0x2482, 0x2483, 0x2484,
    ];

    private static ReadOnlySpan<ushort> SpecialCharsGen67 =>
    [
        0xE081, 0xE082, 0xE083, 0xE084, 0xE085, 0xE086, 0xE087, 0xE088, 0xE089,
        0xE08D, 0xE08E, 0xE08F, 0xE090, 0xE091, 0xE092, 0xE093, 0xE094, 0xE095, 0xE096,
        0xE097, 0xE098, 0xE099, 0xE09A, 0xE09B, 0xE09C, 0xE09D, 0xE09E,
        0xE09F, 0xE0A0, 0xE0A1, 0xE0A2, 0xE0A3, 0xE0A4, 0xE0A5,
    ];

    private static ReadOnlySpan<ushort> SpecialCharsGen8 =>
    [
        '…', '♂', '♀', '♠', '♣', '♥', '♦', '★', '◎', '○', '□', '△', '◇', '♪', '☀', '☁', '☂', '☃',
    ];
}

public sealed record SpecialCharItem(string Glyph, string Name)
{
    public bool HasName => Name.Length != 0;
}

/// <summary>바이트 한 칸 (16진 두 자리)</summary>
public sealed partial class ByteCell : ObservableObject
{
    private readonly TrashEditorViewModel _owner;
    public int Index { get; }
    public string Label => $"${Index:X2}";

    public ByteCell(TrashEditorViewModel owner, int index, byte value)
    {
        _owner = owner;
        Index = index;
        _value = value;
    }

    private byte _value;
    public byte Value => _value;

    public string Hex
    {
        get => _value.ToString("X2");
        set
        {
            if (!byte.TryParse(value?.Trim(), System.Globalization.NumberStyles.HexNumber, null, out var b))
            {
                OnPropertyChanged(); // 잘못 넣으면 원래 값으로
                return;
            }
            if (b == _value) return;
            _value = b;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsZero));
            _owner.OnByteEdited(Index, b);
        }
    }

    public bool IsZero => _value == 0;

    internal void Load(byte b)
    {
        if (b == _value) return;
        _value = b;
        OnPropertyChanged(nameof(Hex));
        OnPropertyChanged(nameof(IsZero));
    }
}
