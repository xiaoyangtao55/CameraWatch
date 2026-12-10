namespace CameraWatch;

/// <summary>
/// 摄像头活动日志：把占用/释放等事件追加写入 %LOCALAPPDATA%\CameraWatch\camera.log。
/// </summary>
internal static class CameraLogger
{
    private static readonly object Gate = new();

    public static string LogPath { get; } = Path.Combine(AppConfig.DirectoryPath, "camera.log");

    public static void Log(string message)
    {
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(AppConfig.DirectoryPath);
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
