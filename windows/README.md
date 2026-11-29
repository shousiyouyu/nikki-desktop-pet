# Windows 源码

主程序入口位于 `app/App.cs`，安装器入口位于 `installer/PortableSetup.cs`。使用 .NET Framework 4.8 自带的 C# 编译器和 WPF 程序集构建。

将[本地资源](app/assets/README.md)放入 `app/assets/` 后，在仓库根目录运行 `.\windows\build.ps1`。构建结果位于 `windows/build/`，包含主程序、离线安装器和安装指南。安装与 API 配置见[安装指南](安装指南.md)。
