using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using ICCCalc.Core;

namespace ICCCalc.UI
{
    /// <summary>
    /// 插件设置页：在这里编排「运算符号组件」。
    ///
    /// 左边是组件树（根 = 主键盘，节点可以是按键或文件夹，文件夹可以嵌套），
    /// 中间是组件库（全部可用运算，按分类分组），右边是选中项属性 + 主键盘预览。
    /// 所有改动立即写盘，计算器面板通过 ConfigStore.Changed 自动刷新。
    /// </summary>
    public partial class SettingsView : UserControl
    {
        private readonly Palette _palette = Palette.Light();

        private LayoutNode _selected;
        private LayoutNode _root;

        private readonly Dictionary<LayoutNode, TreeViewItem> _items =
            new Dictionary<LayoutNode, TreeViewItem>();

        private bool _updating;
        private bool _built;

        public SettingsView() : this(Palette.Light())
        {
        }

        public SettingsView(Palette palette)
        {
            InitializeComponent();

            if (palette != null) _palette = palette;

            ApplyPalette();
            BuildPalette();
            BuildGlobalOptions();
            HookComboBoxes();
            Reload();
        }

        // ───────────────────────────── 配色 ─────────────────────────────

        public void ApplyPalette()
        {
            Resources["SectionBgBrush"] = _palette.SectionBackground;
            Resources["SectionBorderBrush"] = _palette.SectionBorder;
            Resources["TitleFgBrush"] = _palette.TitleForeground;
            Resources["SubtleFgBrush"] = _palette.SubtleForeground;
            Resources["ChromeHoverBrush"] = _palette.ChromeHover;
            Resources["InputBgBrush"] = _palette.InputBackground;
            Resources["InputBorderBrush"] = _palette.InputBorder;
            Resources["HoverOverlayBrush"] = _palette.HoverOverlay;
            Resources["EqBgBrush"] = _palette.EqualsBackground;
            Resources["EqFgBrush"] = _palette.EqualsForeground;
            Resources["AccentBrush"] = _palette.Accent;
        }

        // ───────────────────────────── 初始化 ─────────────────────────────

        /// <summary>重新从配置加载（布局被其他地方改动时调用）。</summary>
        public void Reload()
        {
            _root = ConfigStore.Current.Root ?? DefaultLayout.Create();
            _selected = _root;
            _built = true;

            BuildTree();
            RefreshPreview();
            ApplyConfigToGlobalControls();
            UpdatePropertyPanel();
        }

        private void BuildTree()
        {
            TreeHost.Items.Clear();
            _items.Clear();

            TreeViewItem rootItem = CreateTreeItem(_root);
            rootItem.IsExpanded = true;
            TreeHost.Items.Add(rootItem);

            SelectNode(_root);
            UpdateSummary();
        }

        private TreeViewItem CreateTreeItem(LayoutNode node)
        {
            var item = new TreeViewItem
            {
                Header = CreateHeader(node),
                Tag = node,
                IsExpanded = true,
                FontSize = 12
            };

            _items[node] = item;

            if (node.IsFolder && node.Children != null)
                foreach (LayoutNode child in node.Children)
                    item.Items.Add(CreateTreeItem(child));

            return item;
        }

        private FrameworkElement CreateHeader(LayoutNode node)
        {
            var panel = new StackPanel { Orientation = Orientation.Horizontal };

            string icon = node.IsFolder ? "📁 " : "";
            string label = node.DisplayLabel();

            panel.Children.Add(new TextBlock
            {
                Text = icon + label,
                FontSize = 12,
                FontWeight = node.IsFolder ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground = node.IsFolder ? _palette.FolderForeground : _palette.TitleForeground,
                VerticalAlignment = VerticalAlignment.Center
            });

            string meta = node.IsFolder
                ? "  " + node.EffectiveColumns + " 列 · " + CountKeys(node) + " 项"
                  + (node.IsPopover ? " · 小窗" : "")
                : "  " + (node.Key?.Category ?? "");

            panel.Children.Add(new TextBlock
            {
                Text = meta,
                FontSize = 10.5,
                Foreground = _palette.SubtleForeground,
                VerticalAlignment = VerticalAlignment.Center
            });

            return panel;
        }

        private static int CountKeys(LayoutNode folder)
        {
            if (folder?.Children == null) return 0;

            int count = 0;
            foreach (LayoutNode node in folder.Children)
            {
                if (node == null) continue;
                count += node.IsFolder ? CountKeys(node) : 1;
            }

            return count;
        }

