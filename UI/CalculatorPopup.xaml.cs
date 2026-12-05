using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using ICCCalc.Core;
using Ink_Canvas.Plugins;

namespace ICCCalc.UI
{
    /// <summary>
    /// 计算器面板。由宿主放在工具栏按钮的 Popup 中显示，本身是一个普通 UserControl。
    ///
    /// 键盘不是写死在 XAML 里的：它按配置里的布局树动态生成，
    /// 所以用户在设置里加按键、建文件夹，这里立刻就能看到。
    /// </summary>
    public partial class CalculatorPopup : UserControl
    {
        private const int MaxExpressionLength = 80;
        private const double KeyHeight = 44;

        private readonly IClipboardService _clipboard;
        private readonly Action _openSettings;

        /// <summary>当前输入的表达式（内部用 × ÷ − √ 这些符号，解析器都认）</summary>
        private string _expression = string.Empty;

        /// <summary>上一次按等号得到的结果文本（带千分位）</summary>
        private string _result = "0";

        private double _lastValue;

        /// <summary>刚按下等号：下一个数字键会重新开始</summary>
        private bool _afterEquals;

        /// <summary>计算失败提示，任意输入后清除</summary>
        private string _error;

        /// <summary>当前打开的文件夹路径（第一个是根）</summary>
        private readonly List<LayoutNode> _path = new List<LayoutNode>();

        private bool _hasMemory;
        private double _memory;

        private Brush _resultBrush;
        private Brush _errorBrush;
        private Palette _palette = Palette.Light();

        /// <summary>文件夹的「左侧小窗」，懒建；配色变了会重建。</summary>
        private FolderPopover _popover;

        public CalculatorPopup() : this(null, null)
        {
        }

        public CalculatorPopup(IClipboardService clipboard, Action openSettings)
        {
            InitializeComponent();

            _clipboard = clipboard;
            _openSettings = openSettings;

            ApplyPalette(Palette.Light());
            ResetPath();
            RebuildKeypad();

            // 订阅策略：
            //  - 构造函数里先订一次，保证脱离窗口直接使用时（离屏渲染、单测）也能响应；
            //  - OnLoaded 里再幂等地重订一次 + 重建键盘，因为宿主会复用同一个弹窗实例，
            //    Unloaded 退订后不会再走构造函数，否则设置改完要重启宿主才生效；
            //  - Unloaded 退订，退订只挂一次。
            ConfigStore.Changed += OnConfigChanged;
            Unloaded += OnPopupUnloaded;

            // 宿主把弹窗藏起来时 Unloaded 不一定会来，这条兜住「小窗飘在屏幕上没人管」的情况
            IsVisibleChanged += (s, e) =>
            {
                if (!IsVisible) ClosePopover();
            };

            UpdateDisplay();
        }

        private void OnPopupUnloaded(object sender, RoutedEventArgs e)
        {
            ConfigStore.Changed -= OnConfigChanged;
            ClosePopover();
        }


        private static CalculatorEngine Engine => ConfigStore.CreateEngine();

        // ───────────────────────────── 配色 ─────────────────────────────

        /// <summary>
        /// 套用配色。宿主弹出面板时按当前主题传入，避免深色界面下出现刺眼的白板。
        /// </summary>
        public void ApplyPalette(Palette palette)
        {
            if (palette == null) return;

            _palette = palette;

            Resources["CardBgBrush"] = palette.CardBackground;
            Resources["CardBorderBrush"] = palette.CardBorder;
            Resources["TitleFgBrush"] = palette.TitleForeground;
            Resources["SubtleFgBrush"] = palette.SubtleForeground;

            Resources["DisplayBgBrush"] = palette.DisplayBackground;
            Resources["DisplayBorderBrush"] = palette.DisplayBorder;
            Resources["ExpressionFgBrush"] = palette.ExpressionForeground;
            Resources["ResultFgBrush"] = palette.ResultForeground;

            Resources["KeyBgBrush"] = palette.KeyBackground;
            Resources["KeyFgBrush"] = palette.KeyForeground;

            Resources["FnBgBrush"] = palette.FunctionBackground;
            Resources["FnFgBrush"] = palette.FunctionForeground;

            Resources["OpBgBrush"] = palette.OperatorBackground;
            Resources["OpFgBrush"] = palette.OperatorForeground;

            Resources["EqBgBrush"] = palette.EqualsBackground;
            Resources["EqFgBrush"] = palette.EqualsForeground;

            Resources["HoverOverlayBrush"] = palette.HoverOverlay;
            Resources["PressOverlayBrush"] = palette.PressOverlay;
            Resources["ChromeHoverBrush"] = palette.ChromeHover;

            _resultBrush = palette.ResultForeground;
            _errorBrush = palette.ErrorForeground;

            if (ResultText != null)
            {
                ResultText.Foreground = _resultBrush;
                UpdateDisplay();
            }

            ResetPopover();
            RebuildKeypad();
        }

