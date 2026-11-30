# 桌面暖喵

桌面暖喵是 Windows 10/11 桌面宠物，提供键鼠联动、输入统计、便利贴、待办提醒和自选模型聊天。本仓库公开主程序、安装器及构建工具的代码；当前源码版本为 2.0.0。

[下载安装包](https://github.com/shousiyouyu/nikki-desktop-pet/releases) · [安装与 API 配置指南](windows/安装指南.md)

## 源码范围

`windows/app/` 是桌宠主程序，`windows/installer/` 是离线安装器，`art-tools/` 是美术导出工具。`macos/` 保留原项目的 macOS 实现代码，与 Windows 2.0.0 安装包不是同一构建。

仓库只包含代码。角色图像、字体、角色卡、资料库及构建产物没有公开；构建前需将有权使用的资源放到 `windows/app/assets/`，具体文件名见[资源清单](windows/app/assets/README.md)。

## Windows 构建

需要 Windows 10/11、.NET Framework 4.8，以及上述本地资源。在仓库根目录运行：

```powershell
.\windows\build.ps1
```

安装包、程序和指南将生成在 `windows/build/`。只编译主程序可运行 `.\windows\app\build.ps1`。安装器支持选择安装目录；用户设置保存在 `%LOCALAPPDATA%\KeycatDesktop`。

## 代码许可与来源

本仓库代码沿用 [Keyboard Cat Desktop](https://github.com/liangcyprus855-ship-it/keyboard-cat-desktop) 的 [MIT 许可证](LICENSE)。角色形象、字体和其他未收入仓库的资源不在此代码许可范围内。

## 问题反馈
有问题或改进建议请联系🐧：3093345021