        private static int CountFolders(LayoutNode folder)
        {
            if (folder?.Children == null) return 0;

            int count = 0;
            foreach (LayoutNode node in folder.Children)
            {
                if (node == null) continue;
                if (node.IsFolder)
                {
                    count++;
                    count += CountFolders(node);
                }
            }

            return count;
        }

        private void UpdateSummary()
        {
            int keys = CountKeys(_root);
            int folders = CountFolders(_root);
            TreeSummary.Text = "共 " + keys + " 个按键组件，" + folders + " 个文件夹。"
                               + Environment.NewLine + "根节点就是计算器的主键盘。";
        }

        // ───────────────────────────── 组件库 ─────────────────────────────

        private void BuildPalette()
        {
            PaletteHost.Children.Clear();

            foreach (IGrouping<string, KeyAction> group in KeyCatalog.ByCategory())
            {
                PaletteHost.Children.Add(new TextBlock
                {
                    Text = group.Key,
                    FontSize = 11,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = _palette.SubtleForeground,
                    Margin = new Thickness(0, 10, 0, 4)
                });

                var wrap = new WrapPanel();
                foreach (KeyAction action in group)
                    wrap.Children.Add(CreatePaletteButton(action));

                PaletteHost.Children.Add(wrap);
            }
        }

        private Button CreatePaletteButton(KeyAction action)
        {
            var button = new Button
            {
                Content = action.Label,
                Tag = action,
                FontSize = 12,
                Padding = new Thickness(7, 3, 7, 3),
                Margin = new Thickness(0, 0, 4, 4),
                Cursor = System.Windows.Input.Cursors.Hand,
                Focusable = false,
                ToolTip = action.Tooltip,
                Background = _palette.FunctionBackground,
                Foreground = _palette.FunctionForeground,
                BorderBrush = _palette.SectionBorder,
                BorderThickness = new Thickness(1),
                Template = CreatePillTemplate()
            };

            button.Click += (s, e) => AddKey(action);
            return button;
        }

        private static ControlTemplate CreatePillTemplate()
        {
            const string xaml =
                "<ControlTemplate TargetType=\"{x:Type Button}\" " +
                "xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" " +
                "xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\">" +
                "<Border x:Name=\"Bd\" Background=\"{TemplateBinding Background}\" " +
                "BorderBrush=\"{TemplateBinding BorderBrush}\" " +
                "BorderThickness=\"{TemplateBinding BorderThickness}\" CornerRadius=\"6\" " +
                "Padding=\"{TemplateBinding Padding}\">" +
                "<ContentPresenter VerticalAlignment=\"Center\" HorizontalAlignment=\"Center\" />" +
                "</Border>" +
                "<ControlTemplate.Triggers>" +
                "<Trigger Property=\"IsMouseOver\" Value=\"True\">" +
                "<Setter TargetName=\"Bd\" Property=\"Opacity\" Value=\"0.75\" />" +
                "</Trigger>" +
                "</ControlTemplate.Triggers></ControlTemplate>";

            return (ControlTemplate)System.Windows.Markup.XamlReader.Parse(xaml);
        }

        // ───────────────────────────── 全局选项 ─────────────────────────────

        private void BuildGlobalOptions()
        {
            _updating = true;

            for (int i = 0; i <= 15; i++)
                DecimalsBox.Items.Add(new ComboBoxItem { Content = i.ToString(), Tag = i });

            AngleBox.Items.Add(new ComboBoxItem { Content = "度 (DEG)", Tag = "Deg" });
            AngleBox.Items.Add(new ComboBoxItem { Content = "弧度 (RAD)", Tag = "Rad" });
            AngleBox.Items.Add(new ComboBoxItem { Content = "梯度 (GRAD)", Tag = "Grad" });

            for (int i = 1; i <= 8; i++)
                ColumnsBox.Items.Add(new ComboBoxItem { Content = i.ToString(), Tag = i });

            for (int i = 1; i <= 3; i++)
                SpanBox.Items.Add(new ComboBoxItem { Content = i.ToString(), Tag = i });

            OpenModeBox.Items.Add(new ComboBoxItem { Content = "覆盖键盘", Tag = LayoutNode.ModeOverlay });
            OpenModeBox.Items.Add(new ComboBoxItem { Content = "左侧小窗", Tag = LayoutNode.ModePopover });

            ActionBox.ItemsSource = KeyCatalog.All;
            ActionBox.DisplayMemberPath = "Label";

            _updating = false;
        }

