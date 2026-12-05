using System;
using System.Collections.Generic;
using System.Globalization;

namespace ICCCalc.Core
{
    /// <summary>三角函数的角单位。</summary>
    public enum AngleUnit
    {
        Degree,
        Radian,
        Gradian
    }

    /// <summary>表达式无法计算时抛出（括号不匹配、定义域错误、除零等）。</summary>
    public sealed class CalculatorException : Exception
    {
        public CalculatorException(string message) : base(message) { }
    }

    /// <summary>
    /// 科学计算器求值器：手写递归下降解析，不依赖 DataTable / 动态编译，
    /// 支持四则运算、幂、开方、对数、三角/反三角/双曲、阶乘、取模、百分号、常量与角单位换算。
    ///
    /// 表达式里可以直接出现 × ÷ − √ ∛ π 这些 Unicode 符号（键盘输入时用的就是这些），
    /// 也兼容 ASCII 的 * / - 与 sqrt(...) 这类函数写法。
    /// </summary>
    public sealed class CalculatorEngine
    {
        /// <summary>三角函数使用的角单位。</summary>
        public AngleUnit AngleUnit { get; set; } = AngleUnit.Degree;

        /// <summary>结果显示是否加千分位。</summary>
        public bool GroupDigits { get; set; } = true;

        /// <summary>结果最多保留的小数位（0-15）。</summary>
        public int MaxDecimals { get; set; } = 10;

        // ─────────────────────────── 对外入口 ───────────────────────────

        public double Evaluate(string expression)
        {
            var parser = new Parser(this, expression ?? string.Empty);
            double value = parser.ParseAll();

            if (double.IsNaN(value))
                throw new CalculatorException("结果无效");
            if (double.IsInfinity(value))
                throw new CalculatorException("结果超出可表示范围");

            return value;
        }

        public bool TryEvaluate(string expression, out double value)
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

        /// <summary>把结果格式化成屏幕上显示的样子（可选千分位、自动科学计数法）。</summary>
        public string Format(double value)
        {
            if (value == 0) return "0";
            if (double.IsNaN(value)) return "结果无效";
            if (double.IsInfinity(value)) return value > 0 ? "∞" : "−∞";

            double abs = Math.Abs(value);

            if (abs >= 1e16 || abs < 1e-9)
                return value.ToString("0.#############E+0", CultureInfo.InvariantCulture);

            // 先按 15 位有效数字归一，抹掉 0.30000000000000004 这类二进制误差
            double rounded = value;
            if (double.TryParse(value.ToString("G15", CultureInfo.InvariantCulture),
                    NumberStyles.Float, CultureInfo.InvariantCulture, out double g))
                rounded = g;

            int decimals = Math.Max(0, Math.Min(15, MaxDecimals));
            string format = GroupDigits
                ? "#,0." + new string('#', decimals)
                : "0." + new string('#', decimals);

            string text = rounded.ToString(format, CultureInfo.InvariantCulture);
            if (text == "-0") text = "0";
            return text;
        }

        /// <summary>把数值写成可以再次塞回表达式的文本（无千分位、往返精度）。</summary>
        public string ToInputText(double value)
        {
            if (value == 0) return "0";
            if (double.IsNaN(value) || double.IsInfinity(value)) return "0";

            return value.ToString("R", CultureInfo.InvariantCulture);
        }

        // ─────────────────────────── 单位换算 ───────────────────────────

        private double ToRadians(double value)
        {
            switch (AngleUnit)
            {
                case AngleUnit.Degree: return value * Math.PI / 180.0;
                case AngleUnit.Gradian: return value * Math.PI / 200.0;
                default: return value;
            }
        }

        private double FromRadians(double value)
        {
            switch (AngleUnit)
            {
                case AngleUnit.Degree: return value * 180.0 / Math.PI;
                case AngleUnit.Gradian: return value * 200.0 / Math.PI;
                default: return value;
            }
        }

        // ─────────────────────────── 函数求值 ───────────────────────────

