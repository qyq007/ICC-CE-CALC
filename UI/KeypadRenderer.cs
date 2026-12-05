using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using ICCCalc.Core;

namespace ICCCalc.UI
{
    /// <summary>
    /// 把布局树里的一层文件夹渲染成按键网格。
    /// 面板和设置页里的预览共用同一套渲染，保证「设置里看到的」就是「面板里按到的」。
    /// </summary>
    public static class KeypadRenderer
    {
        private const string FontFamilyName = "Microsoft YaHei UI, Segoe UI";

        /// <summary>按键被点时回调，带上按钮本身——「左侧小窗」要拿它当定位锚点。</summary>
        public delegate void KeyClickHandler(LayoutNode node, FrameworkElement anchor);

        /// <summary>文件夹图标（14×14 视图框）。</summary>
        private const string FolderIcon =
            "M1.4,3.2 A1.2,1.2 0 0 1 2.6,2 H5.6 L7,3.4 H11.4 A1.2,1.2 0 0 1 12.6,4.6 V10.8 " +
            "A1.2,1.2 0 0 1 11.4,12 H2.6 A1.2,1.2 0 0 1 1.4,10.8 Z";

        private static ControlTemplate _keyTemplate;

        private static ControlTemplate KeyTemplate
        {
            get
            {
                if (_keyTemplate == null)
                {
                    const string xaml =
                        "<ControlTemplate TargetType=\"{x:Type Button}\" " +
                        "xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" " +
                        "xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\">" +
                        "<Border Background=\"{TemplateBinding Background}\" " +
                        "BorderBrush=\"{TemplateBinding BorderBrush}\" " +
                        "BorderThickness=\"{TemplateBinding BorderThickness}\" " +
                        "CornerRadius=\"9\" SnapsToDevicePixels=\"True\">" +
                        "<ContentPresenter HorizontalAlignment=\"Center\" VerticalAlignment=\"Center\" />" +
                        "</Border></ControlTemplate>";

                    _keyTemplate = (ControlTemplate)XamlReader.Parse(xaml);
                }

                return _keyTemplate;
            }
        }

        /// <summary>
        /// 渲染一层文件夹。
        /// </summary>
        /// <param name="folder">要渲染的文件夹节点。</param>
        /// <param name="palette">当前配色。</param>
        /// <param name="keyHeight">按键高度。</param>
        /// <param name="onClick">按键被点击时回调。</param>
        public static Grid Build(LayoutNode folder, Palette palette, double keyHeight, Action<LayoutNode> onClick)
        {
            return Build(folder, palette, keyHeight,
                onClick == null ? null : new KeyClickHandler((node, anchor) => onClick(node)));
        }

        /// <summary>
        /// 渲染一层文件夹（带锚点版本）。
        /// </summary>
        /// <param name="folder">要渲染的文件夹节点。</param>
        /// <param name="palette">当前配色。</param>
        /// <param name="keyHeight">按键高度。</param>
        /// <param name="onClick">按键被点击时回调，第二个参数是被点的按钮。</param>
        public static Grid Build(LayoutNode folder, Palette palette, double keyHeight, KeyClickHandler onClick)
        {
            var grid = new Grid
            {
                SnapsToDevicePixels = true,
                UseLayoutRounding = true,
                HorizontalAlignment = HorizontalAlignment.Stretch
            };

            if (folder == null) return grid;

            palette = palette ?? Palette.Light();

            int columns = folder.EffectiveColumns;
            for (int i = 0; i < columns; i++)
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            int row = 0;
            int column = 0;
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            foreach (LayoutNode node in folder.Children)
            {
                if (node == null) continue;

                int span = node.IsFolder ? 1 : Math.Max(1, Math.Min(node.Span, columns));
                if (column + span > columns)
                {
                    row++;
                    column = 0;
                    grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                }

                Button button = CreateButton(node, palette, keyHeight, onClick);
                Grid.SetRow(button, row);
                Grid.SetColumn(button, column);
                Grid.SetColumnSpan(button, span);

                grid.Children.Add(button);

                column += span;
                if (column >= columns)
                {
                    column = 0;
                    row++;
                    grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                }
            }

            return grid;
        }

        /// <summary>网格里有多少个按键（含文件夹键），设置界面用来显示统计。</summary>
        public static int CountKeys(LayoutNode folder)
        {
            if (folder == null || folder.Children == null) return 0;

            int count = 0;
            foreach (LayoutNode node in folder.Children)
            {
                if (node == null) continue;
                count += node.IsFolder ? 1 + CountKeys(node) : 1;
            }

            return count;
        }