        // ───────────────────────── 下拉框展开的接管 ─────────────────────────
        //
        // 不再依赖模板里 ToggleButton 的点击：ButtonBase 在 OnMouseLeftButtonDown 里要
        // 判断 e.ButtonState == Pressed，触摸/笔输入提升出来的鼠标事件有时拿不到这个状态，
        // 于是「点箭头毫无反应」。这里在 Preview 阶段自己翻 IsDropDownOpen 并 Handled，
        // 既绕开那份判断，也避免 ToggleButton 再翻一次。

        private readonly HashSet<ComboBox> _hookedCombos = new HashSet<ComboBox>();
        private readonly HashSet<Window> _hookedWindows = new HashSet<Window>();
        private readonly HashSet<UIElement> _hookedPopups = new HashSet<UIElement>();

        private void HookComboBoxes()
        {
            HookCombo(ActionBox, "对应运算");
            HookCombo(SpanBox, "占几列");
            HookCombo(ColumnsBox, "每行几列");
            HookCombo(OpenModeBox, "打开方式");
            HookCombo(AngleBox, "角单位");
            HookCombo(DecimalsBox, "小数位");
        }

        private void HookCombo(ComboBox box, string name)
        {
            if (box == null || !_hookedCombos.Add(box)) return;

            box.PreviewMouseLeftButtonDown += (s, e) =>
            {
                DependencyObject source = e.OriginalSource as DependencyObject;

                // 点的是已经展开的候选列表：那是选项，不是「再点一下框」。
                // 这类事件会沿着 Popup 的逻辑父链回流到 ComboBox，若在这里翻转 IsDropDownOpen，
                // 等于在选中发生之前就把列表收起来并吞掉事件，结果就是「点了 2 还是原来的 4」。
                Popup openPopup = FindPopup(box);
                if (openPopup != null && openPopup.Child != null && IsInside(source, openPopup.Child))
                {
                    Log("下拉框[" + name + "] 点候选「" + DescribeHit(source) + "」，交给 ComboBox 选中");
                    return;
                }

                bool open = !box.IsDropDownOpen;
                box.IsDropDownOpen = open;
                Log("下拉框[" + name + "] 点击 → IsDropDownOpen=" + open
                    + "，命中 " + DescribeHit(source));
                Keyboard.Focus(box);
                e.Handled = true;
            };

            box.DropDownOpened += (s, e) =>
            {
                WirePopupItems(box, name);
                Log("下拉框[" + name + "] 已展开");
            };
            box.DropDownClosed += (s, e) => Log("下拉框[" + name + "] 已收起");

            // Popup 用默认的 StaysOpen=true（标准 ComboBox 模板也不设它，设 false 容易在
            // 打开瞬间被判成「点到外面」直接关掉），所以「点别处收起」由窗口这一层统一处理。
            box.Loaded += (s, e) =>
            {
                Window win = Window.GetWindow(box);
                if (win == null || !_hookedWindows.Add(win)) return;
                win.PreviewMouseDown += (s2, e2) => CloseDropdownsOutside(e2.OriginalSource as DependencyObject);
            };
        }

        /// <summary>
        /// 给展开出来的候选列表挂一个「松手就落定」的兜底：
        /// 宿主里选项的鼠标事件偶尔会被別的处理吃掉，SelectedItem 不一定跟着点到的项走，
        /// 所以这里按命中的 ComboBoxItem 直接把选中值钉死，再收起列表。
        /// </summary>
        private void WirePopupItems(ComboBox box, string name)
        {
            Popup popup = FindPopup(box);
            if (popup == null || popup.Child == null) return;
            if (!_hookedPopups.Add(popup.Child)) return;

            // handledEventsToo = true：ComboBox 先把事件标记为已处理也照样能收到。
            popup.Child.AddHandler(UIElement.MouseLeftButtonUpEvent,
                new MouseButtonEventHandler((s, e) =>
                {
                    ComboBoxItem item = FindAncestor<ComboBoxItem>(e.OriginalSource as DependencyObject);
                    if (item == null) return;

                    if (!ReferenceEquals(box.SelectedItem, item)) box.SelectedItem = item;
                    if (box.IsDropDownOpen) box.IsDropDownOpen = false;

                    Log("下拉框[" + name + "] 选中「" + item.Content + "」");
                }), true);
        }

        private static Popup FindPopup(ComboBox box)
        {
            try
            {
                return box.Template?.FindName("PART_Popup", box) as Popup;
            }
            catch
            {
                return null;
            }
        }

