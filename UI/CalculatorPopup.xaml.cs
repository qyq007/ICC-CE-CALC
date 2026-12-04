using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using ICCCalc.Core;
using Ink_Canvas.Plugins;

namespace ICCCalc.UI
{
    /// <summary>
    /// 计算器面板。由宿主放在工具栏按钮的 Popup 中显示，本身是一个普通 UserControl。
    /// </summary>
    public partial class CalculatorPopup : UserControl
    {
        private const int MaxExpressionLength = 60;

        private readonly IClipboardService _clipboard;

        /// <summary>当前输入的表达式，内部用 ASCII 运算符（* / - +），显示时再转成 ×÷−</summary>
        private string _expression = string.Empty;

        /// <summary>上一次计算结果（已格式化）</summary>
        private string _result = "0";

        /// <summary>刚按下等号：下一个数字键会重新开始</summary>
        private bool _afterEquals;

        /// <summary>计算失败提示，任意输入后清除</summary>
        private string _error;

        private Brush _resultBrush;
        private Brush _errorBrush;

        public CalculatorPopup() : this(null)
        {
        }

        public CalculatorPopup(IClipboardService clipboard)
        {
            InitializeComponent();
            _clipboard = clipboard;
            ApplyPalette(Palette.Light());
            UpdateDisplay();
        }

        /// <summary>
        /// 套用配色。宿主弹出面板时按当前主题传入，避免深色界面下出现刺眼的白板。
        /// </summary>
        public void ApplyPalette(Palette palette)
        {
            if (palette == null) return;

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
            ResultText.Foreground = _resultBrush;
        }

        // ───────────────────────────── 按键处理 ─────────────────────────────

        private void OnKeyClick(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.Tag is string tag)
                HandleCommand(tag);
        }

        /// <summary>
        /// 统一的命令入口：鼠标点击与键盘输入都走这里，保证行为一致。
        /// Tag：0-9 / DOT / ADD / SUB / MUL / DIV / PCT / NEG / BS / C / EQ
        /// </summary>
        private void HandleCommand(string command)
        {
            if (string.IsNullOrEmpty(command)) return;

            if (command.Length == 1 && command[0] >= '0' && command[0] <= '9')
            {
                InputDigit(command[0]);
                return;
            }

            switch (command)
            {
                case "DOT": InputDot(); break;
                case "ADD": InputOperator('+'); break;
                case "SUB": InputOperator('-'); break;
                case "MUL": InputOperator('*'); break;
                case "DIV": InputOperator('/'); break;
                case "PCT": InputPercent(); break;
                case "NEG": ToggleSign(); break;
                case "BS": Backspace(); break;
                case "C": ClearAll(); break;
                case "EQ": Evaluate(); break;
            }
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

            // 数字紧跟右括号或百分号时，不隐式补乘号，直接忽略，避免产生歧义表达式
            if (last == ')' || last == '%') return;

            // 一个数字只允许有一个前导 0
            if (last == '0' && (ShouldReplaceLeadingZero(digit)))
            {
                _expression = _expression.Substring(0, _expression.Length - 1);
            }

            _expression += digit;
            UpdateDisplay();
        }

        private bool ShouldReplaceLeadingZero(char nextDigit)
        {
            if (nextDigit == '0') return false;
            // 找到当前数字段的起点，判断这一段是否正好是 "0"
            int index = _expression.Length - 1;
            int start = index;
            while (start > 0 && (char.IsDigit(_expression[start - 1]) || _expression[start - 1] == '.'))
                start--;
            return _expression.Substring(start).TrimStart('-') == "0";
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
            if (last == ')' || last == '%') return;

            // 当前数字段已含小数点则忽略
            int start = _expression.Length;
            while (start > 0 && (char.IsDigit(_expression[start - 1]) || _expression[start - 1] == '.'))
                start--;

            if (_expression.IndexOf('.', start) >= 0) return;

            if (_expression.Length == 0 || IsOperator(last) || last == '(')
                _expression += "0.";   // 补前导 0，避免出现 ".5" 这种写法
            else
                _expression += ".";

            UpdateDisplay();
        }

        private void InputOperator(char op)
        {
            _error = null;

            // 按过等号后继续用结果接着算
            if (_afterEquals)
            {
                _expression = CleanResultForExpression();
                _afterEquals = false;
            }

            char last = LastChar();

            if (_expression.Length == 0)
            {
                // 空表达式只接受负号，作为一元负号
                if (op == '-') _expression = "-";
                UpdateDisplay();
                return;
            }

            if (last == '(')
            {
                if (op == '-') _expression += "-";
                UpdateDisplay();
                return;
            }

            if (IsOperator(last))
            {
                // "(-" 这种一元负号后面不接受其它运算符
                if (_expression.Length >= 2 && _expression[_expression.Length - 2] == '(')
                {
                    UpdateDisplay();
                    return;
                }
                _expression = _expression.Substring(0, _expression.Length - 1) + op;
                UpdateDisplay();
                return;
            }

            if (last == '.') _expression += "0";

            if (_expression.Length >= MaxExpressionLength) return;

            _expression += op;
            UpdateDisplay();
        }

        private void InputPercent()
        {
            _error = null;
            if (_afterEquals) return;

            char last = LastChar();
            if (char.IsDigit(last) || last == ')' || last == '%')
            {
                if (_expression.Length >= MaxExpressionLength) return;
                _expression += "%";
                UpdateDisplay();
            }
        }