        // ───────────────────────────── 键盘渲染 ─────────────────────────────

        private void ResetPath()
        {
            _path.Clear();
            LayoutNode root = ConfigStore.Current.Root ?? DefaultLayout.Create();
            _path.Add(root);
        }

        private LayoutNode CurrentFolder => _path.Count == 0 ? null : _path[_path.Count - 1];

        private void RebuildKeypad()
        {
            LayoutNode folder = CurrentFolder;
            if (folder == null)
            {
                ResetPath();
                folder = CurrentFolder;
            }

            KeypadHost.Content = KeypadRenderer.Build(folder, _palette, KeyHeight, OnKeypadClick);

            bool nested = _path.Count > 1;
            BreadcrumbBar.Visibility = nested ? Visibility.Visible : Visibility.Collapsed;

            if (nested)
                BreadcrumbText.Text = BuildBreadcrumb();

            UpdateState();
        }

        private string BuildBreadcrumb()
        {
            var parts = new List<string>();
            foreach (LayoutNode node in _path)
                parts.Add(string.IsNullOrWhiteSpace(node.Label) ? "计算器" : node.Label);

            return string.Join(" / ", parts);
        }

        private void OnKeypadClick(LayoutNode node, FrameworkElement anchor)
        {
            if (node == null) return;

            if (node.IsFolder)
            {
                // 两种打开方式：左侧小窗（主键盘留在原处）/ 覆盖键盘（整块换成文件夹内容）
                if (node.IsPopover && anchor != null)
                {
                    TogglePopover(node, anchor);
                    return;
                }

                ClosePopover();
                _path.Add(node);
                RebuildKeypad();
                UpdateDisplay();
                return;
            }

            KeyAction action = node.Key;
            if (action == null) return;

            Execute(action);
        }

        // ───────────────────────────── 文件夹「左侧小窗」 ─────────────────────────────

        private FolderPopover Popover
        {
            get
            {
                if (_popover == null)
                    _popover = new FolderPopover(FolderPopup, _palette, KeyHeight, OnPopoverKey);

                return _popover;
            }
        }

        private void TogglePopover(LayoutNode folder, FrameworkElement anchor)
        {
            // 同一个文件夹键再点一次 = 收起
            if (Popover.IsShowingFor(folder, anchor))
            {
                ClosePopover();
                return;
            }

            ClosePopover();
            Popover.Open(folder, anchor);
            UpdateState();
        }

        /// <summary>小窗里的按键：和主键盘走同一条执行路径。</summary>
        private void OnPopoverKey(KeyAction action)
        {
            if (action == null) return;

            // 小窗不抢焦点，键盘输入仍然由主面板接收；这里按完继续留在小窗里，方便连着按。
            Execute(action);
        }

        private void ClosePopover()
        {
            _popover?.Close();
        }

        /// <summary>配色换了：小窗里那套画好的颜色是旧的，直接丢掉重建。</summary>
        private void ResetPopover()
        {
            _popover?.Close();
            _popover = null;
        }

        /// <summary>点面板别处就收起小窗；点「会开小窗的文件夹键」时交给 OnKeypadClick 去开关。</summary>
        private void OnPreviewMouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (_popover == null || !_popover.IsOpen) return;

            DependencyObject source = e.OriginalSource as DependencyObject;

            // 小窗自己身上的点击一律放行：那是小窗里的按键 / 嵌套文件夹 / 返回，
            // 先收起会让这些操作全部落空（典型症状：小窗里的文件夹「点不开、显示不出来」）。
            if (_popover.Contains(source)) return;

            // 事件源认不出来（宿主有时会改写路由）时，只要鼠标压在小窗上也放行。
            if (_popover.IsPointerOver) return;

