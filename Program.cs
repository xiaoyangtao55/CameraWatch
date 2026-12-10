using System.Threading;
using Windows.Win32;

namespace CameraWatch;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        // 单实例：避免重复运行导致多个托盘图标、重复提醒
        using var mutex = new Mutex(true, @"Local\CameraWatch.SingleInstance", out var createdNew);
        if (!createdNew)
        {
            MessageBox.Show("CameraWatch 已经在运行了。", "CameraWatch",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        var config = AppConfig.Load();

        // 首次运行或配置里的设备已失效时，让用户选一个摄像头
        if (string.IsNullOrWhiteSpace(config.DeviceId) || !config.HasValidDevice())
        {
            if (!CameraPickerForm.TryPickCamera(out var device) || device is null)
                return; // 用户取消，直接退出

            config.DeviceId = device.Id;
            config.DeviceName = device.Name;
            config.Save();
        }

        // 若已开启开机自启，启动时刷新注册表路径，避免 exe 被移动后失效
        if (AutoStart.IsEnabled())
            AutoStart.SetEnabled(true);

        // 摄像头活动监控依赖 Media Foundation，须在使用前后成对初始化/关闭
        PInvoke.MFStartup(PInvoke.MF_VERSION, 0);
        try
        {
            using var app = new TrayApp(config);
            Application.Run(app);
        }
        finally
        {
            PInvoke.MFShutdown();
        }
    }
}
