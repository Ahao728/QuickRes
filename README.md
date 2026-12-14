# QuickRes v1.0

[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)
[![Author](https://img.shields.io/badge/GitHub-@Ahao728-10B981.svg)](https://github.com/Ahao728/QuickRes)
[![AI Written](https://img.shields.io/badge/Code-Written%20by%20AI-6366F1.svg)](#说明)

轻量、现代、开源的 Windows 显示器控制工具（分辨率 · 刷新率 · DPI 缩放 · 屏幕旋转 · 星标预设 · 自定义全局快捷键）。零第三方打包依赖，双击即用。

> **说明**：本项目代码、界面与文档均由 **AI（Google Antigravity）** 协助编写完成，源码完全公开，欢迎自行审查、编译或二次修改。

## 核心特性

- **画面正中启动 & 启动动画**：启动时精准居中于屏幕工作区，内置双角环境光晕与 QuickRes 专属矢量 Logo 动效。
- **关闭行为完全由用户自主选择**：
  - 点击右上角关闭按钮默认弹窗询问「隐藏到后台托盘」或「直接退出软件 (0 占用)」，支持勾选「记住选择，下次不再提示」，也可随时在 `⚙ 设置` 中更改。
  - 开启后台托盘模式后，关闭窗口会销毁界面并裁剪工作集内存；右键托盘弹出与主界面风格统一的现代 WPF 菜单。
- **高频效率增强**：
  - **星标预设 (`★`)**：收藏常用「分辨率 + 刷新率 + DPI 缩放」组合，左键一键切换，右键移除。
  - **自定义全局快捷键**：在 `⚙ 设置` 中自由录制呼出主面板（默认 `Ctrl+Alt+Q`）与星标预设 #1/#2/#3（默认 `Ctrl+Alt+1/2/3`）快捷键，带冲突检测提示。
  - **自动聚焦搜索**：打开面板直接输入 `1440`、`165` 或 `4:3` 实时过滤，按 `Enter` 直切首项。
- **完整显示控制与防误触保护**：
  - 支持多显示器切换、比例快速筛选（`全部 / 16:9 / 16:10 / 4:3 / 21:9`）、DPI 缩放比例实时调整与横屏/竖屏一键旋转。
  - 分辨率、DPI 缩放与屏幕旋转均支持 **15 秒安全倒计时自动恢复**。
  - 支持跟随系统 / 暗色 / 浅色主题，以及自动 / 中文 / English 语言切换。
- **隐私与免管理员守则**：
  - 配置以标准 JSON 原子写入 `%LOCALAPPDATA%\QuickRes\config.json`。
  - 桌面右键菜单与开机自启均由用户在设置中自主开关，仅写入当前用户 `HKCU`，无需管理员权限，零遥测，支持 `QuickRes.exe --uninstall` 一键彻底清理。

## 下载使用

前往 [Releases 页面](https://github.com/Ahao728/QuickRes/releases) 下载 `QuickRes.exe`，双击即可运行（无需安装额外运行库）。

## 自行构建与测试

使用 Windows 自带 `csc.exe` 即可零依赖编译，也提供标准 [QuickRes.csproj](QuickRes.csproj) 供 Visual Studio / Rider / VS Code 打开：

```powershell
# 编译 QuickRes.exe
powershell -ExecutionPolicy Bypass -File .\build.ps1

# 运行单元测试
powershell -ExecutionPolicy Bypass -File .\test.ps1
```

## 开源协议

基于 [MIT License](LICENSE) 开源，所有源文件均包含标准 `SPDX-License-Identifier: MIT` 标识，详见 [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)。