        internal double CallFunction(string name, IReadOnlyList<double> args)
        {
            switch (name.ToLowerInvariant())
            {
                // 三角
                case "sin": return Math.Sin(ToRadians(One(args, "sin")));
                case "cos": return Math.Cos(ToRadians(One(args, "cos")));
                case "tan": return Math.Tan(ToRadians(One(args, "tan")));
                case "sec": return 1.0 / Math.Cos(ToRadians(One(args, "sec")));
                case "csc": return 1.0 / Math.Sin(ToRadians(One(args, "csc")));
                case "cot": return 1.0 / Math.Tan(ToRadians(One(args, "cot")));

                case "asin": return FromRadians(Math.Asin(CheckUnitRange(One(args, "asin"), "asin")));
                case "acos": return FromRadians(Math.Acos(CheckUnitRange(One(args, "acos"), "acos")));
                case "atan": return FromRadians(Math.Atan(One(args, "atan")));

                // 双曲
                case "sinh": return Math.Sinh(One(args, "sinh"));
                case "cosh": return Math.Cosh(One(args, "cosh"));
                case "tanh": return Math.Tanh(One(args, "tanh"));
                case "asinh":
                {
                    double v = One(args, "asinh");
                    return Math.Log(v + Math.Sqrt(v * v + 1));
                }
                case "acosh":
                {
                    double v = One(args, "acosh");
                    if (v < 1) throw new CalculatorException("acosh 的参数不能小于 1");
                    return Math.Log(v + Math.Sqrt(v * v - 1));
                }
                case "atanh":
                {
                    double v = One(args, "atanh");
                    if (Math.Abs(v) >= 1) throw new CalculatorException("atanh 的参数必须在 (-1,1) 之间");
                    return 0.5 * Math.Log((1 + v) / (1 - v));
                }

                // 对数与指数
                case "ln":
                {
                    double v = One(args, "ln");
                    if (v <= 0) throw new CalculatorException("ln 的参数必须大于 0");
                    return Math.Log(v);
                }
                case "log":
                case "lg":
                {
                    if (args.Count == 2) return LogBase(args[0], args[1]);
                    double x = One(args, "log");
                    if (x <= 0) throw new CalculatorException("log 的参数必须大于 0");
                    return Math.Log10(x);
                }
                case "log2":
                {
                    double v = One(args, "log2");
                    if (v <= 0) throw new CalculatorException("log2 的参数必须大于 0");
                    return Math.Log(v, 2);
                }
                case "logb":
                {
                    if (args.Count != 2) throw new CalculatorException("logb 需要 2 个参数：logb(真数, 底)");
                    return LogBase(args[0], args[1]);
                }
                case "exp": return Math.Exp(One(args, "exp"));

                // 幂与根
                case "sqrt":
                {
                    double v = One(args, "sqrt");
                    if (v < 0) throw new CalculatorException("负数不能开平方");
                    return Math.Sqrt(v);
                }
                case "cbrt": return Math.Cbrt(One(args, "cbrt"));
                case "root":
                {
                    if (args.Count != 2) throw new CalculatorException("root 需要 2 个参数：root(被开方数, 次数)");
                    double v = args[0], n = args[1];
                    if (n == 0) throw new CalculatorException("开方次数不能为 0");
                    if (v < 0)
                    {
                        if (Math.Abs(n % 2) > 1e-12) throw new CalculatorException("负数不能开偶次方");
                        return -Math.Pow(-v, 1.0 / n);
                    }
                    return Math.Pow(v, 1.0 / n);
                }
                case "pow": return Pow(One(args, "pow"), args.Count > 1 ? args[1] : 2);

                // 数值处理
                case "abs": return Math.Abs(One(args, "abs"));
                case "floor": return Math.Floor(One(args, "floor"));
                case "ceil": return Math.Ceiling(One(args, "ceil"));
                case "int":
                case "trunc": return Math.Truncate(One(args, "int"));
                case "frac":
                {
                    double v = One(args, "frac");
                    return v - Math.Truncate(v);
                }
                case "round":
                {
                    if (args.Count == 2) return Math.Round(args[0], (int)args[1], MidpointRounding.AwayFromZero);
                    return Math.Round(One(args, "round"), MidpointRounding.AwayFromZero);
                }
                case "sign":
                {
                    double v = One(args, "sign");
                    return v == 0 ? 0 : (v > 0 ? 1 : -1);
                }
                case "mod":
                {
                    if (args.Count != 2) throw new CalculatorException("mod 需要 2 个参数");
                    if (args[1] == 0) throw new CalculatorException("mod 的除数不能为 0");
                    return args[0] - args[1] * Math.Truncate(args[0] / args[1]);
                }
                case "rand": return new Random().NextDouble();

                // 角度
                case "dms": return ToDms(One(args, "dms"));
                case "deg": return FromDms(One(args, "deg"));

                case "fact":
                case "fac": return Factorial(One(args, "fact"));
            }

            throw new CalculatorException("未知函数：" + name);
        }

