# ICC-CE 计算器插件

给 [InkCanvas For Class CE（ICC-CE）](https://docs.iccce.ink/) 写的一个计算器组件：安装后主界面悬浮工具栏的**组件库**里会多出一项「计算器」，点开就是一个跟随宿主深浅色主题的计算器面板。

<img src="docs/preview-light.png" width="300" alt="浅色主题下的计算器面板" />

## 功能

- 四则运算、小括号、百分号、正负号，按数学优先级求值（`1+2*3=7`，不是按顺序点算的那种）
- 输入过程中在下方小字行**实时预览结果**
- 长数字自动缩小字号，带千分位；超大/超小值自动转科学计数法
- 除零、括号不匹配等错误以红色提示，不会崩
- 键盘直接输入：数字键、`+ - * /`、`Enter`（=）、`Backspace`（退格）、`Esc`（清零）
- 「复制」按钮把当前结果写进系统剪贴板（走宿主的 `IClipboardService`）
- 配色跟随宿主主题（浅色 / 深色）

<img src="docs/preview-dark.png" width="260" alt="深色主题下的计算器面板" />

## 开发依据

按官方文档 [插件概览](https://docs.iccce.ink/cn/dev/plugin/overview) / [UI 集成](https://docs.iccce.ink/cn/dev/plugin/ui-integration) 实现，关键结论有三条：

1. **「组件库」= 悬浮工具栏的组件**。插件往主界面塞东西只有一条正规途径：`IPluginHost.RegisterToolbarItem()`，宿主会把这个组件写进当前激活的工具栏布局，并在设置的组件列表里显示它。
2. **按钮视图必须是 `ToolbarImageButton`**（`InkCanvas.Controls`）。宿主用 `view is ToolbarImageButton` 判断要不要套 58 DIP 的方形胶囊样式，弹窗也是在这个控件上接线的；返回别的控件不会触发弹窗。
3. **给 `PopupContentFactory` 赋值就够了**，弹窗、定位、动画、焦点都由宿主包装器处理，插件不用自己 `new Popup`。

插件项的 `IconKey` 恒为 `null`，用不了宿主内置字体图标，所以图标是内联的 `IconGeometry` 矢量路径（24×24，EvenOdd 挖孔）。

## 目录结构

```
ICC-CE-CALC/
├─ ICCCalc.csproj              插件项目（net6.0-windows10.0.19041.0 + WPF）
├─ manifest.json               插件清单（Id / 版本 / 入口程序集 / 兼容性）
├─ CalculatorPlugin.cs         插件入口：[PluginEntrance] 类，注册工具栏组件
├─ Core/
│  └─ CalculatorEngine.cs      表达式求值（递归下降，无第三方依赖）
├─ UI/
│  ├─ CalculatorPopup.xaml     计算器面板界面
│  ├─ CalculatorPopup.xaml.cs  输入状态机、键盘映射、复制、关闭弹窗
│  └─ Palette.cs               浅色 / 深色两套配色
├─ build.ps1                   编译 + 组装 + 校验 .icpx
├─ install.ps1                 安装到 ICC-CE（自动识别安装目录）
└─ docs/                       预览图
```

## 环境要求

- Windows 10 1903 及以上
- .NET SDK 6.0 或更高（实测 .NET SDK 11 也能编译 net6.0 目标）
- ICC-CE 宿主 ≥ 1.7.18（`manifest.json` 的 `MinHostVersion`）

依赖的两个程序集由宿主提供，**不会**打进插件包：

| 包 | 版本 | 说明 |
| --- | --- | --- |
| `InkCanvas.PluginSdk` | 1.7.19.10-ge8801b64a6 | 插件接口与服务抽象 |
| `InkCanvas.Controls` | 1.7.19.10-ge8801b64a6 | `ToolbarImageButton` 等共用控件 |

引用时都带了 `ExcludeAssets="runtime"`：这些 dll 由宿主提供，包内再带一份会导致类型来自不同程序集实例，加载直接失败。

## 构建与打包

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

产物：`dist\com.iccce.calculator.icpx`（约 13 KB）。

`.icpx` 就是 zip，但宿主**只接受三个文件**：`manifest.json`、入口 dll、同名 `deps.json`。`build.ps1` 只挑这三个打包，并逐条校验包内条目、检查有没有混进 `WinRT.Runtime.dll` 这类禁止分发的程序集。

## 安装

```powershell
# 自动探测 ICC-CE 安装目录，把 .icpx 丢进 PluginPackages
powershell -ExecutionPolicy Bypass -File .\install.ps1

# 或指定目录
powershell -ExecutionPolicy Bypass -File .\install.ps1 -HostDir 'D:\InkCanvasForClass'
```

宿主下次启动时会把 `PluginPackages\com.iccce.calculator.icpx` 解压到 `Plugins\com.iccce.calculator\`。

调试期想省掉打包，直接铺文件（改一行代码重新编译就能看到效果）：

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
powershell -ExecutionPolicy Bypass -File .\install.ps1 -Direct
```

手工安装也可以：把 `bin\Release\net6.0-windows10.0.19041.0\` 下的 `manifest.json`、`ICCCalc.dll`、`ICCCalc.deps.json` 三个文件复制到 `<ICC-CE 程序目录>\Plugins\com.iccce.calculator\`（目录名必须等于清单里的 `Id`）。

## 装上之后在哪看到它

- 主界面悬浮工具栏上直接多出一个计算器图标（文案「计算」），点击弹出面板 —— 插件注册时 `autoAddToActiveConfig` 默认为 `true`，宿主会自动把它写进当前工具栏配置。
- 设置 → 工具栏 → 组件列表里能找到「计算器」这一项，可以调整位置、显示规则，或者移除。
- 组件的 `Id` 是 `com.iccce.calculator.button`，会被写进 `Configs/ToolbarConfigs/<name>.json`；**发布后不要再改**，否则用户摆好的按钮会凭空消失。

## 调试

插件跑在宿主进程内，用 Visual Studio「附加到进程」选 `InkCanvasForClass.exe`，然后下断点即可。想断在 `Initialize` 上，可以在入口第一行临时加：

```csharp
System.Diagnostics.Debugger.Launch();
```

改完代码重跑 `install.ps1 -Direct` 并重启宿主。`Shutdown()` 里没有需要清理的订阅（本插件不订阅宿主事件、不加托盘菜单）。

## 兼容性说明

- 目标框架 `net6.0-windows10.0.19041.0`，对应 ICC-CE 1.7.x 的运行时；清单里 `ApiVersion` 为 `1.0.0`（主版本相同即兼容）。
- 主题通过 `IThemeService.GetEffectiveTheme()` 读取，取不到时按浅色处理 —— 接口在旧版宿主上缺失也不会导致插件加载失败。
- 剪贴板优先用 `IClipboardService`，没有该服务时回退到 WPF `Clipboard`。

## 许可

MIT