        private static T FindAncestor<T>(DependencyObject node) where T : DependencyObject
        {
            while (node != null)
            {
                if (node is T typed) return typed;
                node = VisualTreeHelper.GetParent(node) ?? LogicalTreeHelper.GetParent(node);
            }
            return null;
        }

        private void CloseDropdownsOutside(DependencyObject source)
        {
            foreach (ComboBox box in _hookedCombos)
            {
                if (box == null || !box.IsDropDownOpen) continue;
                if (IsInside(source, box)) continue;

                Popup pop = FindPopup(box);
                if (pop != null && pop.Child != null && (IsInside(source, pop.Child) || pop.Child.IsMouseOver)) continue;

                box.IsDropDownOpen = false;
            }
        }

        private static bool IsInside(DependencyObject node, DependencyObject root)
        {
            if (node == null || root == null) return false;
            while (node != null)
            {
                if (ReferenceEquals(node, root)) return true;
                node = VisualTreeHelper.GetParent(node) ?? LogicalTreeHelper.GetParent(node);
            }
            return false;
        }

        private static string DescribeHit(DependencyObject d)
        {
            if (d == null) return "null";
            string n = (d as FrameworkElement)?.Name;
            return d.GetType().Name + (string.IsNullOrEmpty(n) ? "" : "[" + n + "]");
        }

        private static void Log(string message)
        {
            try
            {
                ConfigStore.Logger?.Invoke(message);
            }
            catch
            {
                // 日志失败不影响界面
            }
        }

        private void ApplyConfigToGlobalControls()
        {
            _updating = true;

            SelectComboByTag(AngleBox, ConfigStore.Current.AngleUnit ?? "Deg");
            SelectComboByTag(DecimalsBox, ConfigStore.Current.DecimalPlaces);
            SelectComboByTag(ColumnsBox, _selected != null && _selected.IsFolder ? _selected.EffectiveColumns : 4);
            SelectComboByTag(SpanBox, _selected != null && !_selected.IsFolder ? Math.Max(1, _selected.Span) : 1);

            GroupBox.IsChecked = ConfigStore.Current.GroupDigits;
            LivePreviewBox.IsChecked = ConfigStore.Current.LivePreview;

            StatusText.Text = "配置文件：" + ShortPath(ConfigStore.FilePath);

            _updating = false;
        }

        private static void SelectComboByTag(ComboBox box, object tag)
        {
            foreach (object item in box.Items)
            {
                if (item is ComboBoxItem comboItem && Equals(comboItem.Tag?.ToString(), tag?.ToString()))
                {
                    box.SelectedItem = comboItem;
                    return;
                }
            }

            box.SelectedIndex = 0;
        }

        private static string ShortPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return "";
            return path.Length <= 58 ? path : "…" + path.Substring(path.Length - 57);
        }

        // ───────────────────────────── 选择与属性 ─────────────────────────────

        private void OnTreeSelectionChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
        {
            if (_updating) return;

            if (e.NewValue is TreeViewItem item && item.Tag is LayoutNode node)
            {
                _selected = node;
                UpdatePropertyPanel();
                RefreshPreview();
            }
        }

        private void SelectNode(LayoutNode node)
        {
            if (node == null) return;

            _selected = node;

            if (_items.TryGetValue(node, out TreeViewItem item))
            {
                _updating = true;
                item.IsSelected = true;
                item.BringIntoViewEx();
                _updating = false;
            }

            UpdatePropertyPanel();
        }

        private void UpdatePropertyPanel()
        {
            _updating = true;

            LayoutNode node = _selected;

            if (node == null)
            {
                SelectionHint.Text = "在左边选中一个按键或文件夹";
                LabelBox.IsEnabled = false;
                ActionPanel.Visibility = Visibility.Collapsed;
                FolderPanel.Visibility = Visibility.Collapsed;
                _updating = false;
                return;
            }

            LabelBox.IsEnabled = true;

            if (node.IsFolder)
            {
                SelectionHint.Text = "文件夹「" + node.DisplayLabel() + "」：里面可以放按键，也可以再放文件夹。";
                ActionPanel.Visibility = Visibility.Collapsed;
                FolderPanel.Visibility = Visibility.Visible;
                LabelCaption.Text = "文件夹名称";
                LabelBox.Text = node.Label ?? "";
                SelectComboByTag(ColumnsBox, node.EffectiveColumns);

                // 根键盘不涉及「怎么打开」，那一项只对子文件夹有意义
                bool isRoot = ReferenceEquals(node, _root);
                OpenModePanel.Visibility = isRoot ? Visibility.Collapsed : Visibility.Visible;
                SelectComboByTag(OpenModeBox, node.IsPopover ? LayoutNode.ModePopover : LayoutNode.ModeOverlay);
            }
            else
            {
                KeyAction action = node.Key;
                SelectionHint.Text = (action != null ? action.Label + " · " + action.Category : "未知组件")
                                     + "：" + (action?.Tooltip ?? "");
                ActionPanel.Visibility = Visibility.Visible;
                FolderPanel.Visibility = Visibility.Collapsed;
                LabelCaption.Text = "按键显示文字（留空用默认）";
                LabelBox.Text = node.Label ?? "";

                SelectComboByTag(SpanBox, Math.Max(1, node.Span));

                if (action != null)
                {
                    KeyAction match = KeyCatalog.All.FirstOrDefault(a =>
                        string.Equals(a.Id, action.Id, StringComparison.OrdinalIgnoreCase));
                    ActionBox.SelectedItem = match;
                }
            }

            _updating = false;
        }

