# NOUN
NOUN · Windows 11 desktop widget for Codex quota, token activity and usage history.

一个显示 Codex 剩余额度的轻量桌面小组件。使用 C#、Windows Forms 和 GDI+，无需 Electron、WebView 或常驻后台服务。支持简体中文与英文。

## Windows 11 x64 下载 · v1.0.0

[便携版 NOUN.exe · 84.5 KiB](https://github.com/longxiaoxiaoqi/NOUN/raw/refs/heads/main/downloads/v1.0.0/NOUN.exe)　|　[安装版 NOUN-Setup.msi · 64 KiB](https://github.com/longxiaoxiaoqi/NOUN/raw/refs/heads/main/downloads/v1.0.0/NOUN-Setup.msi)　|　[SHA-256 校验值](downloads/v1.0.0/SHA256SUMS.txt)

## 开始使用

适用于 Windows 11 x64 和 .NET Framework 4.8 或更高版本。两种方式选一种即可。

- **便携版**　下载后打开 `NOUN.exe`。退出时右键托盘图标。配置和历史仍保存在当前用户的本地应用数据目录。
- **安装版**　打开 `NOUN-Setup.msi`，从开始菜单启动 NOUN。安装目标为 `%LOCALAPPDATA%\Programs\NOUN`。卸载前先退出程序，在 Windows 已安装的应用中卸载。卸载保留个人设置和统计。

本版本未做代码签名。请从可信来源获取，也可以在本地构建。已验证 MSI 内嵌文件与便携版逐字节相同，尚未完成实际安装和卸载测试。

## 操作

| 操作 | 效果 |
| --- | --- |
| 悬停 / 移开 | 展开双额度、倒计时与任务详情 / 收回 |
| 单击组件 | 查看今日、本周、本月趋势和 52 周热图 |
| 右键组件或托盘 | 设置、手动刷新、重置位置、退出 |
| Ctrl + Alt + N 或单击托盘图标 | 显示或隐藏，快捷键冲突时用托盘 |
| 拖动悬浮条或双环 | 按显示器记录位置，贴顶模式可在设置中选屏和对齐 |
| 方向键 / Esc | 在趋势图中移动选点 / 关闭仪表盘 |

默认贴顶尺寸为 292 × 24 个逻辑像素，100%、125%、150% 缩放的高度分别是 24、30、36 个物理像素。最大化时默认收成 4 个逻辑像素的细条，移到顶部可展开。全屏时默认隐藏。可在设置中关闭这两项。任务栏模式使用置顶浮层，可能遮住图标。系统不支持背景模糊时回退到半透明渐变。

在显示项中选择、排序常驻信息。出现新的本机 Token 记录时，液面回摆并散出水滴。两次采样之间的动画仅用于反馈。动效强度、粒子、滚动、呼吸和边缘流光可分别调整。

| 距重置时间 | 5 小时剩余额度 | 金额样式 |
| --- | --- | --- |
| ≤ 60 分钟 | > 30% | 渐变浅橙 |
| ≤ 30 分钟 | > 15% | 橙色与轻呼吸 |
| ≤ 10 分钟 | > 5% | 红色与呼吸 |

优先匹配最紧迫的条件。其余情况使用普通玻璃样式。

## 读数与隐私

- 优先尝试本机已登录的 [Codex App Server](https://developers.openai.com/codex/app-server/) 的 `account/rateLimits/read`。仅按窗口时长识别 300 和 10080 分钟的 Codex 额度，不把其他窗口标成 5 小时或一周。空闲时约每 5 分钟查询，工作中约每分钟查询。可在设置的「数据源」中选可信的官方 `codex.exe`，也可关闭账户接口。
- 本机统计读取 `CODEX_HOME` 或 `%USERPROFILE%\.codex` 下最近 370 天有改动的 `sessions` 和 `archived_sessions` 中的 JSONL。先扫描，再增量读取。现代日志按响应 ID 去重，旧格式根据累计量去重。过大的单行、缺失日志、历史格式变化与目录权限会影响统计。
- 账户接口不可用时采用本机日志中最后观察到的额度。悬停的星号提示超过 5 分钟没有更新。显示横线或「待同步」时，先在 Codex 中正常完成一次任务，再检查数据源和更新时间。到点后须等下一次有效观测，程序不会自动填成 100%。
- 今日小时图、实时 Token 速度和任务消费来自本机。可选用 `account/usage/read` 的账户日汇总绘制周、月及对应热图。此选项默认关闭。账户与本机数字不叠加，账户缺失日期在图中显示为零。服务端返回范围、时区与本地日志可能不同。没有对应日志或账户记录的云端任务和普通 ChatGPT 对话无法单独统计。
- NOUN 不直接读取登录凭据，不将对话内容写入统计或上传给第三方。官方 CLI 使用已有登录状态访问官方服务。自适应玻璃只采样组件附近一个像素的明暗。设置和额度汇总存放在 `%LOCALAPPDATA%\NOUN`，按 Codex 数据目录区分。多人共用同一目录可能混合历史。首次扫描大量日志可能短时增加内存和 CPU 占用，未保证低于 30 MB。

## 人民币估值

金额是帮助判断剩余使用机会的**估算值**，无法提现，也不代表实际扣费、账户余额或到期时会损失的现金。

默认参考 [OpenAI API 标准价格](https://developers.openai.com/api/docs/pricing)，将输入、缓存和输出折算为美元等值。在同一 5 小时窗口累计观察到至少 3 个百分点的用量变化后，用本段本机 API 等值除以消耗比例推算满额。最近最多 25 个有效样本取中位数，乘以设置中的人民币汇率和剩余比例。可选按本地 Token 预扣，额度更新后重新对齐。首次没有样本时显示「校准中」。

另可选最新样本、自定义满额、按 30 天分摊月费。内置汇率 7、月费 140 元和自定义满额 100 元均为示例。价格是编译时快照，详见 `Core.cs`。仅对已知模型估价，缓存写入按短时写入近似。远程用量、价格变化、服务等级及未知模型会影响结果。

确认进入新窗口后，按上一轮最后可见的剩余比例记一次未用估值，计入旧窗口重置所在日期。未观察到的周期不补造。若所选期间存在缺少估值的周期，合计显示横线。利用率是已记录周期的平均使用比例，尚无已结束周期时显示当前 5 小时用量。

## 开发交接

[Codex 开发指引](AGENTS.md) · [项目状态、复现样例和验收清单](HANDOFF.md)

## 从源码构建

Windows 11 x64，Visual Studio 2022 或更高版本的 Build Tools，含 .NET 桌面生成工具、Roslyn 和 .NET Framework 4.8。使用 PowerShell 在仓库根目录运行。

```powershell
.\build.ps1 -Test
```

产物在 `build` 中。使用系统的 Windows Installer 和 MakeCab 构建安装包，并解出内嵌程序逐字节核对。无需下载第三方 NuGet 包。

- `-PortableOnly` 跳过 MSI。
- `-Test` 使用合成日志和模拟 App Server，验证计数、重置、提醒、估价、降级与多种缩放渲染，并生成示例截图。
- `-Smoke` 启动隔离的组件约 9 秒，打印窗口结果和内存数据后退出。
- `-Probe` 只读扫描本机日志，输出文件数、错误数及数据可用性，不输出日志正文。仅在需要本机诊断时使用。

## English quick start

Run the portable executable or install the per-user MSI. Hover for details, click for the dashboard, and right-click for Settings. Choose English in the first dropdown on the first tab, then save. Ctrl+Alt+N toggles visibility. Select an official Codex executable in Sources if auto-detection fails. Currency amounts are estimates. Account daily totals are optional and are never added to local totals. Build with `./build.ps1 -Test` on Windows.
