# window-to-hdmi-skill

**一个让 AI Agent 在你自己的 Windows 电脑上“造出”隐私窗口投屏能力的 Skill。**
不是发给你的 exe，是一份配方 + 一套已实测的参考实现：把你的 Agent 丢进这个仓库，它先探测本机环境，
跟你确认方案和安装目录，再把一个约 65 KB、纯本地、基于 DWM 的窗口投屏小工具编译安装好并验证。

English: an Agent Skill (recipe + reference implementation) that builds a local, privacy-first
window-only HDMI caster on your own Windows PC. No binaries to trust, no network, no installer.

## 它造出来的东西

- 点一下 exe 才运行，关窗即退出；单文件约 65 KB，依赖 Win10/11 自带的 .NET Framework 4.8
- 选择器像腾讯会议共享窗口：列出全部可见窗口的实时缩略图，可勾选一个或多个（最多 9 个）
- 选中的窗口自动宫格镜像到 HDMI 扩展屏：黑底无边框、等比缩放、不抢焦点
- DWM Thumbnail 合成，不采集像素、不编码、不联网：实测同时投 2 个窗口时本进程 CPU 增量 0 ms/3s，内存约 60 MB
- 源窗口最小化显示占位、恢复自动继续；窗口关闭自动移除；显示器拔插自动跟随
- 托盘图标；全局热键 `Ctrl+Alt+P` 唤出控制窗口、`Ctrl+Alt+S` 停止投屏
- 已知边界（一定看）：镜像不是独立窗口，副屏不可操作；右键菜单/下拉菜单/输入法候选窗可能不跟随；
  DRM 视频可能黑屏；未签名 exe 可能触发 SmartScreen；目前仅在一台 Windows 11 x64 双屏机器上实测

## 怎么用这个 Skill

任选其一，然后把仓库交给你的 Agent（Claude Code / Codex / 豆包工作模式等支持读 SKILL.md 的工具）：

1. 克隆到对应 Agent 的 skills 目录，例如：
   - Claude Code：`~/.claude/skills/window-to-hdmi/`
   - 其他 Agent：放进它的 skills 目录，或任意目录直接让 Agent 读 `SKILL.md`
2. 或者放到任意位置，对 Agent 说：

   > 读一下 `window-to-hdmi-skill/SKILL.md`，按它帮我在本机把这套窗口投屏装好，装到 D:\Tools\WindowRelay

3. 也可以直接说需求，Agent 匹配到 skill 后会走：探测环境 → 给你方案与目录确认 → 编译安装 → 验证 → 交付使用说明。

示例提示词：

- “我想只把一个窗口投到会议室的 HDMI 电视上，主屏还要回消息，帮我装一个。”
- “帮我做一个隐私投屏小工具，把指定窗口投到扩展屏，别用 OBS，要轻。”

## 仓库结构

```text
SKILL.md                          Agent 入口：触发条件、硬规则、探测→确认→构建→安装→验证→交付
README.md                         人看：这个 skill 是什么、怎么用
LICENSE                           MIT
scripts/
  probe-env.ps1                   探测系统、架构、csc/dotnet、显示器与 DPI
  build.ps1                       在当前机器编译参考实现，可 -InstallDir 安装（不覆盖、不提权）
references/
  reference-src/                  已实测的 C# 参考源码（WinForms + DWM Thumbnail，6 个 .cs + manifest/config/ico）
  design-and-limitations.md       为什么选 DWM Thumbnail、实现要点、边界与替代路线
  troubleshooting.md              环境与运行排障
.github/ISSUE_TEMPLATE/           skill 流程 / 参考实现 两类 issue 模板
```

## 为什么是 Skill 而不是软件

软件意味着兼容性矩阵、安装包、签名和无穷的“我这儿不行”售后；而 skill 交付的是**方法 + 可审查的参考实现**，
由本机上的 Agent 按当下环境探测、编译、安装。每台电脑的路径、.NET、DPI、显示器都不同，适配发生在用户自己的机器上。
仓库不承诺跨机器开箱即用；Issue 只收 skill 流程或参考实现的缺陷，欢迎 fork 改造，不承诺支持所有改造版本。

## 许可

MIT。见 `LICENSE`。参考实现仅使用微软公开的 Win32/DWM API，未包含第三方代码。