# SnapTranslate · 截图翻译

这是我给自己做的 **Windows 截图翻译工具，个人自用**。按 `Ctrl + Alt + Z` 框选屏幕上的文字，松开鼠标就能看译文。开启「覆盖」后，译文直接显示在原文位置，也可以切到「对照」查看两种语言。

![日语截图自动翻译为中文，展开原文与译文对照](docs/languages.png)

## 下载

适用于 64 位 Windows 10 22H2 和 Windows 11。两个版本都能在本机识别 16 种语言，区别在于是否包含离线翻译模型。

| 版本 | 安装包 | 断网时可用 |
| --- | --- | --- |
| [完整版](https://github.com/ruoyuguize/SnapTranslate/releases/download/v1.2.0/SnapTranslate-Setup.exe) | 159.04 MiB | 中英互译、识别和复制原文 |
| [轻量版](https://github.com/ruoyuguize/SnapTranslate/releases/download/v1.2.0/SnapTranslate-Setup-Lite.exe) | 8.22 MiB | 识别和复制原文 |

安装时可以选择目录、桌面和开始菜单快捷方式、开机自启。更新时运行新版安装包并保留原目录，原来的快捷键和偏好会保留。安装包未签名，可用 [SHA-256 校验值](docs/SHA256SUMS.txt) 核对下载文件。

## 日常使用

1. 从系统托盘双击图标，或按 `Ctrl + Alt + Z`。右键托盘图标可以修改快捷键。
2. 框选后松手自动翻译。拖动选区可以移动，拖动边缘可以调整大小。
3. 默认将外语译成简体中文，中文译成英语。点击浮窗左侧语言可指定原文，右侧可固定目标语言。
4. 按 `Ctrl + Shift + C` 复制覆盖译文后的图片，图片中不含选框和工具栏。按 `Esc` 关闭浮窗。

支持中文、英语、日语、韩语、俄语、法语、德语、西班牙语、葡萄牙语、意大利语、越南语、泰语、印尼语、荷兰语、波兰语和土耳其语。短词、仅含汉字的日文或多语混排容易被误判，可以手动选择原文语言。

## 隐私与翻译引擎

截图在本机识别。在线模式会把**识别出的文字**发送给翻译服务。默认使用 Google，失败时尝试火山翻译。在线接口可能限流或变更。

处理敏感内容时，可以在截图前从完整版托盘菜单选择「仅离线」。此时程序不会发起在线翻译请求，仅支持中英互译。程序不保存截图历史，主动复制的内容会进入 Windows 剪贴板。

## 开发

主程序使用 C# 和 Windows Forms，识别使用 Windows OCR 和 Tesseract，离线翻译使用 OPUS-MT。模型和运行库随安装包分发，源码仓库里只保留代码、许可说明和校验清单。

在 64 位 Windows 上安装对应版本后，在仓库根目录使用 PowerShell 执行以下命令。

```powershell
.\packaging\restore-runtime.ps1
.\build.ps1
.\SnapTranslate.exe
```

运行前请先退出托盘中的已安装版本。使用轻量版时，第一条命令加 `-LiteOnly`。更多信息见 [构建与测试](docs/BUILD.md)、[使用说明](docs/使用说明.md) 和 [第三方组件](docs/THIRD_PARTY.md)。
