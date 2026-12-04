using System;
using System.Globalization;
using System.Text;

namespace ICCCalc.Core
{
    /// <summary>
    /// 表达式无法计算时抛出（括号不匹配、除零、非法字符等）。
    /// </summary>
    public sealed class CalculatorException : Exception
    {
        public CalculatorException(string message) : base(message) { }
    }

    /// <summary>
    /// 纯托管四则运算求值器：不使用 DataTable / 动态编译，避免宿主沙箱与性能问题。
    /// 支持 + - * / % ( )、一元正负号与小数。
    /// </summary>
    public static class CalculatorEngine
    {
        private const NumberStyles NumberStyle = NumberStyles.AllowDecimalPoint;

        /// <summary>
        /// 计算表达式。失败时抛出 <see cref="CalculatorException"/>。
        /// </summary>
        public static double Evaluate(string expression)
        {
            if (string.IsNullOrWhiteSpace(expression))
                throw new CalculatorException("表达式为空");

            var parser = new Parser(expression);
            double value = parser.ParseExpression();
            parser.SkipSpaces();

            if (!parser.AtEnd)
                throw new CalculatorException("表达式存在无法识别的内容");

            if (double.IsNaN(value) || double.IsInfinity(value))
                throw new CalculatorException("结果超出可表示范围");

            return value;
        }

        /// <summary>
        /// 尝试计算，失败时返回 false（用于实时预览，不抛异常）。
        /// </summary>
        public static bool TryEvaluate(string expression, out double value)
        {
            try
            {
                value = Evaluate(expression);
                return true;
            }
            catch (CalculatorException)
            {
                value = 0;
                return false;
            }
        }

        /// <summary>
        /// 把 double 格式化成适合屏幕显示（最多 10 位小数，带千分位）。
        /// </summary>
        public static string Format(double value)
        {
            if (value == 0) return "0";

            double abs = Math.Abs(value);
            if (abs >= 1e12 || abs < 1e-9)
                return value.ToString("0.##########E+0", CultureInfo.InvariantCulture);

            string text = value.ToString("#,0.##########", CultureInfo.InvariantCulture);
            return text == "-0" ? "0" : text;
        }

        /// <summary>
        /// 递归下降解析器。运算优先级：() &gt; 一元正负 &gt; 百分号 &gt; * / &gt; + -
        /// </summary>
        private sealed class Parser
        {
            private readonly string _text;
            private int _pos;

            public Parser(string text)
            {
                _text = text ?? string.Empty;
                _pos = 0;
            }

            public bool AtEnd => _pos >= _text.Length;

            public void SkipSpaces()
            {
                while (_pos < _text.Length && char.IsWhiteSpace(_text[_pos])) _pos++;
            }

            private char Peek()
            {
                SkipSpaces();
                return _pos < _text.Length ? _text[_pos] : '\0';
            }

            private bool Match(char c)
            {
                if (Peek() != c) return false;
                _pos++;
                return true;
            }

            // expression := term (('+' | '-') term)*
            public double ParseExpression()
            {
                double left = ParseTerm();
                while (true)
                {
                    char c = Peek();
                    if (c == '+')
                    {
                        _pos++;
                        left += ParseTerm();
                    }
                    else if (c == '-')
                    {
                        _pos++;
                        left -= ParseTerm();
                    }
                    else
                    {
                        return left;
                    }
                }
            }

            // term := unary (('*' | '/') unary)*
            private double ParseTerm()
            {
                double left = ParseUnary();
                while (true)
                {
                    char c = Peek();
                    if (c == '*')
                    {
                        _pos++;
                        left *= ParseUnary();
                    }
                    else if (c == '/')
                    {
                        _pos++;
                        double right = ParseUnary();
                        if (right == 0) throw new CalculatorException("除数不能为 0");
                        left /= right;
                    }
                    else
                    {
                        return left;
                    }
                }
            }

            // unary := ('+' | '-') unary | postfix
            private double ParseUnary()
            {
                char c = Peek();
                if (c == '+')
                {
                    _pos++;
                    return ParseUnary();
                }
                if (c == '-')
                {
                    _pos++;
                    return -ParseUnary();
                }
                return ParsePostfix();
            }

            // postfix := primary '%'*
            private double ParsePostfix()
            {
                double value = ParsePrimary();
                while (Peek() == '%')
                {
                    _pos++;
                    value /= 100d;
                }
                return value;
            }

            // primary := number | '(' expression ')'
            private double ParsePrimary()
            {
                SkipSpaces();
                if (AtEnd) throw new CalculatorException("表达式不完整");

                if (Match('('))
                {
                    double inner = ParseExpression();
                    if (!Match(')')) throw new CalculatorException("括号不匹配");
                    return inner;
                }

                int start = _pos;
                var sb = new StringBuilder();
                while (_pos < _text.Length && (char.IsDigit(_text[_pos]) || _text[_pos] == '.'))
                {
                    sb.Append(_text[_pos]);
                    _pos++;
                }

                if (sb.Length == 0)
                    throw new CalculatorException("表达式不完整");

                string number = sb.ToString();
                if (number == "." || !double.TryParse(number, NumberStyle, CultureInfo.InvariantCulture, out double parsed))
                {
                    _pos = start;
                    throw new CalculatorException("数字格式不正确");
                }

                return parsed;
            }
        }
    }
}
