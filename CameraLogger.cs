namespace CameraWatch;

/// <summary>
/// 摄像头活动日志：把占用/释放等事件追加写入 %LOCALAPPDATA%\CameraWatch\camera.log。
/// </summary>
internal static class CameraLogger
{
    private static readonly object Gate = new();

    // 日志超过 2MB 就清空重记
    private const long MaxBytes = 2 * 1024 * 1024;

    public static string LogPath { get; } = Path.Combine(AppConfig.DirectoryPath, "camera.log");

    public static void Log(string message)
    {
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(AppConfig.DirectoryPath);

                try
                {
                    var file = new FileInfo(LogPath);
                    if (file.Exists && file.Length > MaxBytes)
                        File.WriteAllText(LogPath, ""); // 超过 2MB，清空重新记录
                }
                catch
                {
                    // 检查/清空失败就继续追加
                }

                var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {message}{Environment.NewLine}";
                File.AppendAllText(LogPath, line);
            }
        }
        catch
        {
            // 日志失败不影响主流程
        }
    }
}