            if (IsPopoverFolderButton(source)) return;

            ClosePopover();
        }

        private static bool IsPopoverFolderButton(DependencyObject source)
        {
            DependencyObject current = source;

            while (current != null)
            {
                if (current is Button button && button.Tag is LayoutNode node
                    && node.IsFolder && node.IsPopover)
                    return true;

                current = current is Visual || current is System.Windows.Media.Media3D.Visual3D
                    ? VisualTreeHelper.GetParent(current)
                    : LogicalTreeHelper.GetParent(current);
            }

            return false;
        }

        private void Execute(KeyAction action)
        {
            switch (action.Behavior)
            {
                case KeyBehavior.Insert:
                    InsertText(action.Insert, action);
                    break;

                case KeyBehavior.Evaluate:
                    Evaluate();
                    break;

                case KeyBehavior.ClearAll:
                    ClearAll();
                    break;

                case KeyBehavior.ClearEntry:
                    ClearEntry();
                    break;

                case KeyBehavior.Backspace:
                    Backspace();
                    break;

                case KeyBehavior.ToggleSign:
                    ToggleSign();
                    break;

                case KeyBehavior.MemoryClear:
                    _memory = 0;
                    _hasMemory = false;
                    Notify("内存已清除");
                    UpdateState();
                    break;

                case KeyBehavior.MemoryRecall:
                    if (!_hasMemory) break;
                    InsertNumberText(Engine.ToInputText(_memory));
                    break;

                case KeyBehavior.MemoryStore:
                    _memory = CurrentValue();
                    _hasMemory = true;
                    Notify("已存入内存");
                    UpdateState();
                    break;

                case KeyBehavior.MemoryAdd:
                    _memory += CurrentValue();
                    _hasMemory = true;
                    Notify("内存 + 当前值");
                    UpdateState();
                    break;

                case KeyBehavior.MemorySubtract:
                    _memory -= CurrentValue();
                    _hasMemory = true;
                    Notify("内存 − 当前值");
                    UpdateState();
                    break;

                case KeyBehavior.CycleAngleUnit:
                    CycleAngleUnit();
                    break;

                case KeyBehavior.RandomNumber:
                    InsertNumberText(new Random().NextDouble().ToString("0.##########",
                        System.Globalization.CultureInfo.InvariantCulture));
                    break;

                default:
                    if (!string.IsNullOrEmpty(action.Insert))
                        InsertText(action.Insert, action);
                    break;
            }
        }

        private void OnBackClick(object sender, RoutedEventArgs e)
        {
            if (_path.Count <= 1) return;
            _path.RemoveAt(_path.Count - 1);
            RebuildKeypad();
            UpdateDisplay();
        }

        // ───────────────────────────── 输入 ─────────────────────────────

        /// <summary>统一入口：按插入内容判断该走哪条规则。</summary>
        private void InsertText(string insert, KeyAction action)
        {
            if (string.IsNullOrEmpty(insert)) return;

            if (insert.Length == 1 && insert[0] >= '0' && insert[0] <= '9')
            {
                InputDigit(insert[0]);
                return;
            }

            switch (insert)
            {
                case ".": InputDot(); return;
                case "+": InputOperator("+"); return;
                case "−": InputOperator("−"); return;
                case "-": InputOperator("−"); return;
                case "×": InputOperator("×"); return;
                case "÷": InputOperator("÷"); return;
                case "^": InputOperator("^"); return;
                case "mod ": InputOperator("mod "); return;
                case "!": InputPostfix("!"); return;
                case "%": InputPostfix("%"); return;
                case "^2": InputPostfix("^2"); return;
                case "^3": InputPostfix("^3"); return;
                case ",": InputComma(); return;
                case "π": InputConstant("π"); return;
                case "e": InputConstant("e"); return;
            }

            if (insert.EndsWith("(", StringComparison.Ordinal))
            {
                InputFunction(insert);
                return;
            }

            InsertNumberText(insert);
        }

        /// <summary>把一段数字文本直接塞进表达式（用于回填结果、随机数）。</summary>
        private void InsertNumberText(string text)
        {
            _error = null;

            if (_afterEquals)
            {
                _expression = string.Empty;
                _afterEquals = false;
            }

            if (_expression.Length >= MaxExpressionLength) return;

            char last = LastChar();
            if (last == ')' || last == '%' || last == '!' || last == 'π' || last == 'e')
                _expression += "×";

            _expression += text;
            UpdateDisplay();
        }

