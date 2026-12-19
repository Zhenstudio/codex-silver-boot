# Codex Silver Boot · 银白启动器

一个独立的 Windows / WPF 启动画面。通过系统已注册的入口打开 ChatGPT 桌面客户端（含 Codex），不替换、不注入、不修改客户端本体。**非 OpenAI 官方项目。**

![银白启动器内置示例](docs/preview.png)

## 使用

1. 克隆仓库。在 Windows PowerShell 中进入目录并运行 `.\Build.ps1`。需要 Windows 10/11 和 .NET Framework 4.x 的系统 C# 编译器，无需 npm、Python 或外部运行库。
2. 先运行 `.\Codex-Silver-Boot.exe --preview` 只看动画，不启动客户端。
3. 已安装 ChatGPT Windows 桌面客户端时，可直接运行 `.\Codex-Silver-Boot.exe`，或运行 `.\Create-Shortcuts.ps1` 创建桌面入口。客户端默认打开哪个视图，由客户端自己的设置决定。动画可用 Esc 跳过。

```powershell
git clone https://github.com/Zhenstudio/codex-silver-boot.git
cd codex-silver-boot
.\Build.ps1
.\Codex-Silver-Boot.exe --preview
```

## 动画和窗口

- 运行时用 WPF 绘制：银线扫描、光学环合焦，以及三行验证主题的动效文字。
- 动画本身约 3.2 秒。若客户端仍在开场缩放，外置画面不会追着跳，等窗口尺寸稳定后再淡出；等待有上限。
- 播放前按可见的客户端窗口定位；完全退出后重开时，优先使用最近一次已稳定的窗口位置，否则居中显示。多屏或窗口布局改变时，冷启动位置不保证与客户端完全一致。
- “身份验证通过”等是演出文案，不表示真实权限或身份检查；启动器不收集输入或凭据。
- 这是新快捷方式提供的独立启动画面，不会移除客户端自带动画。要恢复日常入口，直接使用原有的客户端图标。

## 自定义

本仓库默认使用代码生成的光学环，立即可预览。想使用自己的肖像或图标，见 [素材说明](assets/README.md)。仅有你拥有权利的素材才适合再分发。

- `--preview`：只播放，不启动客户端。
- `--export`：输出四张 1440×810 静帧到 `preview/`。
- `--export-motion`：输出 3.2 秒、30 fps 的 PNG 序列到 `preview/frames/`。
- `--test-handoff`：验证窗口持续变化时不会触发淡出。

源码与内置光学环采用 [MIT 许可](LICENSE)。未包含私用肖像、第三方参考图、官方图标、编译产物或本机日志。
