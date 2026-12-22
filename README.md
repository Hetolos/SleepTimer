# SleepTimer

轻量级 Windows 夜间定时关机、锁屏防休眠守护与开机亮度自动恢复工具（单文件零依赖 .NET Framework 4.x WPF）。

## 核心特性

- **定时关机 + 锁屏期间防休眠/防待机（兼容 Modern Standby S0ix）**
  - 采用纯进程级双层电源请求（`PowerCreateRequest` / `PowerSetRequest`：`ExecutionRequired` + `SystemRequired` + 可选 `DisplayRequired`，叠加 `SetThreadExecutionState`），**不修改 Windows 全局电源方案**，进程退出后内核自动释放句柄。
  - 界面提供 **强防 S0 待机（低亮防息屏，推荐现代待机机型）** 与 **允许息屏后台保活** 一键切换。
  - 启动前自动清理可能残留的旧关机计划，避免 Windows `shutdown` 错误码 `1190`。
- **单文件自闭环开机亮度自动恢复（0 残留）**
  - 启动定时时将原亮度持久化至 `%LOCALAPPDATA%\SleepTimer\state.json`，并自动注册当前用户自启项 `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\SleepTimerBrightnessRestore = "<SleepTimer.exe>" --restore-brightness`（无需管理员权限）。
  - 定时自动关机后下次开机登录时，静默无窗口恢复原亮度（内置 WMI 退避重试与读回核验），随后**自动删除开机启动项**并退出。
  - 取消定时或手动停止时，立即恢复原亮度、取消关机计划并**立即移除开机启动项**。
  - 监听 `Application.SessionEnding`，系统真正执行定时关机时仅释放防休眠锁并放行退出，绝不误取消关机或删除开机恢复项。
  - 内置防覆盖保护：若上次定时异常中断导致亮度仍待恢复，重开界面将提示一键恢复且绝不用当前低亮度覆盖原亮度记录。
- **夜色多配色 WPF 界面与高精细定制图标**
  - 内置 4 套夜色主题一键切换并自动记住偏好：**星夜靛蓝** / **极光青黛** / **暮紫星云** / **暖夜琥珀**。
  - 纯矢量星月、星轨与远山夜色装饰，零 Emoji，支持 `PerMonitorV2` 高 DPI 清晰渲染。
  - 提供常用时长快捷胶囊（15–120 分钟）、±5 分钟微调、实时预计关机时刻、夜间锁屏亮度滑块（默认 5%）、大号等宽实时倒计时与“立即锁屏”按钮。

## 从源码编译（零 SDK 依赖）

Windows 10 / 11 自带 `.NET Framework 4.x` 编译器（`csc.exe`），无需安装 Visual Studio 或 .NET SDK：

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

默认在项目根目录生成独立单文件 `SleepTimer.exe`（约 160 KB）。

如需重新生成高分辨率多帧图标 `app.ico`（依赖 Python `numpy` 与 `Pillow`）：

```powershell
python .\tools\generate_icon.py
```

## 命令行参数

- 无参数：启动图形界面。
- `--restore-brightness`：静默后台恢复上次保存的原始屏幕亮度并自动移除开机自启项。
- `--preview <out.png> [--theme 0..3] [--running]`：离线渲染界面预览截图（无系统副作用）。

## 自动化验证

```powershell
powershell -ExecutionPolicy Bypass -File .\tools\verify_sleeptimer.ps1
```

## License

[MIT](LICENSE)
