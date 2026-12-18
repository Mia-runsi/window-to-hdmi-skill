# 排障指南（给 Agent 与用户）

## 探测脚本

```powershell
pwsh -NoProfile -File scripts/probe-env.ps1
# 没有 PowerShell 7 时，仅对该进程放行：
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/probe-env.ps1
```

不要为了运行脚本去改机器级 ExecutionPolicy；也不要关闭 Defender / SmartScreen。

## 编译失败

| 现象 | 处理 |
|---|---|
| `csc: MISSING` | 说明本机没有 .NET Framework 4.x 的 C# 编译器。报告给用户。只有存在 .NET SDK 且用户同意时，才可复制同一批源码建临时 SDK 工程（`net48` 或 `net8.0-windows` 均可，但属适配路径，需要说明差异）。不要静默换方案。 |
| `Compilation failed` | 看 csc 报错行号；确认 `references/reference-src` 未被改坏、`app.manifest`/`app.ico` 存在。恢复原版后再试。 |
| 中文乱码 | 编译参数必须带 `/codepage:65001`；源码为 UTF-8 无 BOM。 |
| ARM64 设备 | 参考实现按 x64 编译（`/platform:x64`）；ARM64 Windows 可能通过仿真运行，但未验证。先报告，不要承诺可用。 |
| 无法执行脚本 | 让用户手动执行，或仅对该进程使用 `-ExecutionPolicy Bypass`；不要写注册表改策略。 |

## 运行时

| 现象 | 原因 / 处理 |
|---|---|
| SmartScreen「Windows 已保护你的电脑」 | 未签名 exe 的正常提示。点「更多信息 → 仍要运行」。不要指导用户关闭 Defender。 |
| 状态栏提示「未检测到扩展屏」 | 接好 HDMI 后在 Win+P 里选「扩展」，再点界面上的「刷新屏幕」。复制模式下只有主屏，无法单独投副屏。 |
| 「投到」里只有主屏 | 同上；也允许先投到主屏预览（会占满主屏，用 Ctrl+Alt+S 或托盘停止）。 |
| 某卡片显示「已最小化，恢复后可投」 | 还原该窗口后自动恢复预览；最小化窗口不可选。 |
| 某卡片预览「无法预览此窗口」 | `DwmRegisterThumbnail` 失败或源窗口被保护；不影响其他窗口。 |
| 投屏中某格显示「已最小化…」 | 源窗口被最小化；还原后自动继续，属预期行为。 |
| 受保护视频 / 游戏画面黑屏 | DWM 缩略图限制，不支持；可改用 OBS（窗口采集）或应用自身投屏能力，但需与用户确认。 |
| 弹出菜单 / 输入法候选窗没出现在镜像里 | DWM 只镜像所选 HWND 自身；把弹出窗口也作为单独窗口勾选（多选）或接受该限制。 |
| 快捷键无反应 | 可能被其他软件占用（`RegisterHotKey` 失败被忽略）；用界面按钮或托盘菜单。可在 `MainForm.OnLoad` 检查返回值并提示。 |
| 投屏窗口盖住了主屏 | 当时选的是主屏；按 `Ctrl+Alt+S` 或右键托盘图标停止，再把「投到」改成扩展屏。 |

## 验证口径（不要说过头）

- 能说「已验证」的：exe 与 config 生成、主窗口出现、进程存活、本机实际操作的投屏画面。
- 不能说「已验证」的：未接 HDMI 时的真实投屏、Windows 10 兼容性、其他 DPI/多屏组合、所有应用都能镜像。
- 没测过就明确说「未在本机验证」，并给出用户可自行验证的步骤。