        private static double LogBase(double value, double baseValue)
        {
            if (value <= 0) throw new CalculatorException("对数的真数必须大于 0");
            if (baseValue <= 0 || baseValue == 1) throw new CalculatorException("对数的底必须大于 0 且不等于 1");
            return Math.Log(value, baseValue);
        }

        private static double One(IReadOnlyList<double> args, string display)
        {
            if (args.Count != 1) throw new CalculatorException(display + " 需要 1 个参数");
            return args[0];
        }

        private static double CheckUnitRange(double v, string name)
        {
            if (Math.Abs(v) > 1) throw new CalculatorException(name + " 的参数必须在 -1 到 1 之间");
            return v;
        }

        internal static double Factorial(double v)
        {
            if (v < 0) throw new CalculatorException("阶乘只对非负数有定义");
            if (v > 170) throw new CalculatorException("阶乘结果超出可表示范围");

            if (Math.Abs(v - Math.Round(v)) < 1e-9)
            {
                int n = (int)Math.Round(v);
                double result = 1;
                for (int i = 2; i <= n; i++) result *= i;
                return result;
            }

            return Gamma(v + 1);
        }

        /// <summary>Lanczos 近似的伽马函数，用于非整数阶乘。</summary>
        private static double Gamma(double z)
        {
            double[] g =
            {
                0.99999999999980993, 676.5203681218851, -1259.1392167224028,
                771.32342877765313, -176.61502916214059, 12.507343278686905,
                -0.13857109526572012, 9.9843695780195716e-6, 1.5056327351493116e-7
            };

            if (z < 0.5)
                return Math.PI / (Math.Sin(Math.PI * z) * Gamma(1 - z));

            z -= 1;
            double x = g[0];
            for (int i = 1; i < g.Length; i++) x += g[i] / (z + i);

            double t = z + g.Length - 1.5;
            return Math.Sqrt(2 * Math.PI) * Math.Pow(t, z + 0.5) * Math.Exp(-t) * x;
        }

        internal static double Pow(double b, double e)
        {
            if (b == 0 && e < 0) throw new CalculatorException("0 不能取负次幂");
            if (b < 0 && Math.Abs(e - Math.Round(e)) > 1e-12)
                throw new CalculatorException("负数不能取非整数次幂");

            double r = Math.Pow(b, e);
            if (double.IsNaN(r)) throw new CalculatorException("结果无效");
            return r;
        }

        /// <summary>十进制度 → 度分秒形式（1.5 → 1.3，即 1 度 30 分）。</summary>
        private static double ToDms(double value)
        {
            double sign = value < 0 ? -1 : 1;
            value = Math.Abs(value);

            double degrees = Math.Truncate(value);
            double minutesTotal = (value - degrees) * 60.0;
            double minutes = Math.Truncate(minutesTotal);
            double seconds = (minutesTotal - minutes) * 60.0;

            return sign * (degrees + minutes / 100.0 + seconds / 10000.0);
        }

        /// <summary>度分秒形式 → 十进制度（1.3 → 1.5）。</summary>
        private static double FromDms(double value)
        {
            double sign = value < 0 ? -1 : 1;
            value = Math.Abs(value);

            double degrees = Math.Truncate(value);
            double rest = value - degrees;

            double minutes = Math.Truncate(rest * 100.0 + 1e-9);
            double seconds = rest * 10000.0 - minutes * 100.0;

            return sign * (degrees + minutes / 60.0 + seconds / 3600.0);
        }

        // ─────────────────────────── 解析器 ───────────────────────────

        /// <summary>
        /// 递归下降解析器。
        /// 优先级：函数 / 括号 / 常量 &gt; 后缀 ! % &gt; ^（右结合）&gt; 一元正负 &gt; * / mod &gt; + -
        /// 末尾缺右括号时按「自动补齐」处理，输入过程中也能实时预览。
        /// </summary>
        private sealed class Parser
        {
            private readonly CalculatorEngine _engine;
            private readonly string _text;
            private int _pos;

