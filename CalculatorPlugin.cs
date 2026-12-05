using System;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using ICCCalc.Core;
using ICCCalc.UI;
using Ink_Canvas.Controls;
using Ink_Canvas.Plugins;
using Microsoft.Extensions.DependencyInjection;

namespace ICCCalc
{
    /// <summary>
    /// ICC-CE 计算器插件入口。
    ///
    /// 宿主启动时扫描 Plugins/com.iccce.calculator/ICCCalc.dll，找到带 [PluginEntrance] 的类并调用 Initialize。
    /// 插件做三件事：
    /// 1. 往工具栏组件库注册「计算器」组件（点开是科学计算器面板）；
    /// 2. 通过 <see cref="GetSettingsView"/> 提供设置页，让用户编排运算符号组件与文件夹；
    /// 3. 首次使用时引导用户去配置。
    /// </summary>
    [PluginEntrance]
    public class CalculatorPlugin : PluginBase
    {
        /// <summary>
        /// 工具栏组件 Id。这个值会被写进用户的工具栏布局配置，
        /// 一旦发布就不要再改，否则用户界面上已经摆好的按钮会消失。
        /// </summary>
        private const string ToolbarItemId = "com.iccce.calculator.button";

        private const string PluginId = "com.iccce.calculator";

        /// <summary>
        /// 计算器图标（24×24 视图框，实心填充 + EvenOdd 挖出显示屏与按键）。
        /// 插件项不支持宿主内置字体图标，只能用 IconGeometry 矢量路径。
        /// </summary>
        private const string CalculatorIcon =
            "M7,2 H17 A3,3 0 0 1 20,5 V19 A3,3 0 0 1 17,22 H7 A3,3 0 0 1 4,19 V5 A3,3 0 0 1 7,2 Z " +
            "M7,5 H17 V9 H7 Z " +
            "M7,11 H9.4 V13.4 H7 Z M10.8,11 H13.2 V13.4 H10.8 Z M14.6,11 H17 V13.4 H14.6 Z " +
            "M7,15 H9.4 V17.4 H7 Z M10.8,15 H13.2 V17.4 H10.8 Z M14.6,15 H17 V17.4 H14.6 Z";

        private SettingsWindow _settingsWindow;

        public override void Initialize(IPluginHost host, IServiceCollection services)
        {
            // 必须先调 base：Host 属性、Log()、GetService<T>() 都依赖它
            base.Initialize(host, services);

            ConfigStore.Logger = Log;
            ConfigStore.Initialize(PluginConfigFolder);

            host.RegisterToolbarItem(new PluginToolbarItemInfo
            {
                Id = ToolbarItemId,
                DisplayName = "计算器",
                Description = "科学计算器面板，键盘上的运算组件可在设置里自由编排，支持文件夹嵌套",
                IconGeometry = CalculatorIcon,
                ViewFactory = CreateToolbarButton,
                ApplyOrientation = ApplyOrientation,
                PopupContentFactory = CreatePopupContent
            });

            Log("计算器插件初始化完成，已注册工具栏组件 " + ToolbarItemId
                + "，配置文件：" + ConfigStore.FilePath);

            // 宿主启动时会先把保存的工具栏布局解析一遍，而这时插件往往还没注册好，
            // 解析不到 [com.iccce.calculator.button] 就直接把这一项丢了（宿主日志会写
            // 「ToolbarRegistry: 未找到条目」），表现就是重启后工具栏上的计算器按钮消失。
            // 注册完之后主动请宿主重建一次，把丢掉的那一项补回来。
            Application.Current?.Dispatcher.BeginInvoke(new Action(RequestToolbarRebuild),
                DispatcherPriority.ApplicationIdle);

            // 首次使用引导：等宿主把所有插件都初始化完（服务这时才齐全）再弹通知
            Application.Current?.Dispatcher.BeginInvoke(new Action(ShowFirstRunNotice),
                DispatcherPriority.ApplicationIdle);
        }

