首个正式版本：摄像头占用监控托盘程序。

### 功能

- 实时检测摄像头「被占用 / 已释放」，托盘气泡提醒 + 提示音
- 占用播放两声高音、释放播放一声低音（不再使用系统提示音）
- 内置打包提示音（`占用.mp3` / `释放.mp3`），也支持自定义 mp3/wav（基于 NAudio），菜单可分别选择与试听
- 菜单新增「打开配置目录」「打开日志」；自动记录摄像头活动日志
- 日志超过 2MB 自动清空重记，避免无限增长
- 开机自启、托盘常驻

### 下载

- `CameraWatch-win-x64.zip` — Windows x64 单文件版

### 运行要求

Windows x64，需安装 [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0)（程序为 self-contained=false 的单文件发布）。

### 说明

发布包由 GitHub Actions 在 Windows runner 上自动构建（`.github/workflows/release.yml`），解压后包含 `CameraWatch.exe` 与 `CameraWatch.pdb`。
