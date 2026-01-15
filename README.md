# Screen Capture 屏幕截图与录制工具

一款简洁实用的 Windows 屏幕截图和录制工具，使用 C# WPF 开发。

## 功能特性

### 📸 屏幕截图
- **全屏截图** - 一键捕获整个屏幕
- **窗口截图** - 选择特定窗口进行截图
- **区域截图** - 自定义选择截图区域
- **光标捕获** - 可选是否包含鼠标光标
- **多格式支持** - PNG、JPG、BMP、GIF

### 🎬 屏幕录制
- **全屏录制** - 录制整个屏幕
- **窗口录制** - 录制指定窗口
- **MP4输出** - 使用 H.264 编码输出高质量视频
- **暂停/继续** - 支持录制过程中暂停
- **实时计时** - 显示录制时长

### ⚡ 便捷功能
- **全局快捷键**
  - `Ctrl+Shift+S` - 快速截图
  - `Ctrl+Shift+R` - 开始录制
  - `Ctrl+Shift+X` - 停止录制
- **系统托盘** - 最小化到托盘，后台运行
- **一键复制** - 截图直接复制到剪贴板
- **预览窗口** - 实时预览截图效果

## 系统要求

- Windows 10/11
- .NET 8.0 Runtime
- FFmpeg（用于视频录制）

## 安装 FFmpeg

视频录制功能需要 FFmpeg。请按以下步骤安装：

1. 从 [FFmpeg 官网](https://ffmpeg.org/download.html) 下载 Windows 版本
2. 解压到任意目录（如 `C:\ffmpeg`）
3. 将 `bin` 目录添加到系统 PATH 环境变量
4. 或将 `ffmpeg.exe` 放到应用程序目录

## 编译运行

```bash
# 还原依赖
dotnet restore

# 编译
dotnet build

# 运行
dotnet run
```

## 使用说明

### 截图
1. 点击 "Capture Full Screen" 进行全屏截图
2. 或从下拉列表选择窗口，点击 "Capture Selected Window"
3. 截图会显示在右侧预览区
4. 点击 "Save" 保存或 "Copy" 复制到剪贴板

### 录制
1. 点击 "Start Recording" 开始录制
2. 录制过程中可点击 "Pause" 暂停
3. 点击 "Stop" 结束录制
4. 视频自动保存到设置的目录

### 设置
点击右上角齿轮图标打开设置：
- 设置截图/视频保存路径
- 选择图片格式
- 调整视频帧率
- 配置其他选项

## 项目结构

```
ScreenCapture/
├── Assets/              # 资源文件
├── Converters/          # 值转换器
├── Helpers/             # 辅助类
├── Models/              # 数据模型
├── Services/            # 核心服务
│   ├── ScreenCaptureService.cs   # 截图服务
│   ├── ScreenRecorderService.cs  # 录制服务
│   └── HotkeyService.cs          # 快捷键服务
├── Styles/              # 样式资源
├── ViewModels/          # 视图模型
└── Views/               # 视图
```

## 技术栈

- **框架**: .NET 8.0 + WPF
- **UI**: 自定义深色主题
- **托盘**: Hardcodet.NotifyIcon.Wpf
- **视频编码**: FFmpeg (外部)

## 许可证

MIT License