        // ───────────────────────────── 编辑操作 ─────────────────────────────

        private LayoutNode ParentOf(LayoutNode node)
        {
            return node == null ? null : FindParent(_root, node);
        }

        private static LayoutNode FindParent(LayoutNode folder, LayoutNode target)
        {
            if (folder?.Children == null) return null;

            foreach (LayoutNode child in folder.Children)
            {
                if (child == null) continue;
                if (ReferenceEquals(child, target)) return folder;

                LayoutNode found = FindParent(child, target);
                if (found != null) return found;
            }

            return null;
        }

        /// <summary>新节点往哪儿放：选中文件夹 → 放进去；选中按键 → 放它后面。</summary>
        private void InsertNode(LayoutNode newNode)
        {
            if (_selected == null || ReferenceEquals(_selected, _root))
            {
                _root.Children.Add(newNode);
            }
            else if (_selected.IsFolder)
            {
                _selected.Children.Add(newNode);
            }
            else
            {
                LayoutNode parent = ParentOf(_selected) ?? _root;
                int index = parent.Children.IndexOf(_selected);
                parent.Children.Insert(index < 0 ? parent.Children.Count : index + 1, newNode);
            }

            ConfigStore.Save();
            BuildTree();
            SelectNode(newNode);
            RefreshPreview();
            UpdatePropertyPanel();
            UpdateSummary();
        }

        private void AddKey(KeyAction action)
        {
            if (action == null) return;

            var node = LayoutNode.KeyNode(action.Id);
            InsertNode(node);

            StatusText.Text = "已添加组件「" + action.Label + "」";
        }

        private void OnAddFolderClick(object sender, RoutedEventArgs e)
        {
            var folder = LayoutNode.Folder("新建文件夹", 4);
            InsertNode(folder);
            StatusText.Text = "已添加文件夹，可以拖到别的文件夹里（用 ↑↓ 调整顺序）";
        }

        private void OnDeleteClick(object sender, RoutedEventArgs e)
        {
            if (_selected == null || ReferenceEquals(_selected, _root))
            {
                StatusText.Text = "根节点不能删除";
                return;
            }

            LayoutNode parent = ParentOf(_selected);
            if (parent == null) return;

            string name = _selected.DisplayLabel();
            parent.Children.Remove(_selected);

            ConfigStore.Save();
            BuildTree();
            SelectNode(parent);
            RefreshPreview();
            UpdateSummary();

            StatusText.Text = "已删除「" + name + "」";
        }

        private void OnMoveUpClick(object sender, RoutedEventArgs e)
        {
            Move(-1);
        }

        private void OnMoveDownClick(object sender, RoutedEventArgs e)
        {
            Move(+1);
        }

        private void Move(int delta)
        {
            if (_selected == null || ReferenceEquals(_selected, _root)) return;

            LayoutNode parent = ParentOf(_selected);
            if (parent == null) return;

            int index = parent.Children.IndexOf(_selected);
            int target = index + delta;
            if (index < 0 || target < 0 || target >= parent.Children.Count) return;

            parent.Children.RemoveAt(index);
            parent.Children.Insert(target, _selected);

            ConfigStore.Save();
            BuildTree();
            SelectNode(_selected);
            RefreshPreview();
        }

        private void OnLabelChanged(object sender, TextChangedEventArgs e)
        {
            if (_updating || _selected == null) return;

            string text = LabelBox.Text;
            _selected.Label = string.IsNullOrWhiteSpace(text) ? null : text.Trim();

            UpdateItemHeader(_selected);
            RefreshPreview();
            ConfigStore.Save();
        }

