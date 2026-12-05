using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Effects;
using ICCCalc.Core;

namespace ICCCalc.UI
{
    /// <summary>
    /// 文件夹的「左侧小窗」打开方式（内部 UI 助手，公开只是为了离屏渲染测试能直接构建面板）。
    ///
    /// 点文件夹时在它的左边（左边放不下就右边 / 上方 / 下方）弹一个小面板，
    /// 主键盘保持可见——这样按 sin 之后可以直接接着敲数字，不用来回「返回」。
    ///
    /// 面板内部自己带一层导航（‹ 返回）：小窗里再点嵌套文件夹时，是原地换内容，
    /// 不会叠出第二层窗口，也就不用处理「弹窗套弹窗」那套关闭时序。
    /// </summary>
    public sealed class FolderPopover
    {
        private const double EdgeGap = 10;
        private const double MinWidth = 132;
        private const double MaxPanelHeight = 340;

        private static ControlTemplate _flatTemplate;

        private readonly Popup _popup;
        private readonly Palette _palette;
        private readonly double _keyHeight;
        private readonly Action<KeyAction> _onKey;
        private readonly List<LayoutNode> _path = new List<LayoutNode>();

        private FrameworkElement _anchor;

        public FolderPopover(Popup popup, Palette palette, double keyHeight, Action<KeyAction> onKey)
        {
            _popup = popup;
            _palette = palette ?? Palette.Light();
            _keyHeight = keyHeight;
            _onKey = onKey;

            _popup.Placement = PlacementMode.Custom;
            _popup.CustomPopupPlacementCallback = Place;
            _popup.Closed += (s, e) => Closed?.Invoke();
        }

        /// <summary>小窗被关掉（含点卡片外面）时触发。</summary>
        public event Action Closed;

        public bool IsOpen => _popup.IsOpen;

        /// <summary>当前小窗展示的文件夹（根不是它，是它展示的那一层）。</summary>
        public LayoutNode CurrentFolder => _path.Count == 0 ? null : _path[_path.Count - 1];

        /// <summary>小窗是不是正停在这个文件夹、这个锚点上（用于「再点一次收起」）。</summary>
        public bool IsShowingFor(LayoutNode folder, FrameworkElement anchor)
        {
            return _popup.IsOpen
                   && ReferenceEquals(CurrentFolder, folder)
                   && ReferenceEquals(_anchor, anchor);
        }

        /// <summary>鼠标此刻是不是正压在小窗上（真实输入时比视觉树更可靠）。</summary>
        public bool IsPointerOver
        {
            get
            {
                if (!_popup.IsOpen) return false;
                var child = _popup.Child as UIElement;
                return child != null && child.IsMouseOver;
            }
        }

        /// <summary>
        /// 这个元素是不是长在小窗里面。
        /// 弹窗里的事件会顺着逻辑父链回流到面板，主面板「点别处收起」必须能认出「这是小窗自己的东西」，
        /// 否则点小窗里的按键 / 嵌套文件夹时，小窗会先被收掉，看起来就是「点不开」。
        /// </summary>
        public bool Contains(DependencyObject source)
        {
            DependencyObject node = source;

            while (node != null)
            {
                if (ReferenceEquals(node, _popup.Child)) return true;

                node = node is Visual || node is System.Windows.Media.Media3D.Visual3D
                    ? VisualTreeHelper.GetParent(node)
                    : LogicalTreeHelper.GetParent(node);
            }

            return false;
        }

        /// <summary>在 anchor 旁边打开 folder（并重置内部导航）。</summary>
        public void Open(LayoutNode folder, FrameworkElement anchor)
        {
            if (folder == null || anchor == null) return;

            _path.Clear();
            _path.Add(folder);
            _anchor = anchor;

            _popup.PlacementTarget = anchor;
            Render();
            _popup.IsOpen = true;
        }

        /// <summary>配置改了（例如角单位、文件夹改名）：原地重画，不闪一下。</summary>
        public void Refresh()
        {
            if (!_popup.IsOpen) return;
            Render();
        }

        public void Close()
        {
            if (_popup.IsOpen) _popup.IsOpen = false;
            _path.Clear();
            _anchor = null;
        }

        // ───────────────────────────── 内部导航 ─────────────────────────────

        private void NavigateInto(LayoutNode folder)
        {
            if (folder == null || !folder.IsFolder) return;
            _path.Add(folder);
            Render();
        }

        private void NavigateBack()
        {
            if (_path.Count <= 1) return;
            _path.RemoveAt(_path.Count - 1);
            Render();
        }

        // ───────────────────────────── 定位 ─────────────────────────────

        /// <summary>
        /// 候选位置：左边 → 右边 → 上方 → 下方。
        /// WPF 会自己挑第一个能完整放进屏幕的那个，所以小窗永远按「优先在左」来。
        /// </summary>
        private CustomPopupPlacement[] Place(Size popupSize, Size targetSize, Point offset)
        {
            double middleY = (targetSize.Height - popupSize.Height) / 2;
            double middleX = (targetSize.Width - popupSize.Width) / 2;

            return new[]
            {
                new CustomPopupPlacement(
                    new Point(-popupSize.Width - EdgeGap, middleY), PopupPrimaryAxis.Horizontal),
                new CustomPopupPlacement(
                    new Point(targetSize.Width + EdgeGap, middleY), PopupPrimaryAxis.Horizontal),
                new CustomPopupPlacement(
                    new Point(middleX, -popupSize.Height - EdgeGap), PopupPrimaryAxis.Vertical),
                new CustomPopupPlacement(
                    new Point(middleX, targetSize.Height + EdgeGap), PopupPrimaryAxis.Vertical)
            };
        }

        // ───────────────────────────── 渲染 ─────────────────────────────

