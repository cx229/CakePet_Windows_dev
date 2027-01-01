# CakePet Windows Dev

C# / .NET 10，原生 Win32 常驻宿主与独立 WPF 设置界面。素材包采用共享 1.21 条件与行为协议；1.12 素材包仍可读取，并可在素材包编辑器中升级。Windows 内置素材独立维护。

## 素材

`assets/default/` 是 Windows 自己的完整白酥素材包，包含 `modes.jsonc` 与全部原始 PNG。首次迁入来自 Android 提交 `8ccf31b3a4427e143d2ab106b85f7f9833482479`；之后 Windows 可独立修改，不自动同步 Android。

构建、测试及托盘图标均使用本仓库资源。主程序、设置窗口与托盘共用 `src/CakePet.Windows/Assets/CakePet.ico`。更换图标时同步更新同目录的 `tray.png` 和多尺寸 ICO，独立于角色动画。发布包的 `assets/windows-source.txt` 记录当前素材树 SHA。

## 开发

在仓库根目录运行：

```powershell
dotnet run --project tests/CakePet.Core.Tests -c Release -- assets/default
dotnet run --project src/CakePet.Windows -c Release -- --validate-assets assets/default
dotnet build src/CakePet.Host -c Release
dotnet build src/CakePet.Windows -c Release
```

## Windows 打包

普通推送和手动运行默认只生成 Windows x64 Lite。压缩包采用北京时间命名，例如 `CakePet_winx64-v1.YY.MM.DD.hh.mm-gt-Lite.zip`。解压后运行根目录的 `CakePet.exe`。常驻宿主使用 Native AOT，设置和形象编辑需要 .NET 10 Desktop Runtime x64。

Lite 包只随附骨骼模板的 `modes.jsonc` 和 `skeletal/baisu.cp3d.json`，不复制经典动画目录或 .NET 运行时。默认流程保留核心测试、发布包内容与图片解码检查、素材包注册 IPC 检查。

需要全角色渲染与编辑器检查时，在 Actions → Windows build → Run workflow 中选择 `preview`。这个选项只生成 `baisu-poses` 预览，保留 3 天，不发布程序包。

## 使用

常驻托盘；左键打开设置，右键召唤、召回、归位、恢复点击或退出。角色右键支持投食、定格、调试与设置。关闭设置后独立 WPF 进程退出（未保存草稿除外）。

内存诊断入口：全局设置 → 系统与调试 → 调试信息 → 内存占用。仅在页面可见时采集，可复制或导出，不强制 GC，不上传数据。

## 性能测试

`tests/CakePet.NativeProbe` 为开发实验；正式宿主为 Native AOT。日常打包不运行 JIT 与 Native AOT 性能对比。