        /// <summary>正负号：翻转末尾数字的符号</summary>
        private void ToggleSign()
        {
            _error = null;

            if (_afterEquals)
            {
                _expression = CleanResultForExpression();
                _afterEquals = false;
            }

            if (_expression.Length == 0)
            {
                _expression = "-";
                UpdateDisplay();
                return;
            }

            char last = LastChar();
            if (!char.IsDigit(last) && last != '.' && last != ')') return;

            if (last == ')') return;

            // 找到末尾数字段起点
            int start = _expression.Length;
            while (start > 0 && (char.IsDigit(_expression[start - 1]) || _expression[start - 1] == '.'))
                start--;

            // 前一位是减号且再往前是开头或运算符/左括号 → 说明这个减号是符号位，去掉它
            if (start > 0 && _expression[start - 1] == '-')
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

            _expression = _expression.Insert(start, "-");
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

            _expression = _expression.Substring(0, _expression.Length - 1);
            UpdateDisplay();
        }

        private void ClearAll()
        {
            _expression = string.Empty;
            _result = "0";
            _afterEquals = false;
            _error = null;
            UpdateDisplay();
        }

        private void Evaluate()
        {
            if (string.IsNullOrEmpty(_expression)) return;

            if (CalculatorEngine.TryEvaluate(_expression, out double value))
            {
                _result = CalculatorEngine.Format(value);
                _afterEquals = true;
                _error = null;
            }
            else
            {
                try
                {
                    CalculatorEngine.Evaluate(_expression);
                }
                catch (CalculatorException ex)
                {
                    _error = ex.Message;
                }
                _afterEquals = false;
            }

            UpdateDisplay();
        }

        // ───────────────────────────── 显示 ─────────────────────────────

        private void UpdateDisplay()
        {
            if (_error != null)
            {
                ExpressionText.Text = PrettyExpression(_expression);
                ResultText.ToolTip = _error;
                ApplyResult("无法计算", isError: true);
                return;
            }

            ResultText.ToolTip = null;

            if (_afterEquals)
            {
                ExpressionText.Text = PrettyExpression(_expression) + " =";
                ApplyResult(_result, isError: false);
                return;
            }

            if (_expression.Length == 0)
            {
                ExpressionText.Text = string.Empty;
                ApplyResult("0", isError: false);
                return;
            }

            // 小字行显示实时预览结果，输入过程中就能看到答案
            ExpressionText.Text = CalculatorEngine.TryEvaluate(_expression, out double preview)
                ? "= " + CalculatorEngine.Format(preview)
                : string.Empty;

            ApplyResult(PrettyExpression(_expression), isError: false);
        }

        /// <summary>
        /// 写入结果行。数字变长时自动缩小字号，避免被 TextTrimming 截成省略号。
        /// </summary>
        private void ApplyResult(string text, bool isError)
        {
            ResultText.Text = text;
            ResultText.Foreground = isError ? _errorBrush : _resultBrush;

            int length = text?.Length ?? 0;
            ResultText.FontSize = length <= 10 ? 28
                                : length <= 14 ? 23
                                : length <= 18 ? 19
                                : 16;
        }

        private static string PrettyExpression(string expression)
        {
            if (string.IsNullOrEmpty(expression)) return string.Empty;
            return expression
                .Replace('*', '×')
                .Replace('/', '÷')
                .Replace('-', '−');
        }

        private string CleanResultForExpression()
        {
            // 结果里带千分位，回填表达式时要清掉
            return (_result ?? "0").Replace(",", string.Empty).Replace("−", "-");
        }

        private char LastChar()
        {
            return _expression.Length == 0 ? '\0' : _expression[_expression.Length - 1];
        }

        private static bool IsOperator(char c)
        {
            return c == '+' || c == '-' || c == '*' || c == '/';
        }

        // ───────────────────────────── 键盘 ─────────────────────────────

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            // 宿主打开弹窗后会把焦点移进来，这里再主动抢一次，保证不点鼠标也能直接敲键盘
            Keyboard.Focus(this);
        }

        private void OnPreviewKeyDown(object sender, KeyEventArgs e)
        {
            string command = MapKey(e);
            if (command == null) return;

            HandleCommand(command);
            e.Handled = true;
        }

        private static string MapKey(KeyEventArgs e)
        {
            Key key = e.Key == Key.System ? e.SystemKey : e.Key;

            if (key >= Key.D0 && key <= Key.D9) return ((char)('0' + (key - Key.D0))).ToString();
            if (key >= Key.NumPad0 && key <= Key.NumPad9) return ((char)('0' + (key - Key.NumPad0))).ToString();

            switch (key)
            {
                case Key.Add: return "ADD";
                case Key.Subtract: return "SUB";
                case Key.Multiply: return "MUL";
                case Key.Divide: return "DIV";
                case Key.Decimal: return "DOT";
                case Key.OemPlus: return "ADD";
                case Key.OemMinus: return "SUB";
                case Key.OemQuestion: return "DIV";
                case Key.OemPeriod: return "DOT";
                case Key.Back: return "BS";
                case Key.Escape: return "C";
                case Key.Delete: return "C";
                case Key.Enter: return "EQ";
                case Key.D8:
                    // Shift+8 = *
                    return (Keyboard.Modifiers & ModifierKeys.Shift) != 0 ? "MUL" : null;
                default:
                    return null;
            }
        }

        // ───────────────────────────── 标题栏按钮 ─────────────────────────────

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
            else if (CalculatorEngine.TryEvaluate(_expression, out double preview))
            {
                raw = CalculatorEngine.Format(preview);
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
                if (current is System.Windows.Controls.Primitives.Popup popup)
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