        private static Button CreateButton(LayoutNode node, Palette palette, double height, KeyClickHandler onClick)
        {
            var button = new Button
            {
                Height = height,
                Margin = new Thickness(2.5),
                Tag = node,
                Focusable = false,
                Cursor = System.Windows.Input.Cursors.Hand,
                Style = node.IsFolder ? FolderStyle(palette) : BuildKeyStyle(node, palette)
            };

            if (node.IsFolder)
                button.Content = FolderContent(node, palette);
            else
                button.Content = LabelText(node);

            button.ToolTip = Tooltip(node);

            button.Click += (s, e) => onClick?.Invoke(node, button);
            return button;
        }

        private static string LabelText(LayoutNode node)
        {
            if (!string.IsNullOrWhiteSpace(node.Label)) return node.Label;
            if (string.Equals(node.Action, "angle", StringComparison.OrdinalIgnoreCase))
                return ConfigStore.AngleUnitText();
            return node.Key?.Label ?? "?";
        }

        private static string Tooltip(LayoutNode node)
        {
            if (node.IsFolder)
                return node.IsPopover
                    ? "文件夹「" + node.DisplayLabel() + "」：点一下在旁边弹出小窗，主键盘不会被盖住（共 "
                      + CountKeys(node) + " 个组件）"
                    : "文件夹「" + node.DisplayLabel() + "」：点开查看里面的 "
                      + CountKeys(node) + " 个组件";

            KeyAction action = node.Key;
            if (action == null) return null;

            string text = action.Tooltip;
            if (string.Equals(action.Id, "angle", StringComparison.OrdinalIgnoreCase))
                text = "当前角单位：" + ConfigStore.AngleUnitText() + "。点一下切换 DEG → RAD → GRAD";

            return string.IsNullOrWhiteSpace(text) ? null : text;
        }

        private static FrameworkElement FolderContent(LayoutNode node, Palette palette)
        {
            var panel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };

            var icon = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse(FolderIcon),
                Stroke = palette.FolderForeground,
                StrokeThickness = 1.2,
                Fill = Brushes.Transparent,
                Width = 13,
                Height = 12,
                Stretch = Stretch.Uniform,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 4, 0)
            };

            var text = new TextBlock
            {
                Text = node.IsPopover ? node.DisplayLabel() + " ›" : node.DisplayLabel(),
                Foreground = palette.FolderForeground,
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };

            panel.Children.Add(icon);
            panel.Children.Add(text);
            return panel;
        }

        private static Style BuildKeyStyle(LayoutNode node, Palette palette)
        {
            KeyStyle kind = node.ResolveStyle(KeyStyle.Function);

            switch (kind)
            {
                case KeyStyle.Digit:
                    return MakeStyle(palette, palette.KeyBackground, palette.KeyForeground,
                        palette.KeyHover, palette.KeyPressed, 17);
                case KeyStyle.Operator:
                    return MakeStyle(palette, palette.OperatorBackground, palette.OperatorForeground,
                        palette.OperatorHover, palette.OperatorHover, 19);
                case KeyStyle.Equals:
                    return MakeStyle(palette, palette.EqualsBackground, palette.EqualsForeground,
                        palette.EqualsHover, palette.EqualsHover, 19);
                default:
                    return MakeStyle(palette, palette.FunctionBackground, palette.FunctionForeground,
                        palette.FunctionHover, palette.FunctionHover, 14);
            }
        }

        private static Style FolderStyle(Palette palette)
        {
            return MakeStyle(palette, palette.FolderBackground, palette.FolderForeground,
                palette.FolderHover, palette.FolderHover, 13);
        }

        private static Style MakeStyle(Palette palette, Brush background, Brush foreground,
            Brush hover, Brush pressed, double fontSize)
        {
            var style = new Style(typeof(Button));

            style.Setters.Add(new Setter(Control.BackgroundProperty, background));
            style.Setters.Add(new Setter(Control.ForegroundProperty, foreground));
            style.Setters.Add(new Setter(Control.BorderBrushProperty, Brushes.Transparent));
            style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0)));
            style.Setters.Add(new Setter(Control.FontFamilyProperty,
                new FontFamily(FontFamilyName)));
            style.Setters.Add(new Setter(Control.FontSizeProperty, fontSize));
            style.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.SemiBold));
            style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(0)));
            style.Setters.Add(new Setter(Control.TemplateProperty, KeyTemplate));

            var hoverTrigger = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hoverTrigger.Setters.Add(new Setter(Control.BackgroundProperty, hover));
            style.Triggers.Add(hoverTrigger);

            var pressedTrigger = new Trigger { Property = System.Windows.Controls.Primitives.ButtonBase.IsPressedProperty, Value = true };
            pressedTrigger.Setters.Add(new Setter(Control.BackgroundProperty, pressed));
            style.Triggers.Add(pressedTrigger);

            return style;
        }
    }
}