        private void InputDigit(char digit)
        {
            _error = null;

            if (_afterEquals)
            {
                _expression = string.Empty;
                _afterEquals = false;
            }

            if (_expression.Length >= MaxExpressionLength) return;

            char last = LastChar();

            // 紧跟右括号 / 百分号 / 阶乘 / 常量时自动补乘号
            if (last == ')' || last == '%' || last == '!' || last == 'π' || last == 'e')
                _expression += "×";

            if (LastChar() == '0' && ShouldReplaceLeadingZero(digit))
                _expression = _expression.Substring(0, _expression.Length - 1);

            _expression += digit;
            UpdateDisplay();
        }

        private bool ShouldReplaceLeadingZero(char nextDigit)
        {
            if (nextDigit == '0') return false;

            int start = _expression.Length - 1;
            while (start > 0 && (char.IsDigit(_expression[start - 1]) || _expression[start - 1] == '.'))
                start--;

            return _expression.Substring(start).TrimStart('−', '-') == "0";
        }

        private void InputDot()
        {
            _error = null;

            if (_afterEquals)
            {
                _expression = string.Empty;
                _afterEquals = false;
            }

            if (_expression.Length >= MaxExpressionLength) return;

            char last = LastChar();

            if (last == ')' || last == '%' || last == '!')
            {
                _expression += "×0.";
                UpdateDisplay();
                return;
            }

            int start = _expression.Length;
            while (start > 0 && (char.IsDigit(_expression[start - 1]) || _expression[start - 1] == '.'))
                start--;

            if (_expression.IndexOf('.', start) >= 0) return;

            if (_expression.Length == 0 || IsOperator(last) || last == '(' || last == ',')
                _expression += "0.";
            else if (char.IsLetter(last))
                _expression += "×0.";
            else
                _expression += ".";

            UpdateDisplay();
        }

        private void InputOperator(string op)
        {
            _error = null;

            if (_afterEquals)
            {
                _expression = Engine.ToInputText(_lastValue);
                _afterEquals = false;
            }

            if (_expression.Length == 0)
            {
                if (op == "−") _expression = "−";
                UpdateDisplay();
                return;
            }

            char last = LastChar();

            if (last == '(' || last == ',')
            {
                // 左括号后只允许一元负号
                if (op == "−") _expression += "−";
                UpdateDisplay();
                return;
            }

            // "2×" 之后按减号，是给下一个数加负号，而不是替换乘号
            if (op == "−" && IsOperator(last) && last != '−')
            {
                _expression += "−";
                UpdateDisplay();
                return;
            }

            if (last == '−' && _expression.Length >= 2 && IsOperator(_expression[_expression.Length - 2]))
                _expression = _expression.Substring(0, _expression.Length - 1);

            StripTrailingOperators();

            if (_expression.Length == 0)
            {
                UpdateDisplay();
                return;
            }

            if (LastChar() == '(' || LastChar() == ',')
            {
                UpdateDisplay();
                return;
            }

            if (LastChar() == '.') _expression += "0";

            EnsureBalanced();

            if (_expression.Length >= MaxExpressionLength) return;

            _expression += op;
            UpdateDisplay();
        }

        private void StripTrailingOperators()
        {
            while (_expression.Length > 0)
            {
                if (_expression.EndsWith("mod ", StringComparison.Ordinal))
                {
                    _expression = _expression.Substring(0, _expression.Length - 4);
                    continue;
                }

                if (IsOperator(LastChar()))
                {
                    _expression = _expression.Substring(0, _expression.Length - 1);
                    continue;
                }

                break;
            }
        }

        private void InputPostfix(string text)
        {
            _error = null;
            if (_afterEquals) return;

            char last = LastChar();
            bool attachable = char.IsDigit(last) || last == ')' || last == '%' || last == '!'
                              || last == 'π' || last == 'e';

            if (!attachable || _expression.Length >= MaxExpressionLength) return;

            _expression += text;
            UpdateDisplay();
        }

