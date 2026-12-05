using System.Windows;
using System.Windows.Media;

namespace ICCCalc.UI
{
    /// <summary>
    /// 独立设置窗口：面板标题栏上的齿轮按钮走这里。
    /// 内容与宿主设置页里嵌的是同一个 <see cref="SettingsView"/>，功能完全一致。
    /// </summary>
    public partial class SettingsWindow : Window
    {
        public SettingsWindow() : this(Palette.Light())
        {
        }

        public SettingsWindow(Palette palette)
        {
            InitializeComponent();

            Palette resolved = palette ?? Palette.Light();
            ApplyPalette(resolved);

            Host.Content = new SettingsView(resolved);
        }

        public void ApplyPalette(Palette palette)
        {
            if (palette == null) return;

            Background = palette.SectionBackground;
            RootGrid.Background = palette.SectionBackground;
        }
    }
}