        private void OnActionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_updating || _selected == null || _selected.IsFolder) return;
            if (!(ActionBox.SelectedItem is KeyAction action)) return;

            _selected.Action = action.Id;
            _selected.Label = string.IsNullOrWhiteSpace(_selected.Label) ? null : _selected.Label;

            UpdateItemHeader(_selected);
            UpdatePropertyPanel();
            RefreshPreview();
            ConfigStore.Save();
        }

        private void OnSpanChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_updating || _selected == null || _selected.IsFolder) return;
            if (!(SpanBox.SelectedItem is ComboBoxItem item) || !(item.Tag is int span)) return;

            _selected.Span = span;
            RefreshPreview();
            ConfigStore.Save();
        }

        private void OnColumnsChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_updating || _selected == null || !_selected.IsFolder) return;
            if (!(ColumnsBox.SelectedItem is ComboBoxItem item) || !(item.Tag is int columns)) return;

            _selected.Columns = columns;
            UpdateItemHeader(_selected);
            RefreshPreview();
            ConfigStore.Save();
            UpdateSummary();
        }

        private void OnOpenModeChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_updating || _selected == null || !_selected.IsFolder) return;
            if (!(OpenModeBox.SelectedItem is ComboBoxItem item)) return;

            string mode = item.Tag as string;
            _selected.OpenMode = string.Equals(mode, LayoutNode.ModePopover, StringComparison.OrdinalIgnoreCase)
                ? LayoutNode.ModePopover
                : null;                     // 覆盖键盘 = 默认值，不写进配置文件

            UpdateItemHeader(_selected);
            RefreshPreview();
            ConfigStore.Save();
        }

        private void UpdateItemHeader(LayoutNode node)
        {
            if (node == null) return;
            if (_items.TryGetValue(node, out TreeViewItem item))
                item.Header = CreateHeader(node);
        }

        // ───────────────────────────── 全局设置事件 ─────────────────────────────

        private void OnAngleChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_updating) return;
            if (!(AngleBox.SelectedItem is ComboBoxItem item)) return;

            ConfigStore.Current.AngleUnit = item.Tag as string ?? "Deg";
            ConfigStore.Save();
            RefreshPreview();
            StatusText.Text = "角单位：" + ConfigStore.AngleUnitText();
        }

        private void OnDecimalsChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_updating) return;
            if (!(DecimalsBox.SelectedItem is ComboBoxItem item) || !(item.Tag is int places)) return;

            ConfigStore.Current.DecimalPlaces = places;
            ConfigStore.Save();
            StatusText.Text = "结果最多保留 " + places + " 位小数";
        }

        private void OnGroupDigitsClick(object sender, RoutedEventArgs e)
        {
            if (_updating) return;

            ConfigStore.Current.GroupDigits = GroupBox.IsChecked == true;
            ConfigStore.Save();
            StatusText.Text = ConfigStore.Current.GroupDigits ? "已开启千分位" : "已关闭千分位";
        }

        private void OnLivePreviewClick(object sender, RoutedEventArgs e)
        {
            if (_updating) return;

            ConfigStore.Current.LivePreview = LivePreviewBox.IsChecked == true;
            ConfigStore.Save();
            StatusText.Text = ConfigStore.Current.LivePreview ? "已开启实时预览" : "已关闭实时预览";
        }

        private void OnResetLayoutClick(object sender, RoutedEventArgs e)
        {
            MessageBoxResult answer = MessageBox.Show(
                Window.GetWindow(this),
                "恢复成安装时的科学模式默认布局？当前的自定义按键会被覆盖。",
                "恢复默认布局",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (answer != MessageBoxResult.Yes) return;

            ConfigStore.ResetLayout();
            Reload();
            StatusText.Text = "已恢复默认布局";
        }

        // ───────────────────────────── 预览 ─────────────────────────────

        private void RefreshPreview()
        {
            if (!_built) return;

            PreviewHost.Content = KeypadRenderer.Build(
                _root, _palette, 30, node => SelectNode(node));
        }
    }

    internal static class TreeViewItemExtensions
    {
        /// <summary>TreeViewItem.BringIntoView 在未展开的父节点里会失败，这里包一层。</summary>
        public static void BringIntoViewEx(this TreeViewItem item)
        {
            try
            {
                item.BringIntoView();
            }
            catch
            {
                // 忽略：视觉上没滚过去不影响功能
            }
        }
    }
}
