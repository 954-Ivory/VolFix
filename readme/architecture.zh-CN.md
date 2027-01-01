# VolFix 工作原理

[English](architecture.md) · [使用说明](README.zh-CN.md) · [构建与发布](#构建与发布)

## 从设备选择到音量写入

```mermaid
flowchart LR
    Tray["托盘菜单"] -->|设置| Model["TrayModel"]
    Model -->|偏好设置| Engine["AudioEngine"]
    Engine -->|状态快照| Model
    Engine --> Catalog["DeviceCatalog"]
    Catalog --> Inventory["BluetoothInventory"]
    Engine --> Session["RepairSession"]
    Session --> Player["SilentPlayer"]
    Session --> Policy["RepairPolicy"]
    Session -->|复核后写入| Endpoint["当前默认输出"]
```

- [TrayModel](../VolFix/src/VolFix/ViewModels/TrayModel.cs) 在 WPF 主线程接收状态快照，更新菜单、悬停提示和托盘状态点。用户选择通过 [LocalData](../VolFix/src/VolFix/Storage/LocalData.cs) 保存。
- [AudioEngine](../VolFix/src/VolFix/Audio/AudioEngine.cs) 在后台线程管理音频对象。打开菜单、默认输出变化和设备增减都会请求刷新，此外每 15 秒重新枚举一次。
- [DeviceCatalog](../VolFix/src/VolFix/Audio/DeviceCatalog.cs) 将 [BluetoothInventory](../VolFix/src/VolFix/Audio/BluetoothInventory.cs) 读取的 Windows 配对记录与立体声或 LE Audio 输出关联，用蓝牙地址或设备容器 ID 匹配，同一设备优先保留默认、已连接的输出。只有免提通道的设备会被过滤。
- [RepairSession](../VolFix/src/VolFix/Audio/RepairSession.cs) 只绑定已勾选且已连接的默认多媒体输出。切换输出、暂停修复或重新激活时，旧会话释放播放器和音量监听。新会话从独立的策略状态开始。

## 媒体会话

[SilentPlayer](../VolFix/src/VolFix/Audio/SilentPlayer.cs) 用 Windows MediaPlayer 循环播放两秒的全零 PCM。其他媒体进入播放或切换状态时，VolFix 关闭媒体卡片上唯一启用的停止控件并取消待处理的音量写入。静音循环与卡片显示分别管理。

其他媒体暂停后，默认等待 500 毫秒再请求显示卡片。只有 Windows 当前选中 VolFix 且本地播放状态为播放中，才会显示绿点。Windows 负责分配媒体键。调大恢复延迟可以减少切歌期间的卡片切换。

## 音量回退

[RepairPolicy](../VolFix/src/VolFix.Core/RepairPolicy.cs) 处理单调时钟、音量百分比、静音状态和来源标记。[单元测试](../VolFix/tests/VolFix.Tests/RepairTests.cs) 使用动态生成的标记重放事件。

1. 音量回调忽略本会话自行写入产生的通知，将其他事件放入队列。带来源标记的变化或空标记的两格步进可以成为候选目标。
2. 稳定 300 毫秒后，策略可以请求同值重发。例如从 40% 调到 10%，系统仍显示 10% 时，再请求一次 10%。
3. 若 2.5 秒内另一个非空来源把音量调回本轮经过的较高值，策略会再等 300 毫秒。以 40% → 10% → 40% 为例，若音量仍高于 10%，可向下纠正一次。较低的回报不会触发向上纠正。
4. 同一疑似回报来源最多抑制 15 秒。静音、让出媒体控制或切换设备会清除这段记录。写入前还会复核默认输出、媒体控制权、静音、当前音量和待处理事件。

事件上下文由调用方提供，无法单独证明一次调整来自音箱还是用户。短时间内交替使用两个控制入口可能触发误判。

## Windows 集成与本地数据

- [NativeMethods.txt](../VolFix/src/VolFix/NativeMethods.txt) 列出快捷方式接口和设备属性键等 Windows SDK 符号。CsWin32 在编译时生成声明，程序在运行时读取设备属性值。
- [ShellIdentity](../VolFix/src/VolFix/Storage/ShellIdentity.cs) 为当前用户创建开始菜单快捷方式，通过 `VolFix.Desktop` 标识媒体会话。移动程序前，先关闭「开机启动」，在新位置运行后再打开。
- `%LOCALAPPDATA%\VolFix\` 保存 `settings.json`、`VolFix.log` 和封面缓存 `speaker-1.png`。设置文件通过临时文件替换，日志约 1 MB 时滚动并保留上一份。
- 卸载时关闭「开机启动」，从菜单退出，删除程序和开始菜单快捷方式。需要清除设置时再删除本地数据目录。

## 界面语言

[UiText](../VolFix/src/VolFix/Resources/UiText.cs) 使用 .NET ResourceManager 读取 [Strings.resx](../VolFix/src/VolFix/Resources/Strings.resx) 的默认英文和 [Strings.zh-Hans.resx](../VolFix/src/VolFix/Resources/Strings.zh-Hans.resx) 的简体中文。设置中的 `Language` 可选 `system`、`en` 或 `zh-Hans`。旧配置自动跟随 Windows 显示语言，找不到对应翻译时回退到英文。

保存语言偏好后，托盘菜单和状态提示会刷新。音频线程在同一 MediaPlaybackItem 上更新副标题，设备名沿用蓝牙配对记录。诊断消息统一使用英文，系统返回的错误详情可能使用系统语言。

新增语言时，复制英文资源为 `Strings.<语言代码>.resx`，翻译各项并保留格式占位符，将 `LanguageName` 写成该语言的自称，再把语言代码加入 `UiText.Languages`。[资源测试](../VolFix/tests/VolFix.Tests/LocalizationTests.cs) 会随 CI 检查所有翻译文件的键名、空值和格式参数。

## 构建与发布

[GitHub Actions 工作流](../.github/workflows/build.yml) 使用 .NET 10 在 Windows Server 2022 和 2025 上构建并测试解决方案。拉取请求和未勾选发布选项的手动运行只执行这两项检查。

推送到 `main` 且两组检查都通过后，[Versionize](https://github.com/versionize/versionize) 会分析上一个版本标签之后的提交。首次发布沿用 [VolFix.csproj](../VolFix/src/VolFix/VolFix.csproj) 中的版本号。后续每批提交按影响最大的变更升级一次。

| 提交 | 版本变化 |
| --- | --- |
| `fix(audio): …` | 修订号递增，例如 `0.1.0 → 0.1.1` |
| `feat(tray): …` | 次版本号递增，例如 `0.1.1 → 0.2.0` |
| 在提交页脚声明 `BREAKING CHANGE: …` | 主版本号递增，例如 `0.2.0 → 1.0.0` |
| 仅修改文档、测试或 CI 配置 | 跳过发布 |

涉及音频行为的变更，请在合入前用 Windows 连接蓝牙音箱，验证播放时让出控制、暂停后恢复、切换输出时释放原设备。再测试系统滑块、音箱按键和媒体快捷键，确认实际音量发生变化。

Windows Server 2025 发布任务会更新项目版本，核对可执行文件版本，再将 `VolFix.exe`、[LICENSE](../LICENSE) 和 [ThirdPartyNotices.txt](../licenses/ThirdPartyNotices.txt) 放在便携版 ZIP 的根目录。Actions 保留压缩包和 SHA-256 校验文件 7 天。校验通过后，工作流会同时推送版本提交和标签，把两份文件上传到草稿，再自动公开发布。

每个[发布版本](https://github.com/954-Ivory/VolFix/releases)都附带根据提交记录生成的变更说明，以及对应构建提交的中英文使用说明和架构文档链接。两份 README 的下载入口会自动指向最新公开版本。

如果标签已推送但上传中断，且 `main` 仍指向该标签，打开 [Actions → VolFix](https://github.com/954-Ivory/VolFix/actions/workflows/build.yml)，选择 **Run workflow**，分支选 `main` 并勾选 **发布或续传当前版本**。已公开的版本会自动跳过。直接推送与项目版本一致的 `v主版本号.次版本号.修订号` 标签也能触发打包，版本号沿用标签的值。