        private void InputFunction(string prefix)
        {
            _error = null;

            if (_afterEquals)
            {
                _expression = Engine.ToInputText(_lastValue);
                _afterEquals = false;
            }

            if (_expression.Length >= MaxExpressionLength) return;

            char last = LastChar();
            if (char.IsDigit(last) || last == ')' || last == '%' || last == '!' || last == 'π')
                _expression += "×";

            _expression += prefix;
            UpdateDisplay();
        }

        private void InputConstant(string constant)
        {
            _error = null;

            if (_afterEquals)
            {
                _expression = string.Empty;
                _afterEquals = false;
            }

            if (_expression.Length >= MaxExpressionLength) return;

            char last = LastChar();
            if (char.IsDigit(last) || last == ')' || last == '%' || last == '!' || last == 'π' || last == 'e')
                _expression += "×";

            _expression += constant;
            UpdateDisplay();
        }

        private void InputComma()
        {
            _error = null;
            if (_afterEquals) return;

            if (_expression.Length == 0) return;
            if (DepthOf() <= 0) return;

            char last = LastChar();
            if (last == '(' || last == ',' || IsOperator(last)) return;

            _expression += ",";
            UpdateDisplay();
        }

        /// <summary>正负号：翻转末尾数字的符号</summary>
        private void ToggleSign()
        {
            _error = null;

            if (_afterEquals)
            {
                _expression = Engine.ToInputText(_lastValue);
                _afterEquals = false;
            }

            if (_expression.Length == 0)
            {
                _expression = "−";
                UpdateDisplay();
                return;
            }

            char last = LastChar();
            if (!char.IsDigit(last) && last != '.' && last != ')' && last != 'π' && last != 'e') return;

            if (last == ')' || last == 'π' || last == 'e') return;

            int start = _expression.Length;
            while (start > 0 && (char.IsDigit(_expression[start - 1]) || _expression[start - 1] == '.'))
                start--;

            if (start > 0 && _expression[start - 1] == '−')
            {
                bool signOnly = start - 1 == 0
                                || IsOperator(_expression[start - 2])
                                || _expression[start - 2] == '(';

                if (signOnly)
                {
                    _expression = _expression.Remove(start - 1, 1);
                    UpdateDisplay();
                    return;
                }
            }

            _expression = _expression.Insert(start, "−");
            UpdateDisplay();
        }

        private void Backspace()
        {
            _error = null;

            if (_afterEquals)
            {
                ClearAll();
                return;
            }

            if (_expression.Length == 0) return;

            _expression = RemoveLastToken(_expression);
            UpdateDisplay();
        }

        /// <summary>退格删的不是一个字符，而是一个记号（sin( / √( / mod / 数字）。</summary>
        private static string RemoveLastToken(string expression)
        {
            string[] tokens = { "asin(", "acos(", "atan(", "sinh(", "cosh(", "tanh(", "asinh(", "acosh(",
                "atanh(", "floor(", "ceil(", "round(", "sqrt(", "cbrt(", "logb(", "log2(", "log(", "ln(",
                "abs(", "exp(", "sin(", "cos(", "tan(", "sec(", "csc(", "cot(", "int(", "frac(", "sign(",
                "dms(", "deg(", "rand(", "√(", "∛(", "mod ", "^2", "^3", "×10^" };

            foreach (string token in tokens)
            {
                if (expression.EndsWith(token, StringComparison.Ordinal))
                    return expression.Substring(0, expression.Length - token.Length);
            }

            return expression.Substring(0, expression.Length - 1);
        }

        private void ClearAll()
        {
            _expression = string.Empty;
            _result = "0";
            _lastValue = 0;
            _afterEquals = false;
            _error = null;
            UpdateDisplay();
        }

        /// <summary>只清除当前正在输入的操作数（最后一层运算之后的部分）。</summary>
        private void ClearEntry()
        {
            _error = null;

            if (_afterEquals)
            {
                ClearAll();
                return;
            }

            if (_expression.Length == 0) return;

            int cut = -1;
            int depth = 0;

            for (int i = _expression.Length - 1; i >= 0; i--)
            {
                char c = _expression[i];

                if (c == ')') { depth++; continue; }
                if (c == '(')
                {
                    if (depth > 0) { depth--; continue; }
                    cut = i;
                    break;
                }

                if (depth > 0) continue;

                if (IsOperator(c))
                {
                    cut = i + 1;
                    break;
                }
            }

            _expression = cut <= 0 ? string.Empty : _expression.Substring(0, cut);
            UpdateDisplay();
        }

