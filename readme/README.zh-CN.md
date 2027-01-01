# VolFix

[English](../README.md) · [最新版本](https://github.com/954-Ivory/VolFix/releases/latest) · [工作原理](architecture.zh-CN.md) · [从源码构建](#从源码构建)

播放音乐时，蓝牙音箱或耳机的音量能调，一暂停，Windows 音量滑块就弹回原位。有时滑块停在了新位置，声音却听起来一样响。VolFix 是为这类问题设计的 Windows x64 托盘工具。

## 快速上手

<img align="right" src="images/tray-menu.zh-Hans.svg" width="30%" alt="VolFix 托盘菜单，显示蓝牙音箱已激活">

1. 打开[最新版本](https://github.com/954-Ivory/VolFix/releases/latest)，在附件列表（Assets）里下载 `VolFix-<版本号>-win-x64-portable.zip`，解压后运行 `VolFix.exe`。便携版自带 .NET 10 桌面运行时。
2. 在 Windows 中把蓝牙音箱或耳机设为默认音频输出。
3. 点击托盘里的紫色波形图标，确认 **启用 VolFix** 已打开，再选择 **激活当前设备**。也可以在 **设备** 里提前勾选多台已配对设备。VolFix 只在已勾选的设备成为默认输出时自动激活。
4. 播放一段视频，暂停后调低系统音量。观察滑块是否回退，再听一声熟悉的通知音，确认实际音量是否降低。

已安装 **v0.1.0** 的用户可查看[该版本的菜单和使用说明](https://github.com/954-Ivory/VolFix/blob/v0.1.0/readme/README.zh-CN.md)。

**开机启动** 默认关闭，开启后 VolFix 会在登录 Windows 时运行。在 **语言** 菜单里选择 **简体中文**、**English** 或 **跟随系统**，切换后立即生效。系统语言暂未支持时，界面使用英文。

<br clear="right">

## 托盘操作

| 操作 | 英文 | 作用 |
| --- | --- | --- |
| **激活** | Activate | 在 **设备** 里勾选目标设备。要直接选择当前输出，点击 **激活当前设备**。 |
| **取消激活** | Deactivate | 在 **设备** 里取消勾选这一台，保留其他设备的选择。 |
| **重新激活** | Reactivate | 为当前输出重新建立媒体会话，保留设备勾选。 |
| **启用 VolFix** | Enable VolFix | 关闭后暂停所有设备，打开后按原来的勾选恢复。重启 VolFix 后会保留开关状态。 |

将鼠标悬停在设备名称上，可以看到设备全名和点击后将执行的操作。

## 托盘状态

| 状态点 | 含义 |
| --- | --- |
| 🟢 已激活（Active） | 静音循环正在播放，Windows 已选中 VolFix 媒体会话。 |
| 🟡 已让出控制、等待恢复或等待控制权 | 其他播放器优先，或 VolFix 正在等待恢复控制。 |
| 🔴 未激活（Inactive） | 当前输出尚未勾选。选择 **激活当前设备**。 |
| 🔴 已暂停（Paused） | 打开 **启用 VolFix**，按原来的勾选恢复。 |
| 🔴 等待蓝牙音频输出、正在启动或异常重试中 | 将鼠标悬停在图标上查看状态。确认蓝牙设备已连接并设为默认输出。 |

VolFix 会循环播放静音音频。其他播放器开始播放时，VolFix 收起自己的媒体卡片。播放暂停后，默认等待 500 毫秒再请求显示卡片。如果切歌时卡片频繁出现，可以调大 **卡片恢复延迟**。卡片恢复后，Windows 可能会把媒体快捷键交给 VolFix。

### 音量还是调不动？

如果状态点是绿色，实际音量却没变，选择 **重新激活** 后再听一次通知音。如果状态点是黄色，先暂停其他播放器，等状态变成 **已激活** 再试。

开发时用 Windows 11 和天猫精灵 X5 验证了媒体会话的让出和恢复。其他设备、驱动和固件的表现可能不同。快速交替使用滑块与音箱按键时，手动调回旧值可能被误判为回退。VolFix 只会向下纠正音量。

[反馈问题](https://github.com/954-Ivory/VolFix/issues/new?template=bug_report.yml)时，请附上 Windows 版本、设备型号、托盘状态，以及暂停前后的听感。选择 **诊断日志** 可以打开本地日志。VolFix 的诊断消息使用英文，分享片段前请隐去个人设备名、标识符和文件路径。

## 从源码构建

在 Windows 上安装 .NET 10 SDK。可以用 Visual Studio 2026 打开 [VolFix.slnx](../VolFix/VolFix.slnx)，或从仓库根目录执行以下命令。

```powershell
dotnet build VolFix/VolFix.slnx -c Release
dotnet test VolFix/tests/VolFix.Tests/VolFix.Tests.csproj -c Release --no-build
dotnet run --project VolFix/src/VolFix/VolFix.csproj -c Release --no-build
```

同一桌面会话只运行一个 VolFix 实例。测试其他版本前，先在托盘菜单里选择 **退出**。

工作流和便携版打包方式见[构建与发布](architecture.zh-CN.md#构建与发布)。

## 许可证

VolFix 采用 [MIT 许可证](../LICENSE)。版权所有 © 2027 [954-Ivory](https://github.com/954-Ivory)。

随附依赖的许可信息见[第三方软件声明](../licenses/ThirdPartyNotices.txt)。
