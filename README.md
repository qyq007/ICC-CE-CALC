# ICC-CE 计算器插件

给 [InkCanvas For Class CE（ICC-CE）](https://docs.iccce.ink/) 写的一个**科学计算器**组件。

安装后，主界面悬浮工具栏的组件库里会多出一项「计算器」；点开是一个跟随宿主深浅色主题的计算器面板。面板上的键盘不是写死的——每个按键都是一个**运算符号组件**，可以在设置里自由编排，也可以塞进文件夹，文件夹里还能再放文件夹。

<img src="docs/preview-light.png" width="300" alt="浅色主题下的计算器面板" />

## 功能

### 计算能力（对齐 Windows 计算器科学模式）

| 分类 | 支持的运算 |
| --- | --- |
| 基本 | `+` `−` `×` `÷`、括号、百分号、正负号、`=`、`C` / `CE` / 退格 |
| 幂与根 | `x²` `x³` `xʸ`、`√x` `∛x` `ʸ√x`、`1/x`、`2ˣ` `10ˣ` `eˣ` |
| 对数与指数 | `ln`、`log`（底 10）、`log₂`、任意底 `log_b(真数, 底)`、`exp` |
| 三角 | `sin` `cos` `tan` `sec` `csc` `cot` 与反三角 `sin⁻¹` `cos⁻¹` `tan⁻¹` |
| 双曲 | `sinh` `cosh` `tanh` 与反双曲 `sinh⁻¹` `cosh⁻¹` `tanh⁻¹` |
| 数值处理 | `n!`（含非整数阶乘的 Γ 函数）、`|x|`、`floor` `ceil` `Int` `Frac`、`round`、`sgn`、`mod`、`Rand` |
| 常量与输入 | `π`、`e`、`EE`（×10^n）、参数分隔符 `，` |
| 角度 | 角单位 `DEG / RAD / GRAD` 一键循环、`dms`（度→度分秒）、`deg`（度分秒→度） |
| 内存 | `MC` `MR` `MS` `M+` `M−`，标题栏出现 `M` 标记表示内存非空 |

其它：输入过程实时预览结果、长结果自动缩小字号、千分位与小数位可配、除零/定义域错误红字提示且不崩、键盘可直接输入（数字、`+ - * /`、`Enter`、`Backspace`、`Esc`）。

百分号按 Windows 计算器的语义处理：`50 + 10% = 55`、`50 × 10% = 5`，而不是简单的 `/100`。

### 运算符号组件与文件夹

- 每个按键都是一个**组件**，来自内置组件库（数字、基本运算、清除、幂与根、对数与指数、三角函数、数值处理、常量、内存、角度 —— 共 69 项）。
- 组件可以放进**文件夹**，文件夹可以嵌套文件夹（默认布局里「三角 → 双曲」就是两层）。
- 每个文件夹有两种**打开方式**，在设置页的属性面板里选：
  - **覆盖键盘**（默认）：点文件夹后整块键盘换成里面的按键，顶部出现「‹ 返回」与面包屑；适合一层里按键很多的文件夹。
  - **左侧小窗**：点文件夹时在旁边（左边放不下会换右边/上方/下方）弹出一个小面板，**主键盘保持可见**，可以按完 `sin` 直接接着敲数字；小窗里再点嵌套文件夹是原地换内容，标题变成「三角 / 双曲」并出现 `‹` 返回，不会叠出第二层窗口。点面板别处、按 `Esc`、或再点同一个文件夹键都会收起。

<img src="docs/popover-light.png" width="260" alt="左侧小窗：主键盘不被盖住" /> <img src="docs/popover-nested.png" width="260" alt="小窗里进嵌套文件夹" />

- 面板里点文件夹键进入下一层；设置页里可以改文件夹名称、每行几列、打开方式、内部顺序。
- 组件可以改显示文字、对应运算、占几列（做宽按键）。

<img src="docs/preview-settings-light.png" width="620" alt="设置页：组件树、组件库、属性与预览" />

### 第一次使用会引导你去设置

- 插件初始化时如果检测到还没配置过，会发一条**可点击**的应用内通知，点开就是设置页。
- 打开计算器面板时也会在上层显示引导卡片，说明默认键盘已经按科学模式排好，并提供「去设置」/「就用默认键盘」两个出口。
- 两种方式都会把「已引导」标记写进配置，不会反复打扰。

设置页有两个入口：宿主 **设置 → 插件 → 计算器**（`GetSettingsView` 自动生成导航项），以及面板右上角的**齿轮**按钮。

齿轮按钮的跳转是有讲究的。宿主里 `IPluginUriService.OpenUri()` 只负责把 URI 派发给 `MainWindow.HandleUriCommand`，然后**无条件返回 `true`**；而 `HandleUriCommand` 的第一行是 `if (!Settings.Advanced.IsEnableUriScheme) return;`。这个开关在宿主里是无初始值的 `bool`，**默认 `false`**（即"设置 → 高级 → 启用 URI 协议"默认没开），于是请求被静默丢弃、`OpenUri` 却返回 `true`。

所以插件不能只看 `OpenUri` 的返回值，而是：

1. 反射读宿主的 `MainWindow.Settings.Advanced.IsEnableUriScheme`，明确关着就直接走独立窗口；
2. 发跳转请求后，实测 `Application.Current.Windows` 里是否真的出现了宿主设置窗（新开，或原本开着且被激活）；
3. 两者任一不成立，就打开同内容的独立窗口 `SettingsWindow`。

也就是说齿轮按钮在任何宿主配置下都点得出东西。想让它落到宿主设置页，去 **设置 → 高级** 打开「启用 URI 协议」即可。

## 默认布局（安装后即生效）

主键盘 6 列 × 5 行：

```
科学   三角   内存    ←     C     ÷
x²     √x     7      8     9     ×
1/x    xʸ     4      5     6     −
π      (      1      2     3     +
e      )      0      .     ±     =
```

- **科学**（4 列 × 5 行）：`ln` `log` `log₂` `log_b` / `eˣ` `10ˣ` `2ˣ` `EE` / `x³` `∛x` `ʸ√x` `n!` / `|x|` `floor` `ceil` `mod` / `Rand` `dms` `，` `exp`
- **三角**（4 列）：`sin` `cos` `tan` `DEG` / `sin⁻¹` `cos⁻¹` `tan⁻¹` **双曲** / `sec` `csc` `cot` `deg`
- **双曲**（4 列）：`sinh` `cosh` `tanh` / `sinh⁻¹` `cosh⁻¹` `tanh⁻¹`
- **内存**（3 列）：`MC` `MR` `MS` / `M+` `M−`

随时可以在设置页点「恢复默认布局」回到这一套。

## 配置文件

存放在宿主分配的插件配置目录，一般路径：

```
<ICC-CE 程序目录>\PluginConfigs\com.iccce.calculator\calculator-settings.json
```

`PluginConfigFolder` 为空或不可写时，退回 `%LOCALAPPDATA%\ICC-Calc\calculator-settings.json`。结构示例：

```json
{
  "Version": 2,
  "AngleUnit": "Deg",
  "DecimalPlaces": 10,
  "GroupDigits": true,
  "LivePreview": true,
  "FirstRunGuideDone": true,
  "Root": {
    "Type": "folder",
    "Label": "计算器",
    "Columns": 6,
    "Children": [
      { "Type": "folder", "Label": "三角", "Columns": 4, "OpenMode": "Popover",
        "Children": [ { "Type": "key", "Action": "sin", "Span": 1 } ] },
      { "Type": "key", "Action": "7", "Span": 1 }
    ]
  }
}
```

`Action` 就是组件库里的组件 Id（见 `Core/KeyCatalog.cs`）。`OpenMode` 只对文件夹有效，取值 `"Popover"`（左侧小窗）或省略（覆盖键盘，旧配置不用迁移）。改配置或换主题后，已经打开的面板会通过 `ConfigStore.Changed` 立即重建键盘，已经弹出的小窗也会原地重画。

## 开发依据

按官方文档 [插件概览](https://docs.iccce.ink/cn/dev/plugin/overview) / [UI 集成](https://docs.iccce.ink/cn/dev/plugin/ui-integration) 实现，几个关键结论：

1. **「组件库」= 悬浮工具栏的组件**。插件往主界面塞东西只有一条正规途径：`IPluginHost.RegisterToolbarItem()`。
2. **按钮视图必须是 `ToolbarImageButton`**（`InkCanvas.Controls`），宿主用 `view is ToolbarImageButton` 判断要不要套方形胶囊样式；给 `PopupContentFactory` 赋值就够了，弹窗、定位、动画、焦点由宿主包装器处理。
3. **插件设置页走 `PluginBase.GetSettingsView()`**。返回非 null 时，宿主在设置里自动建一个导航条目（`PluginSettings_<插件Id>`），页面加载时把返回的控件塞进 `PluginSettingsPage`。文档提到这条链路"未完全确认"，实测 1.8.0.16 的 `PluginSettingsPage.LoadPluginSettings()` 确实调用它。
4. **`PluginToolbarItemInfo.CustomSettings` 只有 ComboBox / Slider / Toggle**，做不了"树 + 文件夹"，所以编辑器只能自绘在 `GetSettingsView()` 里。
5. 宿主没有"打开设置页"的 API，但 `IPluginUriService.OpenUri("icc://settings/PluginSettings_<id>")` 可以命中同一个页面。注意它返回 `true` 只代表"已派发"，真正执行被 `Settings.Advanced.IsEnableUriScheme`（默认关闭）拦着，必须自身校验结果后再决定是否回退独立窗口。
6. **工具栏布局是宿主导出时先解析、插件后注册**。宿主启动时把保存的布局 flatten 一遍，此时插件往往还没 `RegisterToolbarItem`，解析不到的 id 会被记成 `ToolbarRegistry: 未找到条目 [xxx]` 并从布局里丢掉——表现就是"重启后工具栏上的按钮消失"。所以注册完成后要主动调一次 `MainWindow.RebuildPluginToolbars()`（`internal`，反射调用）把丢掉的那项补回来。
7. **弹窗内容会被宿主缓存复用**。关掉再点开拿到的还是同一个 `CalculatorPopup` 实例，构造函数不会重跑。所以"配置变更要立即生效"不能只靠构造函数里订阅事件，必须在 `Loaded` 里重新订阅 + 重建键盘。


8. 声明式设置里的 `ApplySettings` 字典值类型不可靠（long/int/double 都可能是），本插件不使用它。

按钮图标用内联 `IconGeometry` 矢量路径（插件项 `IconKey` 恒为 null，用不了宿主内置字体图标）。

## 目录结构

```
ICC-CE-CALC/
├─ ICCCalc.csproj              插件项目（net6.0-windows10.0.19041.0 + WPF）
├─ manifest.json               插件清单（Id / 版本 / 入口程序集 / 兼容性）
├─ CalculatorPlugin.cs         插件入口：[PluginEntrance]，注册工具栏组件 / 设置页 / 首次引导
├─ Core/
│  ├─ CalculatorEngine.cs      表达式求值（递归下降；函数、常量、角单位、格式化）
│  ├─ KeyCatalog.cs            组件库：69 个运算符号组件的定义
│  ├─ LayoutModel.cs           布局树（按键 / 文件夹）与默认布局
│  └─ CalcConfig.cs            配置读写 + 变更通知
├─ UI/
│  ├─ KeypadRenderer.cs        按布局树生成按键网格（面板与预览共用）
│  ├─ CalculatorPopup.xaml     计算器面板界面
│  ├─ CalculatorPopup.xaml.cs  输入状态机、文件夹导航、内存、键盘映射、首次引导
│  ├─ SettingsView.xaml        设置页（组件树 / 组件库 / 属性 / 预览）
│  ├─ SettingsView.xaml.cs     编辑操作与即时保存
│  ├─ SettingsWindow.xaml      独立设置窗口（齿轮按钮的兜底入口）
│  └─ Palette.cs               浅色 / 深色两套配色
├─ build.ps1                   编译 + 组装 + 校验 .icpx
├─ install.ps1                 安装到 ICC-CE（自动识别安装目录）
└─ docs/                       预览图
```

## 环境要求

- Windows 10 1903 及以上
- .NET SDK 6.0 或更高（实测 .NET SDK 8 / 10 也能编译 net6.0 目标）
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

产物：`dist\com.iccce.calculator.icpx`。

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

- 主界面悬浮工具栏上直接多出一个计算器图标（文案「计算」），点击弹出面板。
- **设置 → 插件 → 计算器**：组件与按键的配置页（组件树、组件库、属性、主键盘预览）。
- 面板右上角齿轮：同一页的快捷入口。
- 设置 → 工具栏 → 组件列表里能找到「计算器」这一项，可以调整位置、显示规则，或者移除。

组件的 `Id` 是 `com.iccce.calculator.button`，会被写进 `Configs/ToolbarConfigs/<name>.json`；**发布后不要再改**，否则用户摆好的按钮会凭空消失。

## 调试

插件跑在宿主进程内，用 Visual Studio「附加到进程」选 `InkCanvasForClass.exe`，然后下断点即可。想断在 `Initialize` 上，可以在入口第一行临时加：

```csharp
System.Diagnostics.Debugger.Launch();
```

改完代码重跑 `install.ps1 -Direct` 并重启宿主。`Shutdown()` 里会关掉可能还开着的设置窗口。

## 兼容性说明

- 目标框架 `net6.0-windows10.0.19041.0`，对应 ICC-CE 1.7.x/1.8.x 的运行时；清单里 `ApiVersion` 为 `1.0.0`（主版本相同即兼容）。
- 主题通过 `IThemeService.GetEffectiveTheme()` 读取，取不到时按浅色处理 —— 接口在旧版宿主上缺失也不会导致插件加载失败。
- 剪贴板优先用 `IClipboardService`，没有该服务时回退到 WPF `Clipboard`。
- 设置页的输入框 / 下拉框 / 复选框都是自绘模板：WPF 默认控件在深色主题下会变白，且 `Trigger` 里不能用 `DynamicResource`，所以"选中/悬停"用控件层切换实现。

## 许可

MIT