        // ───────────────────────────── 求值 ─────────────────────────────

        private void Evaluate()
        {
            if (string.IsNullOrEmpty(_expression)) return;

            EnsureBalanced();

            CalculatorEngine engine = Engine;

            if (engine.TryEvaluate(_expression, out double value))
            {
                _lastValue = value;
                _result = engine.Format(value);
                _afterEquals = true;
                _error = null;
            }
            else
            {
                try
                {
                    engine.Evaluate(_expression);
                }
                catch (CalculatorException ex)
                {
                    _error = ex.Message;
                }

                _afterEquals = false;
            }

            UpdateDisplay();
        }

        private double CurrentValue()
        {
            if (_afterEquals) return _lastValue;
            if (Engine.TryEvaluate(_expression, out double value)) return value;
            return 0;
        }

        private void CycleAngleUnit()
        {
            AngleUnit next = ConfigStore.GetAngleUnit();
            next = next == AngleUnit.Degree ? AngleUnit.Radian
                 : next == AngleUnit.Radian ? AngleUnit.Gradian
                 : AngleUnit.Degree;

            ConfigStore.SetAngleUnit(next);
            ConfigStore.Save();
        }

        private void OnConfigChanged()
        {
            // 布局可能被删过、也可能整个被换掉，路径要重新对齐
            EnsurePathValid();
            RebuildKeypad();
            UpdateDisplay();
            RefreshPopover();
        }

        /// <summary>
        /// 配置变了：小窗里的按键（比如角单位文字）要跟着变。
        /// 如果小窗正开着的文件夹已经被删掉，就直接收起，别留一个操作不到对象的空壳。
        /// </summary>
        private void RefreshPopover()
        {
            if (_popover == null || !_popover.IsOpen) return;

            LayoutNode folder = _popover.CurrentFolder;
            LayoutNode root = ConfigStore.Current?.Root;

            if (folder == null || root == null || !ContainsFolder(root, folder))
            {
                ClosePopover();
                return;
            }

            _popover.Refresh();
        }

        private static bool ContainsFolder(LayoutNode folder, LayoutNode target)
        {
            if (folder?.Children == null) return false;

            foreach (LayoutNode child in folder.Children)
            {
                if (child == null || !child.IsFolder) continue;
                if (ReferenceEquals(child, target)) return true;
                if (ContainsFolder(child, target)) return true;
            }

            return false;
        }

        private static LayoutNode FindChild(LayoutNode folder, string label)
        {
            if (folder?.Children == null) return null;
            foreach (LayoutNode child in folder.Children)
            {
                if (child != null && child.IsFolder && child.DisplayLabel() == label)
                    return child;
            }
            return null;
        }

        // ───────────────────────────── 显示 ─────────────────────────────

        private void UpdateState()
        {
            string text = ConfigStore.AngleUnitText();
            if (_hasMemory) text += " · M";

            StateText.Text = text;
            MemoryBadge.Visibility = _hasMemory ? Visibility.Visible : Visibility.Collapsed;
            MemoryBadge.ToolTip = "内存：" + Engine.Format(_memory);
        }

        private void UpdateDisplay()
        {
            UpdateState();

            if (StateText == null) return;

            if (_error != null)
            {
                ExpressionText.Text = _expression;
                ResultText.ToolTip = _error;
                ApplyResult("无法计算", isError: true);
                return;
            }

            ResultText.ToolTip = null;

            if (_afterEquals)
            {
                ExpressionText.Text = _expression;
                ApplyResult(_result, isError: false);
                return;
            }

            if (_expression.Length == 0)
            {
                ExpressionText.Text = string.Empty;
                ApplyResult("0", isError: false);
                return;
            }

            CalculatorEngine engine = Engine;
            double value = 0;
            bool preview = ConfigStore.Current.LivePreview && engine.TryEvaluate(_expression, out value);

            ExpressionText.Text = preview ? "= " + engine.Format(value) : string.Empty;
            ApplyResult(_expression, isError: false);
        }

        /// <summary>
        /// 写入结果行。数字/表达式变长时自动缩小字号，避免被 TextTrimming 截成省略号。
        /// </summary>
        private void ApplyResult(string text, bool isError)
        {
            ResultText.Text = text;
            ResultText.Foreground = isError ? _errorBrush : _resultBrush;

            int length = text?.Length ?? 0;
            ResultText.FontSize = length <= 10 ? 28
                                : length <= 14 ? 23
                                : length <= 18 ? 19
                                : length <= 24 ? 16
                                : 14;
        }

