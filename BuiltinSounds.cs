using System.Reflection;

namespace CameraWatch;

/// <summary>
/// 内置默认提示音（随 exe 打包的 mp3）。
/// 首次使用时释放到 %LOCALAPPDATA%\CameraWatch\ 以便用统一路径播放。
/// </summary>
internal static class BuiltinSounds
{
    public static string? OccupyPath { get; }
    public static string? ReleasePath { get; }

    static BuiltinSounds()
    {
        try
        {
            var dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CameraWatch");
            Directory.CreateDirectory(dir);

            OccupyPath = Extract(".occupy.mp3", Path.Combine(dir, "occupy.mp3"));
            ReleasePath = Extract(".release.mp3", Path.Combine(dir, "release.mp3"));
        }
        catch
        {
            // 释放失败时保持 null，调用方会退回控制台音调
        }
    }

    private static string? Extract(string nameSuffix, string target)
    {
        try
        {
            var assembly = Assembly.GetExecutingAssembly();
            var resourceName = Array.Find(assembly.GetManifestResourceNames(),
                n => n.EndsWith(nameSuffix, StringComparison.OrdinalIgnoreCase));
            if (resourceName is null) return null;

            using var stream = assembly.GetManifestResourceStream(resourceName);
            if (stream is null) return null;

            // 每次启动都覆盖，确保内置音与当前版本一致
            using (var file = File.Create(target))
                stream.CopyTo(file);

            return target;
        }
        catch
        {
            // 覆盖失败（例如被占用）时，若旧文件还在就直接用
            return File.Exists(target) ? target : null;
        }
    }
}
