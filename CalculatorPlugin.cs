using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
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
    /// 插件只做一件事：向主界面工具栏的组件库注册一个「计算器」组件。
    /// </summary>
    [PluginEntrance]
    public class CalculatorPlugin : PluginBase
    {
        /// <summary>
        /// 工具栏组件 Id。这个值会被写进用户的工具栏布局配置，
        /// 一旦发布就不要再改，否则用户界面上已经摆好的按钮会消失。
        /// </summary>
        private const string ToolbarItemId = "com.iccce.calculator.button";

        /// <summary>
        /// 计算器图标（24×24 视图框，实心填充 + EvenOdd 挖出显示屏与按键）。
        /// 插件项不支持宿主内置字体图标，只能用 IconGeometry 矢量路径。
        /// </summary>
        private const string CalculatorIcon =
            "M7,2 H17 A3,3 0 0 1 20,5 V19 A3,3 0 0 1 17,22 H7 A3,3 0 0 1 4,19 V5 A3,3 0 0 1 7,2 Z " +
            "M7,5 H17 V9 H7 Z " +
            "M7,11 H9.4 V13.4 H7 Z M10.8,11 H13.2 V13.4 H10.8 Z M14.6,11 H17 V13.4 H14.6 Z " +
            "M7,15 H9.4 V17.4 H7 Z M10.8,15 H13.2 V17.4 H10.8 Z M14.6,15 H17 V17.4 H14.6 Z";

        public override void Initialize(IPluginHost host, IServiceCollection services)
        {
            // 必须先调 base：Host 属性、Log()、GetService<T>() 都依赖它
            base.Initialize(host, services);

            host.RegisterToolbarItem(new PluginToolbarItemInfo
            {
                Id = ToolbarItemId,
                DisplayName = "计算器",
                Description = "打开计算器面板，支持四则运算、括号与百分号",
                IconGeometry = CalculatorIcon,
                ViewFactory = CreateToolbarButton,
                ApplyOrientation = ApplyOrientation,
                PopupContentFactory = CreatePopupContent
            });

            Log("计算器插件初始化完成，已注册工具栏组件 " + ToolbarItemId);
        }

        public override void Shutdown()
        {
            // 没有订阅宿主事件、没有托盘菜单，无需清理
            Log("计算器插件已卸载");
        }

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
            var popup = new CalculatorPopup(GetService<IClipboardService>());
            popup.ApplyPalette(ResolvePalette());
            return popup;
        }

        private static void ApplyOrientation(FrameworkElement view, Orientation orientation)
        {
            if (view is ToolbarImageButton button)
                button.ApplyOrientation(orientation == Orientation.Vertical);
        }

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
