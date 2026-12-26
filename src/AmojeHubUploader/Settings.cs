using System.Text.Encodings.Web;
using System.Text.Json;

namespace AmojeHubUploader.App;

internal sealed class AppSettings
{
    public string? LastInputDir { get; set; }
    public string? LastInputPath { get; set; }
    public string? LastItemListPath { get; set; }
    public string? OutputFolder { get; set; }
    public string Prefix { get; set; } = "아모제";
    public bool UseXlsx { get; set; }
    /// <summary>사용자가 직접 지정한 선마감일 목록 (yyyy-MM-dd).</summary>
    public List<string> EarlyClosingDates { get; set; } = new();
    /// <summary>식자재 매입 업로드: 마지막 품목리스트 파일 경로.</summary>
    public string? PurchaseSourcePath { get; set; }
    /// <summary>식자재 매입 업로드: 마지막 관리처코드 파일 경로.</summary>
    public string? DealerCodePath { get; set; }
    /// <summary>식자재 매입 업로드: 출력 폴더.</summary>
    public string? PurchaseOutputFolder { get; set; }
}

internal static class AppSettingsStore
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static string DataDir
    {
        get
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AmojeHubUploader");
            Directory.CreateDirectory(dir);
            return dir;
        }
    }

    public static string SettingsPath => Path.Combine(DataDir, "settings.json");
    public static string CustomerMapPath => Path.Combine(DataDir, "customers.json");
    public static string PurchaseConfigPath => Path.Combine(DataDir, "purchase_upload.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(SettingsPath))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(SettingsPath)) ?? new AppSettings();
        }
        catch { /* 손상된 설정은 무시하고 기본값 사용 */ }
        return new AppSettings();
    }

    public static void Save(AppSettings s)
    {
        try
        {
            File.WriteAllText(SettingsPath, JsonSerializer.Serialize(s, JsonOpts));
        }
        catch { /* 설정 저장 실패는 무시 */ }
    }
}
