using Windows.Devices.Enumeration;

namespace CameraWatch;

internal sealed record CameraDeviceInfo(string Id, string Name)
{
    public override string ToString() => Name;
}

internal static class CameraDeviceHelper
{
    /// <summary>
    /// 枚举所有视频采集设备。
    /// WinRT 的异步调用放到线程池执行，避免在 STA 线程上阻塞导致死锁。
    /// </summary>
    public static IReadOnlyList<CameraDeviceInfo> GetAllCameras()
    {
        return Task.Run(async () =>
        {
            var devices = await DeviceInformation.FindAllAsync(DeviceClass.VideoCapture);
            return devices
                .Select(d => new CameraDeviceInfo(d.Id, d.Name))
                .ToList();
        }).GetAwaiter().GetResult();
    }
}
