using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Media.MediaFoundation;

namespace CameraWatch;

/// <summary>
/// 基于 Media Foundation 的摄像头活动监控。
/// 监控单个指定设备，在其被占用/释放状态发生「变化」时触发 <see cref="UsageChanged"/>。
/// </summary>
internal sealed class CameraActivityMonitor : IDisposable
{
    private readonly SensorActivityCallback _callback;
    private IMFSensorActivityMonitor? _monitor;
    private bool _started;

    /// <summary>参数：是否占用、占用进程 PID（无占用时为 null）。</summary>
    public event Action<bool, uint?>? UsageChanged
    {
        add => _callback.UsageChanged += value;
        remove => _callback.UsageChanged -= value;
    }

    public CameraActivityMonitor(string deviceId)
    {
        _callback = new SensorActivityCallback(deviceId);
    }

    public void Start()
    {
        if (_started) return;

        PInvoke.MFCreateSensorActivityMonitor(_callback, out _monitor);
        _monitor!.Start();
        _started = true;
    }

    public void Stop()
    {
        if (!_started) return;

        _monitor?.Stop();
        _monitor = null;
        _started = false;
    }

    public void Dispose() => Stop();

    private sealed class SensorActivityCallback : IMFSensorActivitiesReportCallback
    {
        private readonly string _deviceId;
        private readonly object _gate = new();
        private bool _isInUse;
        private uint? _activePid;

        public event Action<bool, uint?>? UsageChanged;

        public SensorActivityCallback(string deviceId) => _deviceId = deviceId;

        public void OnActivitiesReport(IMFSensorActivitiesReport sensorActivitiesReport)
        {
            uint? latestPid = null;
            bool inUse;
            bool shouldNotify = false;

            lock (_gate)
            {
                try
                {
                    sensorActivitiesReport.GetActivityReportByDeviceName(_deviceId, out var deviceReport);
                    deviceReport.GetProcessCount(out var count);

                    for (uint i = 0; i < count; i++)
                    {
                        deviceReport.GetProcessActivity(i, out var activity);
                        activity.GetStreamingState(out var streaming);
                        if (!streaming) continue;

                        activity.GetProcessId(out var pid);
                        latestPid = pid;
                        break; // 同一时间只有一个进程在推流
                    }
                }
                catch (COMException ex) when ((uint)ex.HResult == 0xC00D36D5)
                {
                    // 设备当前没有活动
                    latestPid = null;
                }

                inUse = latestPid.HasValue;

                // 只有状态或占用进程真正变化时才通知，避免同一状态被反复广播
                if (_isInUse == inUse && _activePid == latestPid)
                    return;

                _isInUse = inUse;
                _activePid = latestPid;
                shouldNotify = true;
            }

            if (shouldNotify)
                UsageChanged?.Invoke(inUse, _activePid);
        }
    }
}