        private void Notify(string message)
        {
            ExpressionText.Text = message;

            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1100) };
            timer.Tick += (s, e) =>
            {
                timer.Stop();
                UpdateDisplay();
            };
            timer.Start();
        }

        // ───────────────────────────── 小工具 ─────────────────────────────

        private char LastChar()
        {
            return _expression.Length == 0 ? '\0' : _expression[_expression.Length - 1];
        }

        private static bool IsOperator(char c)
        {
            return c == '+' || c == '−' || c == '-' || c == '×' || c == '÷' || c == '*' || c == '/' || c == '^';
        }

        private int DepthOf()
        {
            int depth = 0;
            foreach (char c in _expression)
            {
                if (c == '(') depth++;
                else if (c == ')') depth--;
            }
            return depth;
        }

        /// <summary>补上缺少的右括号：输入到一半按运算符/等号也能算。</summary>
        private void EnsureBalanced()
        {
            int depth = DepthOf();
            if (depth > 0) _expression += new string(')', depth);
        }

        // ───────────────────────────── 键盘 ─────────────────────────────

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            // 宿主复用同一个弹窗实例，每次显示都要重新对齐配置：重新订阅 + 重建键盘。
            // 否则在设置页改完布局，关掉再打开还是旧的那一套。
            ConfigStore.Changed -= OnConfigChanged;
            ConfigStore.Changed += OnConfigChanged;

            ClosePopover();
            EnsurePathValid();
            RebuildKeypad();
            UpdateDisplay();

            // 宿主打开弹窗后会把焦点移进来，这里再主动抢一次，保证不点鼠标也能直接敲键盘
            Keyboard.Focus(this);

            if (!ConfigStore.Current.FirstRunGuideDone && _path.Count <= 1)
                GuideOverlay.Visibility = Visibility.Visible;
        }

        /// <summary>
        /// 让当前的文件夹路径重新对上配置树。
        /// 设置页可能删掉了我们正待着的文件夹，或者「恢复默认布局」整个换掉了根节点，
        /// 这时旧引用是悬空的，必须退回仍然存在的最近一层，否则键盘上会出现已删除的按键。
        /// </summary>
        private void EnsurePathValid()
        {
            LayoutNode root = ConfigStore.Current?.Root;
            if (root == null)
            {
                ResetPath();
                return;
            }

            var aligned = new List<LayoutNode> { root };

            for (int i = 1; i < _path.Count; i++)
            {
                LayoutNode current = _path[i];
                LayoutNode parent = aligned[aligned.Count - 1];

                // 同一个实例直接沿用；实例换了（从磁盘重载 / 恢复默认布局）就按名字找回
                if (parent.Children != null && parent.Children.Contains(current))
                {
                    aligned.Add(current);
                    continue;
                }

                LayoutNode match = FindChild(parent, current.DisplayLabel());
                if (match == null)
                    break;                      // 这一层已经不在了，退到上一层

                aligned.Add(match);
            }

            bool changed = aligned.Count != _path.Count || !ReferenceEquals(aligned[0], _path[0]);
            if (!changed) return;

            _path.Clear();
            _path.AddRange(aligned);
            _afterEquals = false;
            _error = null;
        }

        private void OnPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (GuideOverlay.Visibility == Visibility.Visible)
            {
                if (e.Key == Key.Escape)
                {
                    DismissGuide();
                    e.Handled = true;
                }
                return;
            }

            // Esc 先收小窗，别一上来就把算式清空
            if (e.Key == Key.Escape && _popover != null && _popover.IsOpen)
            {
                ClosePopover();
                e.Handled = true;
                return;
            }

            KeyAction action = MapKey(e);
            if (action == null) return;

            Execute(action);
            e.Handled = true;
        }

        private static KeyAction MapKey(KeyEventArgs e)
        {
            Key key = e.Key == Key.System ? e.SystemKey : e.Key;

            if (key >= Key.D0 && key <= Key.D9) return KeyCatalog.Find(((char)('0' + (key - Key.D0))).ToString());
            if (key >= Key.NumPad0 && key <= Key.NumPad9) return KeyCatalog.Find(((char)('0' + (key - Key.NumPad0))).ToString());

            switch (key)
            {
                case Key.Add: return KeyCatalog.Find("add");
                case Key.Subtract: return KeyCatalog.Find("sub");
                case Key.Multiply: return KeyCatalog.Find("mul");
                case Key.Divide: return KeyCatalog.Find("div");
                case Key.Decimal: return KeyCatalog.Find("dot");
                case Key.OemPeriod: return KeyCatalog.Find("dot");
                case Key.OemPlus:
                    return (Keyboard.Modifiers & ModifierKeys.Shift) != 0
                        ? KeyCatalog.Find("add")
                        : KeyCatalog.Find("eq");
                case Key.OemMinus: return KeyCatalog.Find("sub");
                case Key.OemQuestion: return KeyCatalog.Find("div");
                case Key.OemOpenBrackets: return KeyCatalog.Find("lparen");
                case Key.OemCloseBrackets: return KeyCatalog.Find("rparen");
                case Key.Back: return KeyCatalog.Find("back");
                case Key.Escape: return KeyCatalog.Find("clear");
                case Key.Delete: return KeyCatalog.Find("ce");
                case Key.Enter: return KeyCatalog.Find("eq");
                case Key.D8:
                    return (Keyboard.Modifiers & ModifierKeys.Shift) != 0 ? KeyCatalog.Find("mul") : null;
                default:
                    return null;
            }
        }

        // ───────────────────────────── 标题栏按钮 ─────────────────────────────

        private void OnSettingsClick(object sender, RoutedEventArgs e)
        {
            CloseParentPopup(this);
            _openSettings?.Invoke();
        }

        private void OnOpenSettingsFromGuideClick(object sender, RoutedEventArgs e)
        {
            DismissGuide();
            CloseParentPopup(this);
            _openSettings?.Invoke();
        }

        private void OnSkipGuideClick(object sender, RoutedEventArgs e)
        {
            DismissGuide();
        }

        private void DismissGuide()
        {
            GuideOverlay.Visibility = Visibility.Collapsed;

            if (!ConfigStore.Current.FirstRunGuideDone)
            {
                ConfigStore.Current.FirstRunGuideDone = true;
                ConfigStore.Save();
            }
        }

        private void OnCopyClick(object sender, RoutedEventArgs e)
        {
            string text = CurrentCopyText();
            if (string.IsNullOrEmpty(text)) return;

            try
            {
                if (_clipboard != null)
                {
                    _clipboard.SetText(text);
                }
                else
                {
                    Clipboard.SetText(text);
                }

                FlashCopied();
            }
            catch
            {
                // 剪贴板被其它进程占用时静默失败，不打断计算
            }
        }

        /// <summary>当前应该被复制的内容：等号后的结果，或输入过程中实时预览的值。</summary>
        private string CurrentCopyText()
        {
            string raw;

            if (_afterEquals)
            {
                raw = _result;
            }
            else if (Engine.TryEvaluate(_expression, out double preview))
            {
                raw = Engine.Format(preview);
            }
            else
            {
                return null;
            }

            // 复制出去的值不带千分位，方便粘贴到表格或输入框
            return raw?.Replace(",", string.Empty);
        }

        private void FlashCopied()
        {
            CopyButton.Content = "已复制";
            CopyButton.IsEnabled = false;

            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1200) };
            timer.Tick += (s, args) =>
            {
                timer.Stop();
                CopyButton.Content = "复制";
                CopyButton.IsEnabled = true;
            };
            timer.Start();
        }

        private void OnCloseClick(object sender, RoutedEventArgs e)
        {
            CloseParentPopup(this);
        }

        /// <summary>
        /// 沿逻辑树向上找到承载本控件的 Popup 并关闭。
        /// 宿主给插件弹窗挂的关闭按钮只对 PopupShellContent 生效，这里自带一个关闭入口。
        /// </summary>
        private static void CloseParentPopup(DependencyObject element)
        {
            DependencyObject current = element;

            for (int i = 0; i < 16 && current != null; i++)
            {
                if (current is Popup popup)
                {
                    popup.IsOpen = false;
                    return;
                }

                current = LogicalTreeHelper.GetParent(current)
                           ?? (current as FrameworkElement)?.Parent
                           ?? VisualTreeHelper.GetParent(current);
            }
        }
    }
}