            public Parser(CalculatorEngine engine, string text)
            {
                _engine = engine;
                _text = text;
                _pos = 0;
            }

            public double ParseAll()
            {
                if (string.IsNullOrWhiteSpace(_text))
                    throw new CalculatorException("表达式为空");

                double value = ParseExpression();
                SkipSpaces();

                if (_pos < _text.Length)
                {
                    char c = _text[_pos];
                    if (c == ')') throw new CalculatorException("括号不匹配");
                    throw new CalculatorException("无法识别的字符：" + c);
                }

                if (double.IsNaN(value)) throw new CalculatorException("结果无效");
                return value;
            }

            private void SkipSpaces()
            {
                while (_pos < _text.Length && char.IsWhiteSpace(_text[_pos])) _pos++;
            }

            private bool AtEnd
            {
                get
                {
                    SkipSpaces();
                    return _pos >= _text.Length;
                }
            }

            private char Cur
            {
                get
                {
                    SkipSpaces();
                    return _pos < _text.Length ? _text[_pos] : '\0';
                }
            }

            private bool Take(char c)
            {
                if (Cur != c) return false;
                _pos++;
                return true;
            }

            private bool MatchWord(string word)
            {
                SkipSpaces();
                if (_pos + word.Length > _text.Length) return false;
                if (string.Compare(_text, _pos, word, 0, word.Length, StringComparison.OrdinalIgnoreCase) != 0)
                    return false;

                int after = _pos + word.Length;
                if (after < _text.Length && (char.IsLetterOrDigit(_text[after]) || _text[after] == '_'))
                    return false;

                _pos = after;
                return true;
            }

            // expr := term (('+'|'-') term)*   —— 处理 MS 风格的「A + B%」
            private double ParseExpression()
            {
                double left = ParseTerm();

                while (true)
                {
                    char c = Cur;
                    if (c != '+' && c != '-' && c != '\u2212') return left;

                    _pos++;
                    int start = _pos;
                    double right = ParseTerm();

                    string segment = _text.Substring(start, _pos - start).Trim();
                    if (IsPlainPercent(segment)) right = left * right;

                    left = (c == '+') ? left + right : left - right;
                }
            }

            // term := factor (('*'|'/'|'mod') factor | 隐式乘法)*
            private double ParseTerm()
            {
                double left = ParseFactor();

                while (true)
                {
                    char c = Cur;

                    if (c == '*' || c == '\u00d7')
                    {
                        _pos++;
                        left *= ParseFactor();
                    }
                    else if (c == '/' || c == '\u00f7')
                    {
                        _pos++;
                        double right = ParseFactor();
                        if (right == 0) throw new CalculatorException("除数不能为 0");
                        left /= right;
                    }
                    else if (MatchWord("mod"))
                    {
                        double right = ParseFactor();
                        if (right == 0) throw new CalculatorException("mod 的除数不能为 0");
                        left = left - right * Math.Truncate(left / right);
                    }
                    else if (StartsAtom())
                    {
                        // 隐式乘法：2π、3(4+1)
                        left *= ParseFactor();
                    }
                    else
                    {
                        return left;
                    }
                }
            }

            private bool StartsAtom()
            {
                char c = Cur;
                if (c == '\0') return false;
                if (char.IsDigit(c) || c == '.' || c == '(' || char.IsLetter(c)) return true;
                return c == '\u03c0' || c == '\u221a' || c == '\u221b';
            }

            // factor := ('+'|'-') factor | power
            private double ParseFactor()
            {
                char c = Cur;
                if (c == '+')
                {
                    _pos++;
                    return ParseFactor();
                }
                if (c == '-' || c == '\u2212')
                {
                    _pos++;
                    return -ParseFactor();
                }
                return ParsePower();
            }

            // power := postfix ('^' factor)?   右结合，指数允许带符号
            private double ParsePower()
            {
                double baseValue = ParsePostfix();
                if (Cur == '^')
                {
                    _pos++;
                    double exponent = ParseFactor();
                    return Pow(baseValue, exponent);
                }
                return baseValue;
            }

