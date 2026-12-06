using System;
using System.IO;
using System.Text.Json;

namespace PKHeX.Mobile.Services;

/// <summary>앱 설정 (LiveHeX 접속 정보, 화면 테마 등)</summary>
public sealed class AppSettings
{
    public string LiveHexIP { get; set; } = "192.168.0.10";
    public int LiveHexPort { get; set; } = LiveHexService.DefaultPort;
    public bool LiveHexAutoReadBox { get; set; } = true;

    /// <summary>화면 테마: 0 시스템 따라가기, 1 라이트, 2 다크</summary>
    public int ThemeMode { get; set; }

    /// <summary>박스 칸에 부적법 표시(빨간 점)를 할지</summary>
    public bool ShowSlotLegality { get; set; } = true;

    /// <summary>PKHaX 모드 (제한 해제). 켤 때마다 경고를 보여 줘요.</summary>
    public bool HaX { get; set; }

    public static string DataDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PKHeX.Mobile2");

    private static string PathName => Path.Combine(DataDir, "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(PathName))
                return JsonSerializer.Deserialize(File.ReadAllText(PathName), AppSettingsJson.Default.AppSettings) ?? new();
        }
        catch (Exception) { /* 손상되면 기본값 */ }
        return new();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PathName)!);
            File.WriteAllText(PathName, JsonSerializer.Serialize(this, AppSettingsJson.Default.AppSettings));
        }
        catch (Exception) { /* 저장 실패는 무시 */ }
    }
}

[System.Text.Json.Serialization.JsonSerializable(typeof(AppSettings))]
internal sealed partial class AppSettingsJson : System.Text.Json.Serialization.JsonSerializerContext;
