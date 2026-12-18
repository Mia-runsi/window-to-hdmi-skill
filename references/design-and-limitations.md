# 设计说明与已知边界

## 为什么是 DWM Thumbnail

参考实现完全不采集像素、不编码、不联网：选择器里的缩略图和扩展屏上的镜像画面，都是用
`DwmRegisterThumbnail` / `DwmUpdateThumbnailProperties` 把源窗口的合成结果直接交给 Windows DWM 合成。
因此投屏时进程几乎不占 CPU（实测同屏投 2 个窗口时 CPU 增量 0 ms / 3 s，工作集约 60 MB），延迟就是 DWM 合成的一帧。

关键点（详见 `reference-src/`）：

- **选择器**：主窗体自身就是顶层 HWND，对可见卡片直接 `DwmRegisterThumbnail(this.Handle, srcHwnd, ...)`；
  滚动时更新 `rcDestination`，半露出时用 `rcSource` 按比例裁剪；滚出视口或源最小化时 `fVisible = false`。
- **投屏窗体**：`FormBorderStyle=None` + `WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW | WS_EX_TOPMOST`，
  `ShowWithoutActivation`，`ShowWindow(SW_SHOWNOACTIVATE)`；所有选中窗口注册到同一个投屏 HWND，
  按自动宫格（`ceil(sqrt(n))` 列、末行居中）等比缩放居中；源窗口尺寸改变每 260 ms 轮询重排。
- **窗口枚举**：`EnumWindows`，排除不可见 / cloaked / `WS_EX_TOOLWINDOW` / `WS_EX_NOACTIVATE` /
  自身进程 / 空标题 / 过小窗口；最小化窗口用 `GetWindowPlacement.rcNormalPosition` 判断尺寸。
- **生命周期**：1 s 轮询增删卡片；源窗口最小化 → 该格隐藏缩略图并画占位文字，恢复后自动继续；
  源窗口关闭 → 自动移除并重排；`WM_DISPLAYCHANGE` → 刷新显示器与布局。
- **DPI / 多屏**：清单声明 PerMonitorV2 + `app.config` 的 `DpiAwareness=PerMonitorV2`；
  布局按 `DeviceDpi / 96` 缩放；屏幕坐标直接用 `Screen.AllScreens` 的物理矩形（含负坐标、非主屏）。
- **热键 / 托盘**：`RegisterHotKey` 注册 `Ctrl+Alt+P`（呼出主窗）与 `Ctrl+Alt+S`（停止投屏）；
  托盘图标提供 显示控制窗口 / 停止投屏 / 退出；关窗时注销所有 thumbnail 与热键。

## 已实测环境（唯一验证过的配置）

- Windows 11 x64，.NET Framework 4.8，150% 缩放，主屏 2880×1800 + 扩展屏 2560×1440
- 验证项：选择器实时预览、双窗口宫格镜像、最小化占位与恢复、停止热键、窗口关闭自动移除、进程 CPU 占用
- **未验证**：Windows 10、ARM64、非 100%/150% DPI、负坐标副屏、单个主屏（代码有提示与主屏预览路径但未实机验收）、
  多个副屏、混合 DPI、独占全屏游戏、受保护视频

## 已知边界（必须对用户如实说明）

- 这是**窗口画面镜像**，不是复制一个可独立交互的新窗口；扩展屏上不能点击操作。
- 右键菜单、下拉菜单、输入法候选窗、tooltip 通常是独立 HWND，DWM 缩略图不会跟随。
  需要展示时，可把那个弹出窗口也当作一个窗口勾选进来（多选）。
- 受 DRM 保护的视频（部分流媒体）可能黑屏；独占全屏（DirectX 全屏）窗口可能无法镜像。
- 源窗口最小化时显示占位；恢复后自动继续。
- 未签名 exe：首次运行可能被 SmartScreen 拦截（更多信息 → 仍要运行）；不要求管理员权限，也不覆盖 UAC 安全桌面。
- 不联网、不写注册表、不装服务、不自启；关闭主窗口即完全退出。

## 为什么不默认用 WGC

Windows.Graphics.Capture（WGC）能拿到更"像素级"的窗口画面，但需要 D3D 设备 / 帧池 / 呈现管线，
代码量、兼容性测试面（Win10 版本、黄框、最小化停帧）都大得多；对 PPT / Office / 浏览器 / 代码编辑器这类
办公演示场景，DWM Thumbnail 已足够且轻得多。若用户明确需要 WGC/OBS 路线，应作为**另一个方案**与用户确认，
不要冒充参考实现。

## 已知取舍（留给适配者）

- 上限 9 个窗口（3×3 宫格）；可改 `MainForm.cs` 中 `selected.Count >= 9`。
- 热键固定 `Ctrl+Alt+P/S`，注册失败被静默忽略；如需可见提示可扩展 `OnLoad` 中的 `RegisterHotKey` 返回值检查。
- 不持久化上次选择/窗口布局；重启即空。
- 界面为中文；英文 UI 属于后续工作。