            // postfix := atom ('!' | '%')*
            private double ParsePostfix()
            {
                double value = ParseAtom();

                while (true)
                {
                    char c = Cur;
                    if (c == '!')
                    {
                        _pos++;
                        value = Factorial(value);
                    }
                    else if (c == '%')
                    {
                        _pos++;
                        value /= 100.0;
                    }
                    else
                    {
                        return value;
                    }
                }
            }

            private double ParseAtom()
            {
                SkipSpaces();
                if (_pos >= _text.Length) throw new CalculatorException("表达式不完整");

                char c = _text[_pos];

                if (c == '(')
                {
                    _pos++;
                    double inner = ParseExpression();
                    if (!Take(')') && !AtEnd) throw new CalculatorException("括号不匹配");
                    return inner;
                }

                if (c == '\u03c0' || c == '\u03a0') { _pos++; return Math.PI; }

                if (c == '\u221a')   // √
                {
                    _pos++;
                    return _engine.CallFunction("sqrt", SingleArgument());
                }

                if (c == '\u221b')   // ∛
                {
                    _pos++;
                    return _engine.CallFunction("cbrt", SingleArgument());
                }

                if (char.IsDigit(c) || c == '.') return ParseNumber();

                if (char.IsLetter(c)) return ParseIdentifier();

                throw new CalculatorException("表达式不完整");
            }

            /// <summary>√ / ∛ 后面的参数：优先取括号内表达式，没有括号就取一个因子。</summary>
            private List<double> SingleArgument()
            {
                var args = new List<double>();

                if (Take('('))
                {
                    if (Cur != ')')
                        args.Add(ParseExpression());
                    if (!Take(')') && !AtEnd) throw new CalculatorException("括号不匹配");
                }
                else
                {
                    args.Add(ParseFactor());
                }

                return args;
            }

            private double ParseNumber()
            {
                int start = _pos;

                while (_pos < _text.Length && char.IsDigit(_text[_pos])) _pos++;

                if (_pos < _text.Length && _text[_pos] == '.')
                {
                    _pos++;
                    while (_pos < _text.Length && char.IsDigit(_text[_pos])) _pos++;
                }

                // 科学计数法 1.2e5 / 3E-4
                if (_pos < _text.Length && (_text[_pos] == 'e' || _text[_pos] == 'E'))
                {
                    int save = _pos;
                    _pos++;
                    if (_pos < _text.Length && (_text[_pos] == '+' || _text[_pos] == '-')) _pos++;
                    if (_pos < _text.Length && char.IsDigit(_text[_pos]))
                    {
                        while (_pos < _text.Length && char.IsDigit(_text[_pos])) _pos++;
                    }
                    else
                    {
                        _pos = save;
                    }
                }

                string text = _text.Substring(start, _pos - start);
                if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value))
                    throw new CalculatorException("数字格式不正确");

                return value;
            }

            private double ParseIdentifier()
            {
                int start = _pos;
                while (_pos < _text.Length && (char.IsLetterOrDigit(_text[_pos]) || _text[_pos] == '_')) _pos++;

                string name = _text.Substring(start, _pos - start);

                switch (name.ToLowerInvariant())
                {
                    case "e": return Math.E;
                    case "pi": return Math.PI;
                }

                SkipSpaces();
                if (_pos >= _text.Length || _text[_pos] != '(')
                    throw new CalculatorException("函数 " + name + " 缺少括号");

                _pos++;   // 吃掉 '('

                var args = new List<double>();
                if (Cur != ')')
                {
                    args.Add(ParseExpression());
                    while (Take(',')) args.Add(ParseExpression());
                }

                if (!Take(')') && !AtEnd) throw new CalculatorException("括号不匹配");

                return _engine.CallFunction(name, args);
            }

            /// <summary>判断刚解析出来的这一段是不是纯粹的「数字%」，用于 MS 的百分比语义。</summary>
            private static bool IsPlainPercent(string segment)
            {
                if (string.IsNullOrEmpty(segment)) return false;
                if (segment[segment.Length - 1] != '%') return false;

                bool hasDigit = false;
                bool hasDot = false;

                for (int i = 0; i < segment.Length - 1; i++)
                {
                    char c = segment[i];
                    if (char.IsDigit(c)) { hasDigit = true; continue; }
                    if (c == '.' && !hasDot) { hasDot = true; continue; }
                    if (char.IsWhiteSpace(c)) continue;
                    return false;
                }

                return hasDigit;
            }
        }
    }
}
