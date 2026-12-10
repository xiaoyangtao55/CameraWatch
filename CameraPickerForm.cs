namespace CameraWatch;

/// <summary>
/// 摄像头选择对话框：列出所有视频采集设备供用户挑选。
/// </summary>
internal sealed class CameraPickerForm : Form
{
    private readonly ListBox _list = new() { Dock = DockStyle.Fill, IntegralHeight = false };

    private CameraPickerForm()
    {
        Text = "选择要监控的摄像头";
        Width = 440;
        Height = 340;
        StartPosition = FormStartPosition.CenterScreen;
        MinimizeBox = false;
        MaximizeBox = false;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        Font = new Font("Microsoft YaHei UI", 9F);

        var panel = new Panel { Dock = DockStyle.Bottom, Height = 52 };
        var refresh = new Button { Text = "刷新", Width = 88, Left = 12, Top = 12 };
        var ok = new Button { Text = "确定", Width = 88, Left = 232, Top = 12, DialogResult = DialogResult.OK };
        var cancel = new Button { Text = "取消", Width = 88, Left = 330, Top = 12, DialogResult = DialogResult.Cancel };

        refresh.Click += (_, _) => Reload();
        panel.Controls.AddRange(new Control[] { refresh, ok, cancel });

        Controls.Add(_list);
        Controls.Add(panel);
        AcceptButton = ok;
        CancelButton = cancel;

        Load += (_, _) => Reload();
    }

    private void Reload()
    {
        try
        {
            var devices = CameraDeviceHelper.GetAllCameras();
            _list.Items.Clear();
            foreach (var d in devices)
                _list.Items.Add(d);
            if (_list.Items.Count > 0)
                _list.SelectedIndex = 0;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "枚举摄像头失败：" + ex.Message, "CameraWatch",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    /// <summary>弹出选择框，成功返回选中的设备。</summary>
    public static bool TryPickCamera(out CameraDeviceInfo? device)
    {
        using var form = new CameraPickerForm();

        // 无设备时给出提示，避免用户对着空列表点确定
        form.Shown += (_, _) =>
        {
            if (form._list.Items.Count == 0)
                MessageBox.Show(form, "没有检测到任何摄像头。请确认系统能识别摄像头后点“刷新”。",
                    "CameraWatch", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        };

        if (form.ShowDialog() == DialogResult.OK && form._list.SelectedItem is CameraDeviceInfo d)
        {
            device = d;
            return true;
        }

        device = null;
        return false;
    }
}
