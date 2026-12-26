# 构建与测试

在 Windows 10 22H2 或 Windows 11 x64 上使用 PowerShell。构建脚本调用系统的 .NET Framework 4.x C# 编译器和 Windows WinMetadata。推荐保留 Windows 中英文 OCR 组件，并安装 Microsoft Visual C++ 2015–2022 x64 运行库。

## 准备运行库

从 [v1.2.1 发布页](https://github.com/ruoyuguize/SnapTranslate/releases/tag/v1.2.1) 下载安装包。安装后在仓库根目录运行 `.\packaging\restore-runtime.ps1`。脚本从当前用户的安装目录读取 [依赖清单](../packaging/runtime.sha256)，逐项校验 SHA-256 后复制运行库和模型。不会读取截图、配置或其他个人文件。

也可以通过 `-From` 指定其他已解压的 1.2.1 程序目录。轻量版加 `-LiteOnly`，只复制文字识别所需的组件。遇到内容不同的同名文件时脚本会停止，请先确认自己使用的版本。

## 编译

在仓库根目录运行以下命令。主程序和 OCR 工作进程分别生成在根目录及 `ocr` 下。

```powershell
.\build.ps1
```

构建安装包时需要 NSIS 3.11。首次运行会下载 NSIS 并校验压缩包，已有工具也可以放在 `packaging\nsis-3.11` 下。两个版本共用 OCR，完整打包还要先还原离线组件。

```powershell
.\packaging\package.ps1
```

一次构建两个安装包可确保它们包含相同的主程序和 OCR 工作进程。只构建一个版本时，可加 `-LiteOnly` 或 `-FullOnly`。

## 测试

以下测试需要完整版运行库。脚本生成样例文字进行本机识别，测试中英文离线翻译和其他语言断网时的处理。

```powershell
.\build.ps1 -CheckLanguages
.\LanguageTest.exe
.\LanguageTest.exe --fixed
```

可选的 `--online` 和 `--targets` 测试会把样例短句发送到在线翻译服务。执行 `.\build.ps1 -Test` 可构建浮窗测试程序。设置 `$env:SNAP_LOCAL_TEST='1'` 后运行 `.\SampleTest.exe` 可跳过在线翻译测试。

两个安装包构建完成后，可在没有本程序正式安装记录的 Windows 测试账户中运行 `.\packaging\test-packages.ps1`。它会临时注册应用，验证安装、升级、版本切换和卸载。快捷方式及开机自启的独立测试为 `.\packaging\test-options.ps1`，使用临时路径和注册表项。

## 长截图性能测试

在已还原完整版运行库的源码目录执行以下命令。测试自动生成样图，不截取桌面。第一项用模拟翻译服务检查并发上限、乱序响应、换行异常、超长行、引擎失败和取消请求。第二项单独测试离线翻译的列表编号。

```powershell
.\build.ps1 -CheckLongText
.\LongTextTest.exe
.\LongTextTest.exe --numbering
.\LongTextTest.exe en,zh 24
.\LongTextTest.exe en,zh 48 auto --ocr
.\LongTextTest.exe en,zh 16 auto --dark --ocr
.\LongTextTest.exe --foreign
```

需要联网测试时，执行 `.\LongTextTest.exe en,zh 24 --combined`，按 Google、火山、仅离线的顺序测量识别、翻译和绘图。执行 `.\LongTextTest.exe en,zh 50 --online` 可单独测量两个在线引擎的分批翻译。这两项会将测试样例文字发给在线服务。若发生自动切换，测试会显示实际引擎并返回非零退出码。
