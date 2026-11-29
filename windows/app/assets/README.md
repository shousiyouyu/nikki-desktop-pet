# 本地构建资源

本目录用于放置拥有使用权的本地资源。资源文件不进入 Git 仓库。

Windows 主程序需要以下文件：

```text
nuannuan-idle.svg
nuannuan-typing.svg
nuannuan-mouse.svg
nuannuan-fast.svg
nuannuan-reminder.svg
nuannuan-reminder-bubble.svg
daming.svg
pink-keyboard.svg
nikki-flat-keyboard.svg
pink-rabbit-mouse.svg
nikki-flat-mouse.svg
pink-notebook.svg
nuannuan-role.txt
nuannuan-library.txt
GongFanLeTao.ttf
CutePanda.ttf
SourceHanSansCN-Medium.otf
```

离线安装器还需要 `warmwarm-avatar.svg`。`windows/build-installer.ps1` 会由此生成 `windows/app/nikki.ico`；单独运行 `windows/app/build.ps1` 时，需先生成或提供该图标。
