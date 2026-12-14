# QuickRes v2.4

[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)
[![Author](https://img.shields.io/badge/GitHub-@Ahao728-10B981.svg)](https://github.com/Ahao728/QuickRes)

轻量、现代、开源的 Windows 显示器控制工具（分辨率 · 刷新率 · DPI 缩放 · 屏幕旋转 · 一键预设 · 全局热键）。零第三方打包依赖，默认**按需运行（关闭即彻底退出，0 MB 后台占用）**，支持自由切换后台托盘模式。

## v2.0 核心特性

- **按需运行 / 后台运行自由掌控**
  - 默认关闭「后台运行」：点击窗口外空白处或按 `Esc` 立即退出进程，**0 MB 后台内存**。
  - 开启「后台运行」：关闭窗口时**销毁 WPF 视觉树并裁剪工作集内存**，仅留极轻托盘图标与零轮询阻塞唤醒线程；右键托盘弹出与主界面风格一致的**现代 WPF 托盘菜单**。
- **高频效率增强**
  - **常用预设置顶 (`★`)**：左键一键切换，右键移除；支持同时保存分辨率 + 刷新率 + DPI 缩放比例。
  - **全局快捷键**（开启后台模式自动生效）：`Ctrl+Alt+R` 随时呼出面板，`Ctrl+Alt+1 / 2 / 3` 盲切前 3 个常用预设。
  - **键盘搜索直达**：直接输入 `1440`、`165` 或 `4:3` 实时过滤，按 `Enter` 直接应用首项。
- **完整显示控制**
  - 支持多显示器切换、全模式/常用模式过滤、比例筛选（`16:9 / 16:10 / 4:3 / 21:9`）。
  - 支持 **Windows DPI 缩放比例联动**（`100% / 125% / 150%` 等实时生效）与 **横屏 / 竖屏一键旋转**。
  - 支持 **跟随系统浅色 / 暗色主题**（也可点击右上角手动切换），以及中英双语自动适配。
- **安全与隐私守则**
  - 15 秒防黑屏自动恢复（含 DPI 缩放联动回滚）。
  - 配置原子写入 `%LOCALAPPDATA%\QuickRes\config.json`，右键菜单与自启仅写入当前用户 `HKCU`，无需管理员权限，零遥测，支持 `--uninstall` 一键彻底清理。

## 构建与测试

支持使用 Windows 自带 `csc.exe` 零依赖构建，也提供标准 [QuickRes.csproj](QuickRes.csproj) 供 Visual Studio / Rider / VS Code 开发：

```powershell
# 编译 QuickRes.exe
powershell -ExecutionPolicy Bypass -File .\build.ps1

# 运行单元测试
powershell -ExecutionPolicy Bypass -File .\test.ps1
```

## 开源协议

基于 [MIT License](LICENSE) 开源，所有源文件包含标准 `SPDX-License-Identifier: MIT` 标识，详见 [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)。
