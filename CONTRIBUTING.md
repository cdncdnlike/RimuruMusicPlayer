<div align="center">

[English](Docs/CONTRIBUTING-en.md) | [中文](CONTRIBUTING.md)

</div>

# 开发环境配置指南

## 系统要求

- **操作系统**：Windows 10 22H2（内部版本 19041）或更高版本
- **开发工具**：Visual Studio 2026（社区版即可）

## 开发环境设置

### 1. 安装 Visual Studio 组件

安装 Visual Studio 2026 时，请勾选以下工作负载：

- **使用 C++ 的桌面开发**
- **WinUI 应用程序开发**

![Visual Studio 组件安装图](/Docs/Images/VisualStudioComponent.png)

### 2. 构建免安装版 EXE

在本项目根目录运行：

```powershell
.\build-exe.ps1
```

脚本优先使用本机已有的临时工具链，否则使用 Visual Studio 的 MSBuild、MSVC 和 Windows SDK。发布目录为 `bin\Release\win-x64`。双击其中的 `RimuruMusicPlayer.exe` 启动。分发时请复制整个目录，保留 DLL、PRI 和 Assets，不需要安装 MSIX。

### 3. 在 Visual Studio 中运行

安装完整的 Windows SDK 后，打开 `RimuruMusicPlayer.slnx`，选择 `x64`，将 `RimuruMusicPlayer` 设为启动项目，按 F5。解决方案会先构建 `BassAudioEngine`。直接构建 C# 项目时，需先准备同架构的音频引擎 DLL。
