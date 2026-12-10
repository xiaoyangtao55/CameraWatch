using System.Text.Json;

namespace CameraWatch;

/// <summary>
/// 用户配置，保存在 %LOCALAPPDATA%\CameraWatch\config.json
/// </summary>
internal sealed class AppConfig
{
    /// <summary>要监控的摄像头设备接口 ID（来自 DeviceInformation.Id）。</summary>
    public string DeviceId { get; set; } = "";

    /// <summary>设备友好名称，仅用于界面显示。</summary>
    public string DeviceName { get; set; } = "";

    /// <summary>自定义「占用」提示音路径（支持 mp3/wav）；留空则用内置音调。</summary>
    public string? OccupySound { get; set; }

    /// <summary>自定义「释放」提示音路径（支持 mp3/wav）；留空则用内置音调。</summary>
    public string? ReleaseSound { get; set; }

    /// <summary>两次提醒之间的最小间隔秒数，避免设备反复开关流导致连续响。</summary>
    public int CooldownSeconds { get; set; } = 5;

    private static string Dir =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CameraWatch");

    /// <summary>配置/日志所在目录。</summary>
    public static string DirectoryPath => Dir;

    private static string FilePath => Path.Combine(Dir, "config.json");

    public static AppConfig Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<AppConfig>(File.ReadAllText(FilePath)) ?? new AppConfig();
        }
        catch
        {
            // 配置损坏时回退到默认，不阻断启动
        }
        return new AppConfig();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllText(FilePath,
                JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch
        {
            // 保存失败不致命
        }
    }

    public bool HasValidDevice() => !string.IsNullOrWhiteSpace(DeviceId);
}
