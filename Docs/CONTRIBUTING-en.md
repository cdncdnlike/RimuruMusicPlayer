<div align="center">

[English](CONTRIBUTING-en.md) | [中文](../CONTRIBUTING.md)

</div>

# Development Environment Setup Guide

## System Requirements

- **Operating System**: Windows 10 22H2 (Build 19041) or later
- **Development Tool**: Visual Studio 2026 (Community Edition is fine)

## Development Environment Setup

### 1. Install Visual Studio Components

When installing Visual Studio 2026, please select the following workload:

- **WinUI Application Development**

![Visual Studio Component Installation](Images/VisualStudioComponent.png)

### 2. Build the unpackaged EXE

From the project root, run:

```powershell
.\build-exe.ps1
```

The script uses the local toolchain when available, otherwise Visual Studio MSBuild, MSVC and the Windows SDK. Launch `RimuruMusicPlayer.exe` in `bin\Release\win-x64`. Distribute the entire folder, including its DLLs, PRI files and Assets directory. No MSIX installation is required.

### 3. Run in Visual Studio

With the Windows SDK installed, open `RimuruMusicPlayer.slnx`, select `x64`, set `RimuruMusicPlayer` as the startup project and press F5. The solution builds `BassAudioEngine` first. Building just the C# project requires the matching native engine DLL to be present already.