        /// <summary>
        /// 请求宿主重建一次插件工具栏（MainWindow.RebuildPluginToolbars，宿主管线内部方法，
        /// 没有公开 API，只能反射调用）。拿不到就安静跳过，不影响其它功能。
        /// </summary>
        private void RequestToolbarRebuild()
        {
            try
            {
                Window main = Application.Current?.MainWindow;
                if (main == null) return;

                MethodInfo rebuild = main.GetType().GetMethod(
                    "RebuildPluginToolbars",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

                if (rebuild == null)
                {
                    Log("宿主未提供 RebuildPluginToolbars，跳过工具栏重建");
                    return;
                }

                rebuild.Invoke(main, null);
                Log("已请宿主重建插件工具栏，确保计算器按钮在位");
            }
            catch (Exception ex)
            {
                LogError("请求重建插件工具栏失败", ex);
            }
        }

        public override void Shutdown()
        {
            try
            {
                _settingsWindow?.Close();
            }
            catch
            {
                // 宿主退出时窗口可能已经被关了
            }

            _settingsWindow = null;
            Log("计算器插件已卸载");
        }

        /// <summary>
        /// 宿主设置页（设置 → 插件 → 计算器）会调用这个方法拿设置视图。
        /// 返回非 null 时，宿主会自动在设置里给插件建一个导航条目。
        /// </summary>
        public override object GetSettingsView()
        {
            return new SettingsView(ResolvePalette());
        }

        // ───────────────────────────── 工具栏按钮 ─────────────────────────────

        /// <summary>
        /// 构建工具栏按钮。宿主用 `view is ToolbarImageButton` 判断是否走按钮样式，
        /// 所以这里必须返回 ToolbarImageButton，点击弹窗也由宿主在这个控件上接线。
        /// </summary>
        private FrameworkElement CreateToolbarButton()
        {
            Palette palette = ResolvePalette();
            Brush iconBrush = palette.ResultForeground;

            var drawing = new GeometryDrawing
            {
                Geometry = Geometry.Parse(CalculatorIcon),
                Brush = iconBrush
            };
            drawing.Freeze();

            return new ToolbarImageButton
            {
                Label = "计算",
                IconGeometryDrawing = drawing,
                IconBrush = iconBrush,
                LabelBrush = palette.ResultForeground,
                LabelFontSize = 9.5,
                IconHeight = 21
            };
        }

        private FrameworkElement CreatePopupContent()
        {
            var popup = new CalculatorPopup(GetService<IClipboardService>(), OpenSettings);
            popup.ApplyPalette(ResolvePalette());
            return popup;
        }

        private static void ApplyOrientation(FrameworkElement view, Orientation orientation)
        {
            if (view is ToolbarImageButton button)
                button.ApplyOrientation(orientation == Orientation.Vertical);
        }

        // ───────────────────────────── 设置入口 ─────────────────────────────

        /// <summary>
        /// 打开设置。优先让宿主跳到「设置 → 插件 → 计算器」那一页；
        /// 跳不过去（宿主关了 URI 协议 / 该页未注册 / 早期版本）就退回落插件自带的设置窗口，内容完全一样。
        /// </summary>
        public void OpenSettings()
        {
            if (!ConfigStore.Current.FirstRunGuideDone)
            {
                ConfigStore.Current.FirstRunGuideDone = true;
                ConfigStore.Save();
            }

            if (TryOpenHostSettingsPage())
            {
                Log("已在宿主设置页中打开计算器配置");
                return;
            }

            Log("宿主设置页跳转不可用，改用插件内置设置窗口");
            ShowSettingsWindow();
        }

        /// <summary>
        /// 尝试让宿主打开插件设置页，返回是否**确实打开了**。
        ///
        /// 这里不能只看 IPluginUriService.OpenUri 的返回值：宿主实现里它只负责把 URI 派发给
        /// MainWindow.HandleUriCommand 并 return true，而 HandleUriCommand 的第一行就是
        /// `if (!Settings.Advanced.IsEnableUriScheme) return;`。该开关在宿主里是无初始值的 bool，
        /// 默认为 false（本机 Settings.json 也是 "isEnableUriScheme": false），
        /// 于是请求被静默丢弃、OpenUri 却返回 true —— 表现出来就是「点设置没反应」。
        ///
        /// 所以这里做三重确认：① 先读宿主开关；② 发请求；③ 实测宿主设置窗是否真的出现/被激活。
        /// </summary>
        private bool TryOpenHostSettingsPage()
        {
            try
            {
                bool? schemeEnabled = ReadHostUriSchemeEnabled();
                if (schemeEnabled == false)
                {
                    Log("宿主的「启用 URI 协议」处于关闭状态，跳过设置页跳转");
                    return false;
                }

                IPluginUriService uri = GetService<IPluginUriService>();
                if (uri == null)
                {
                    Log("宿主没有提供 IPluginUriService，跳过设置页跳转");
                    return false;
                }

                bool existedBefore = FindHostSettingsWindow() != null;

                if (!uri.OpenUri("icc://settings/PluginSettings_" + PluginId))
                    return false;

                Window hostSettings = FindHostSettingsWindow();
                if (hostSettings == null)
                    return false;               // 请求被吞了，窗口没出现

                if (!existedBefore)
                    return true;                // 新开了一个宿主设置窗 = 成功

                return hostSettings.IsActive;   // 本来就开着，看它是否被激活
            }
            catch (Exception ex)
            {
                LogError("尝试打开宿主设置页时出错，改用独立窗口", ex);
                return false;
            }
        }

        /// <summary>
        /// 读宿主「设置 → 高级 → 启用 URI 协议」开关。
        /// 宿主没暴露这个设置的服务，只能顺着 MainWindow.Settings.Advanced.IsEnableUriScheme 反射读；
        /// 读不到（宿主改了字段名/结构）就返回 null，交给后面的窗口实测兜底。
        /// </summary>
        private static bool? ReadHostUriSchemeEnabled()
        {
            try
            {
                Window main = Application.Current?.MainWindow;
                Type mainType = main?.GetType();
                if (mainType == null)
                    return null;

                PropertyInfo settingsProp = mainType.GetProperty(
                    "Settings",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance);
                if (settingsProp == null)
                    return null;

                MethodInfo getter = settingsProp.GetGetMethod(nonPublic: true);
                object settings = getter == null
                    ? null
                    : getter.IsStatic ? settingsProp.GetValue(null, null) : settingsProp.GetValue(main, null);

                object advanced = settings?.GetType()
                    .GetProperty("Advanced", BindingFlags.Public | BindingFlags.Instance)?.GetValue(settings);


                object flag = advanced?.GetType()
                    .GetProperty("IsEnableUriScheme", BindingFlags.Public | BindingFlags.Instance)?.GetValue(advanced);

                return flag is bool enabled ? enabled : (bool?)null;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>找宿主的设置窗口（排除插件自己的 SettingsWindow）。</summary>
        private static Window FindHostSettingsWindow()
        {
            Application app = Application.Current;
            if (app == null)
                return null;

            Type ownAssemblyType = typeof(CalculatorPlugin);

            foreach (Window window in app.Windows)
            {
                if (window == null || !window.IsVisible)
                    continue;
                if (window.GetType().Assembly == ownAssemblyType.Assembly)
                    continue;                   // 这是插件自己的窗口
                if (window.GetType().Name == "SettingsWindow")
                    return window;
            }

            return null;
        }

        private void ShowSettingsWindow()
        {
            Application app = Application.Current;

            if (app == null)
            {
                Log("没有 WPF Application，无法打开设置窗口");
                return;
            }

            if (!app.Dispatcher.CheckAccess())
            {
                app.Dispatcher.BeginInvoke(new Action(ShowSettingsWindow));
                return;
            }

            if (_settingsWindow != null)
            {
                _settingsWindow.Activate();
                return;
            }

            _settingsWindow = new SettingsWindow(ResolvePalette());

            Window owner = app.MainWindow;
            if (owner != null && !ReferenceEquals(owner, _settingsWindow))
                _settingsWindow.Owner = owner;

            _settingsWindow.Closed += (s, e) => _settingsWindow = null;
            _settingsWindow.Show();
            _settingsWindow.Activate();
        }

        /// <summary>首次使用时给一条可点击的通知，点开就是设置页。</summary>
        private void ShowFirstRunNotice()
        {
            try
            {
                if (ConfigStore.Current.FirstRunGuideDone) return;

                INotificationService notify = GetService<INotificationService>();
                if (notify == null) return;

                notify.Show("计算器：先配一套顺手的按键",
                    "首次使用建议打开设置：把常用运算摆成按键，用文件夹收纳，文件夹里还能再放文件夹。",
                    NotificationLevel.Info,
                    OpenSettings);
            }
            catch (Exception ex)
            {
                LogError("首次使用通知失败", ex);
            }
        }

        // ───────────────────────────── 主题 ─────────────────────────────

        /// <summary>
        /// 跟随宿主主题取配色。取不到主题服务时按浅色处理。
        /// </summary>
        private Palette ResolvePalette()
        {
            try
            {
                var theme = GetService<IThemeService>();
                if (theme != null && theme.GetEffectiveTheme() == PluginTheme.Dark)
                    return Palette.Dark();
            }
            catch
            {
                // 旧版宿主可能没有 IThemeService，忽略即可
            }

            return Palette.Light();
        }
    }
}
