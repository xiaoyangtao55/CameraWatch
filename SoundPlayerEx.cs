using NAudio.Wave;

namespace CameraWatch;

/// <summary>
/// 播放任意本地音频文件（mp3 / wav 等，交由 Media Foundation / ACM 解码）。
/// 每次播放保留引用、播放结束后自动释放，避免被 GC 回收导致中断。
/// </summary>
internal static class SoundPlayerEx
{
    private static readonly List<(WaveOutEvent Output, AudioFileReader Reader)> Playing = new();
    private static readonly object Gate = new();

    /// <summary>尝试播放指定文件；文件不可用时返回 false（调用方回退到内置音调）。</summary>
    public static bool TryPlayFile(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return false;

        try
        {
            var reader = new AudioFileReader(path);
            var output = new WaveOutEvent();
            output.Init(reader);
            output.PlaybackStopped += (_, _) =>
            {
                lock (Gate)
                    Playing.RemoveAll(p => ReferenceEquals(p.Output, output));
                try { output.Dispose(); } catch { }
                try { reader.Dispose(); } catch { }
            };

            lock (Gate)
                Playing.Add((output, reader));

            output.Play();
            return true;
        }
        catch
        {
            return false;
        }
    }
}