        private void Render()
        {
            LayoutNode folder = CurrentFolder;
            if (folder == null) return;

            _popup.Child = BuildCard(folder);
        }

        private FrameworkElement BuildCard(LayoutNode folder)
        {
            var body = new StackPanel();

            body.Children.Add(BuildHeader(folder));

            var keys = KeypadRenderer.Build(folder, _palette, _keyHeight, OnKeyClick);
            keys.Margin = new Thickness(-2.5, 0, -2.5, 0);

            var scroller = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                MaxHeight = MaxPanelHeight,
                Content = keys
            };

            body.Children.Add(scroller);

            if (folder.Children == null || folder.Children.Count == 0)
            {
                body.Children.Add(new TextBlock
                {
                    Text = "这个文件夹还是空的",
                    Foreground = _palette.SubtleForeground,
                    FontSize = 11.5,
                    Margin = new Thickness(2, 6, 2, 2)
                });
            }

            double width = Math.Max(MinWidth, Math.Min(folder.EffectiveColumns, 5) * 50 + 22);

            var card = new Border
            {
                Width = width,
                Background = _palette.CardBackground,
                BorderBrush = _palette.CardBorder,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(10, 9, 10, 10),
                Effect = new DropShadowEffect
                {
                    BlurRadius = 18,
                    ShadowDepth = 2,
                    Direction = 270,
                    Opacity = 0.16,
                    Color = Colors.Black
                },
                Child = body
            };

            return card;
        }

        /// <summary>
        /// 只管画出「一层文件夹的小窗外观」，不碰弹窗。
        /// 设置页预览、截图导出都走这里，保证看到的就是弹出来的那个东西。
        /// </summary>
        /// <param name="folder">要画的文件夹。</param>
        /// <param name="parent">上一层的文件夹（传了就画成「返回上一层」的嵌套态）。</param>
        public FrameworkElement BuildPanel(LayoutNode folder, LayoutNode parent = null)
        {
            if (folder == null) return new Border();

            _path.Clear();
            if (parent != null) _path.Add(parent);
            _path.Add(folder);
            return BuildCard(folder);
        }

        private FrameworkElement BuildHeader(LayoutNode folder)
        {
            var header = new Grid { Margin = new Thickness(0, 0, 0, 5) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            bool nested = _path.Count > 1;

            var back = new Button
            {
                Content = "‹",
                FontSize = 15,
                Style = FlatButtonStyle(16),
                Margin = new Thickness(-3, -3, 2, -3),
                ToolTip = "回到上一层",
                Visibility = nested ? Visibility.Visible : Visibility.Collapsed
            };

            back.Click += (s, e) => NavigateBack();
            Grid.SetColumn(back, 0);
            header.Children.Add(back);

            string title = nested
                ? _path[_path.Count - 2].DisplayLabel() + " / " + folder.DisplayLabel()
                : folder.DisplayLabel();

            var text = new TextBlock
            {
                Text = title,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = _palette.TitleForeground,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(nested ? 2 : 4, 0, 4, 0)
            };

            Grid.SetColumn(text, 1);
            header.Children.Add(text);

            var close = new Button
            {
                Content = "✕",
                FontSize = 11,
                Style = FlatButtonStyle(11),
                Margin = new Thickness(2, -3, -3, -3),
                ToolTip = "收起"
            };

            close.Click += (s, e) => Close();
            Grid.SetColumn(close, 2);
            header.Children.Add(close);

            return header;
        }

        private void OnKeyClick(LayoutNode node, FrameworkElement anchor)
        {
            if (node == null) return;

            if (node.IsFolder)
            {
                // 小窗里再进文件夹：原地换内容，不叠窗口
                NavigateInto(node);
                return;
            }

            KeyAction action = node.Key;
            if (action == null) return;

            // 交给面板去执行：插字符 / 算结果 / 切换角单位都由主面板统一处理
            _onKey?.Invoke(action);
        }

        // ───────────────────────────── 小控件样式 ─────────────────────────────

        private Style FlatButtonStyle(double fontSize)
        {
            var style = new Style(typeof(Button));

            style.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
            style.Setters.Add(new Setter(Control.ForegroundProperty, _palette.SubtleForeground));
            style.Setters.Add(new Setter(Control.BorderBrushProperty, Brushes.Transparent));
            style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0)));
            style.Setters.Add(new Setter(Control.FontFamilyProperty, new FontFamily("Microsoft YaHei UI, Segoe UI")));
            style.Setters.Add(new Setter(Control.FontSizeProperty, fontSize));
            style.Setters.Add(new Setter(Control.CursorProperty, Cursors.Hand));
            style.Setters.Add(new Setter(Control.FocusableProperty, false));
            style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(5, 1, 5, 1)));
            style.Setters.Add(new Setter(Control.TemplateProperty, FlatTemplate));

            var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Control.BackgroundProperty, _palette.ChromeHover));
            hover.Setters.Add(new Setter(Control.ForegroundProperty, _palette.TitleForeground));
            style.Triggers.Add(hover);

            return style;
        }

        private static ControlTemplate FlatTemplate
        {
            get
            {
                if (_flatTemplate == null)
                {
                    const string xaml =
                        "<ControlTemplate TargetType=\"{x:Type Button}\" " +
                        "xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" " +
                        "xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\">" +
                        "<Border Background=\"{TemplateBinding Background}\" CornerRadius=\"6\" " +
                        "Padding=\"{TemplateBinding Padding}\" SnapsToDevicePixels=\"True\">" +
                        "<ContentPresenter HorizontalAlignment=\"Center\" VerticalAlignment=\"Center\" />" +
                        "</Border></ControlTemplate>";

                    _flatTemplate = (ControlTemplate)XamlReader.Parse(xaml);
                }

                return _flatTemplate;
            }
        }
    }
}
