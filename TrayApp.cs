using System.Diagnostics;

namespace CameraWatch;

/// <summary>
/// 托盘应用主体：常驻托盘图标，摄像头被占用时弹气泡通知并播放提示音。
/// </summary>
internal sealed class TrayApp : ApplicationContext
{
    private readonly AppConfig _config;
    private readonly NotifyIcon _tray;
    private readonly ToolStripMenuItem _statusItem;
    private readonly ToolStripMenuItem _autoStartItem;
    private readonly ToolStripMenuItem _occupyLabel;
    private readonly ToolStripMenuItem _releaseLabel;
    private readonly Control _marshal; // 用于把回调切换到 UI 线程
    private CameraActivityMonitor? _monitor;
    private DateTime _lastAlertUtc = DateTime.MinValue;

    public TrayApp(AppConfig config)
    {
        _config = config;

        // 在 UI 线程创建一个隐藏控件，占坑句柄用于跨线程 BeginInvoke
        _marshal = new Control();
        _ = _marshal.Handle;

        _statusItem = new ToolStripMenuItem("启动中…") { Enabled = false };

        _autoStartItem = new ToolStripMenuItem("开机自启") { Checked = AutoStart.IsEnabled() };
        _autoStartItem.Click += (_, _) => ToggleAutoStart();

        var soundMenu = new ToolStripMenuItem("提示音");
        _occupyLabel = new ToolStripMenuItem("占用音：内置") { Enabled = false };
        _releaseLabel = new ToolStripMenuItem("释放音：内置") { Enabled = false };
        var chooseOccupy = new ToolStripMenuItem("选择占用音…", null, (_, _) => ChooseSound(occupy: true));
        var previewOccupy = new ToolStripMenuItem("试听占用音", null, (_, _) => PlayAlertSound());
        var chooseRelease = new ToolStripMenuItem("选择释放音…", null, (_, _) => ChooseSound(occupy: false));
        var previewRelease = new ToolStripMenuItem("试听释放音", null, (_, _) => PlayReleaseSound());
        var resetSounds = new ToolStripMenuItem("恢复内置音", null, (_, _) => ResetSounds());
        soundMenu.DropDownItems.AddRange(new ToolStripItem[]
        {
            _occupyLabel, _releaseLabel, new ToolStripSeparator(),
            chooseOccupy, previewOccupy, new ToolStripSeparator(),
            chooseRelease, previewRelease, new ToolStripSeparator(),
            resetSounds
        });
        UpdateSoundLabels();

        var pickItem = new ToolStripMenuItem("重新选择", null, (_, _) => RePickCamera());
        var openDirItem = new ToolStripMenuItem("打开配置目录", null, (_, _) => OpenConfigDir());
        var openLogItem = new ToolStripMenuItem("打开日志", null, (_, _) => OpenLog());
        var exitItem = new ToolStripMenuItem("退出", null, (_, _) => ExitApp());

        var menu = new ContextMenuStrip();
        menu.Items.Add(_statusItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(_autoStartItem);
        menu.Items.Add(soundMenu);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(pickItem);
        menu.Items.Add(openDirItem);
        menu.Items.Add(openLogItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(exitItem);

        _tray = new NotifyIcon
        {
            Icon = SystemIcons.Information,
            Visible = true,
            Text = "CameraWatch",
            ContextMenuStrip = menu
        };
        _tray.DoubleClick += (_, _) =>
            _tray.ShowBalloonTip(3000, "CameraWatch", $"监控：{_config.DeviceName}\n{StatusText()}",
                ToolTipIcon.Info);

        StartMonitor();
    }

    private string StatusText() => _monitor is null ? "未运行" : "运行中";

    private void StartMonitor()
    {
        StopMonitor();

        if (!_config.HasValidDevice())
        {
            _statusItem.Text = "未配置摄像头";
            return;
        }

        try
        {
            var monitor = new CameraActivityMonitor(_config.DeviceId);
            monitor.UsageChanged += OnUsageChanged;
            monitor.Start();
            _monitor = monitor;

            _statusItem.Text = _config.DeviceName;
            _tray.Text = TruncateTooltip($"CameraWatch · {_config.DeviceName}");
            CameraLogger.Log($"开始监控：{_config.DeviceName}");
        }
        catch (Exception ex)
        {
            _statusItem.Text = "启动失败";
            _tray.ShowBalloonTip(8000, "CameraWatch 启动失败",
                $"无法开始监控「{_config.DeviceName}」：{ex.Message}", ToolTipIcon.Error);
            CameraLogger.Log($"启动监控失败：{_config.DeviceName}：{ex.Message}");
        }
    }

    private void StopMonitor()
    {
        if (_monitor is null) return;
        _monitor.UsageChanged -= OnUsageChanged;
        _monitor.Dispose();
        _monitor = null;
        CameraLogger.Log($"停止监控：{_config.DeviceName}");
    }

    private void OnUsageChanged(bool inUse, uint? pid)
    {
        if (!inUse)
        {
            CameraLogger.Log($"释放：{_config.DeviceName}");
            // 释放：恢复状态显示，并播放一声“已释放”提示音
            try
            {
                _marshal.BeginInvoke(new Action(() =>
                {
                    if (_monitor is null) return;
                    _statusItem.Text = _config.DeviceName;
                    PlayReleaseSound();
                }));
            }
            catch (ObjectDisposedException) { }
            return;
        }

        // 先记录日志（不受冷却影响，真实的状态变化都记下来）
        var proc = GetProcessName(pid);
        CameraLogger.Log($"占用：{_config.DeviceName}  by {(string.IsNullOrEmpty(proc) ? "未知程序" : proc)} (PID {(pid?.ToString() ?? "?")})");

        // 冷却，避免个别程序反复开关流导致连续响铃（仅作用于提醒，不影响日志）
        var now = DateTime.UtcNow;
        if ((now - _lastAlertUtc).TotalSeconds < Math.Max(0, _config.CooldownSeconds)) return;
        _lastAlertUtc = now;

        try
        {
            _marshal.BeginInvoke(new Action(() => ShowAlert(proc, pid)));
        }
        catch (ObjectDisposedException)
        {
            // 退出过程中句柄已释放，忽略
        }
    }

    private void ShowAlert(string proc, uint? pid)
    {
        var body = string.IsNullOrEmpty(proc)
            ? $"{_config.DeviceName} 正被某程序使用"
            : $"{proc}（PID {pid}）正在使用 {_config.DeviceName}";

        _tray.ShowBalloonTip(8000, "摄像头被占用", body, ToolTipIcon.Warning);
        PlayAlertSound();
        _statusItem.Text = $"占用中：{(string.IsNullOrEmpty(proc) ? "未知程序" : proc)}";
    }

    // 释放提示音：自定义文件 > 内置 mp3 > 控制台音调兜底
    private void PlayReleaseSound()
    {
        if (SoundPlayerEx.TryPlayFile(_config.ReleaseSound)) return;
        if (SoundPlayerEx.TryPlayFile(BuiltinSounds.ReleasePath)) return;
        PlayTonePattern((520, 280, 0));
    }

    private void PlayAlertSound()
    {
        // 自定义文件 > 内置 mp3 > 控制台音调兜底
        if (SoundPlayerEx.TryPlayFile(_config.OccupySound)) return;
        if (SoundPlayerEx.TryPlayFile(BuiltinSounds.OccupyPath)) return;
        PlayTonePattern((880, 140, 90), (880, 140, 0));
    }

    // 在后台线程按顺序播放一组 (频率Hz, 时长ms, 之后停顿ms) 的音，避免阻塞 UI。
    // Console.Beep 走默认音频设备，不受 Windows 声音方案/通知音影响。
    private static void PlayTonePattern(params (int Freq, int Ms, int GapMs)[] notes)
    {
        Task.Run(() =>
        {
            try
            {
                foreach (var (freq, ms, gap) in notes)
                {
                    Console.Beep(freq, ms);
                    if (gap > 0) Thread.Sleep(gap);
                }
            }
            catch
            {
                // 某些环境不支持 Console.Beep，忽略即可
            }
        });
    }

    private static string GetProcessName(uint? pid)
    {
        if (!pid.HasValue) return "";
        try
        {
            using var p = Process.GetProcessById((int)pid.Value);
            return p.ProcessName;
        }
        catch
        {
            return "";
        }
    }

    private void ToggleAutoStart()
    {
        var enable = !_autoStartItem.Checked;
        try
        {
            AutoStart.SetEnabled(enable);
            _autoStartItem.Checked = enable;
        }
        catch (Exception ex)
        {
            MessageBox.Show("设置开机自启失败：" + ex.Message, "CameraWatch",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void ChooseSound(bool occupy)
    {
        using var dlg = new OpenFileDialog
        {
            Title = occupy ? "选择占用音" : "选择释放音",
            Filter = "音频文件 (*.mp3;*.wav)|*.mp3;*.wav|所有文件 (*.*)|*.*",
            CheckFileExists = true
        };
        if (dlg.ShowDialog() != DialogResult.OK) return;

        if (occupy) _config.OccupySound = dlg.FileName;
        else _config.ReleaseSound = dlg.FileName;

        _config.Save();
        UpdateSoundLabels();

        // 选完立即试听
        if (occupy) PlayAlertSound(); else PlayReleaseSound();
    }

    private void ResetSounds()
    {
        _config.OccupySound = null;
        _config.ReleaseSound = null;
        _config.Save();
        UpdateSoundLabels();
    }

    private void UpdateSoundLabels()
    {
        _occupyLabel.Text = "占用音：" + DescribeSound(_config.OccupySound);
        _releaseLabel.Text = "释放音：" + DescribeSound(_config.ReleaseSound);
    }

    private static string DescribeSound(string? path) =>
        string.IsNullOrWhiteSpace(path) ? "内置" : Path.GetFileName(path);

    private void OpenConfigDir()
    {
        try
        {
            Directory.CreateDirectory(AppConfig.DirectoryPath);
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"\"{AppConfig.DirectoryPath}\"",
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            MessageBox.Show("打开配置目录失败：" + ex.Message, "CameraWatch",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void OpenLog()
    {
        try
        {
            Directory.CreateDirectory(AppConfig.DirectoryPath);
            if (!File.Exists(CameraLogger.LogPath))
                File.WriteAllText(CameraLogger.LogPath, "");

            Process.Start(new ProcessStartInfo
            {
                FileName = CameraLogger.LogPath,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            MessageBox.Show("打开日志失败：" + ex.Message, "CameraWatch",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void RePickCamera()
    {
        StopMonitor();

        if (!CameraPickerForm.TryPickCamera(out var device) || device is null)
        {
            StartMonitor(); // 用户取消，恢复原监控
            return;
        }

        _config.DeviceId = device.Id;
        _config.DeviceName = device.Name;
        _config.Save();
        StartMonitor();
    }

    private void ExitApp()
    {
        _tray.Visible = false;
        StopMonitor();
        ExitThread();
    }

    // 托盘 Tooltip 文本有长度限制（约 63 字符）
    private static string TruncateTooltip(string s) => s.Length <= 60 ? s : s[..57] + "…";

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            StopMonitor();
            _tray.Visible = false;
            _tray.Dispose();
            _marshal.Dispose();
        }
        base.Dispose(disposing);
    }
}
