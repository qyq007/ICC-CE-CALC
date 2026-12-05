using System;
using System.Collections.Generic;
using System.Linq;

namespace ICCCalc.Core
{
    /// <summary>按键外观分类，决定按键配色。</summary>
    public enum KeyStyle
    {
        Digit,
        Function,
        Operator,
        Equals
    }

    /// <summary>按键被按下后的行为。</summary>
    public enum KeyBehavior
    {
        /// <summary>向表达式追加文本（数字、运算符、函数前缀等）。</summary>
        Insert,
        /// <summary>求值并显示结果。</summary>
        Evaluate,
        /// <summary>全部清除。</summary>
        ClearAll,
        /// <summary>清除当前正在输入的操作数。</summary>
        ClearEntry,
        /// <summary>退格，删除末尾一个记号。</summary>
        Backspace,
        /// <summary>翻转末尾操作数的正负号。</summary>
        ToggleSign,
        /// <summary>对当前值做一元运算（倒数、度分秒换算）。</summary>
        ApplyUnary,
        MemoryClear,
        MemoryRecall,
        MemoryAdd,
        MemorySubtract,
        MemoryStore,
        /// <summary>切换角单位 DEG → RAD → GRAD。</summary>
        CycleAngleUnit,
        /// <summary>插入一个随机数。</summary>
        RandomNumber
    }

    /// <summary>ApplyUnary 支持的一元运算。</summary>
    public enum UnaryKind
    {
        Reciprocal,
        ToDms,
        FromDms
    }

    /// <summary>
    /// 一个可选按键的定义。它是「运算符号组件」的最小单位：
    /// 布局里的每个按键节点只保存 <see cref="Id"/>，外观与行为都从这里取。
    /// </summary>
    public sealed class KeyAction
    {
        public string Id { get; set; }
        public string Label { get; set; }
        public string Category { get; set; }
        public KeyStyle Style { get; set; }
        public KeyBehavior Behavior { get; set; }
        public string Insert { get; set; }
        public string Tooltip { get; set; }
        public UnaryKind Unary { get; set; }

        public override string ToString()
        {
            return (Label ?? Id) + " · " + Category;
        }
    }

    /// <summary>
    /// 全部可用的按键（运算符号组件）目录，基本对齐 Windows 计算器科学模式的键盘。
    /// 设置界面里的「组件库」就是按 <see cref="Category"/> 分组的这张表。
    /// </summary>
    public static class KeyCatalog
    {
        private static readonly List<KeyAction> Items = new List<KeyAction>();
        private static readonly Dictionary<string, KeyAction> Map =
            new Dictionary<string, KeyAction>(StringComparer.OrdinalIgnoreCase);

        /// <summary>设置界面里组件库的分组顺序。</summary>
        public static readonly string[] CategoryOrder =
        {
            "数字", "基本运算", "清除", "幂与根", "对数与指数", "三角函数", "数值处理", "常量", "内存", "角度"
        };

        static KeyCatalog()
        {
            // ── 数字 ─────────────────────────────────────────────
            for (int i = 0; i <= 9; i++)
                Add(i.ToString(), i.ToString(), "数字", KeyStyle.Digit, KeyBehavior.Insert, i.ToString(),
                    "输入数字 " + i);

            Add("dot", ".", "数字", KeyStyle.Digit, KeyBehavior.Insert, ".", "小数点");
            Add("ee", "EE", "数字", KeyStyle.Function, KeyBehavior.Insert, "×10^",
                "科学计数法：插入 ×10^n");
            Add("comma", "，", "数字", KeyStyle.Function, KeyBehavior.Insert, ",",
                "参数分隔符，用于 log(真数, 底) 这类双参数函数");

            // ── 基本运算 ─────────────────────────────────────────
            Add("add", "+", "基本运算", KeyStyle.Operator, KeyBehavior.Insert, "+", "加");
            Add("sub", "−", "基本运算", KeyStyle.Operator, KeyBehavior.Insert, "−", "减");
            Add("mul", "×", "基本运算", KeyStyle.Operator, KeyBehavior.Insert, "×", "乘");
            Add("div", "÷", "基本运算", KeyStyle.Operator, KeyBehavior.Insert, "÷", "除");
            Add("pow", "xʸ", "基本运算", KeyStyle.Operator, KeyBehavior.Insert, "^", "乘方：a^b");
            Add("pct", "%", "基本运算", KeyStyle.Function, KeyBehavior.Insert, "%",
                "百分号。A + B% 按 A + A×B% 计算（与 Windows 计算器一致）");
            Add("neg", "±", "基本运算", KeyStyle.Function, KeyBehavior.ToggleSign, null, "正负号");
            Add("lparen", "(", "基本运算", KeyStyle.Function, KeyBehavior.Insert, "(", "左括号");
            Add("rparen", ")", "基本运算", KeyStyle.Function, KeyBehavior.Insert, ")", "右括号");
            Add("eq", "=", "基本运算", KeyStyle.Equals, KeyBehavior.Evaluate, null, "计算结果（Enter）");

            // ── 清除 ─────────────────────────────────────────────
            Add("clear", "C", "清除", KeyStyle.Function, KeyBehavior.ClearAll, null, "全部清除（Esc）");
            Add("ce", "CE", "清除", KeyStyle.Function, KeyBehavior.ClearEntry, null, "清除当前操作数");
            Add("back", "←", "清除", KeyStyle.Function, KeyBehavior.Backspace, null, "退格（Backspace）");

            // ── 幂与根 ───────────────────────────────────────────
            Add("sqr", "x²", "幂与根", KeyStyle.Function, KeyBehavior.Insert, "^2", "平方");
            Add("cube", "x³", "幂与根", KeyStyle.Function, KeyBehavior.Insert, "^3", "立方");
            Add("recip", "1/x", "幂与根", KeyStyle.Function, KeyBehavior.Insert, "1/(",
                "倒数：1/x");
            Add("sqrt", "√x", "幂与根", KeyStyle.Function, KeyBehavior.Insert, "√(", "平方根");
            Add("cbrt", "∛x", "幂与根", KeyStyle.Function, KeyBehavior.Insert, "∛(", "立方根");
            Add("nroot", "ʸ√x", "幂与根", KeyStyle.Function, KeyBehavior.Insert, "^(1/",
                "n 次方根：先输入被开方数，再点这个键，然后输入次数");
            Add("pow2", "2ˣ", "幂与根", KeyStyle.Function, KeyBehavior.Insert, "2^", "2 的 x 次幂");
            Add("pow10", "10ˣ", "幂与根", KeyStyle.Function, KeyBehavior.Insert, "10^", "10 的 x 次幂");
            Add("powexp", "eˣ", "幂与根", KeyStyle.Function, KeyBehavior.Insert, "e^", "e 的 x 次幂");

            // ── 对数与指数 ───────────────────────────────────────
            Add("ln", "ln", "对数与指数", KeyStyle.Function, KeyBehavior.Insert, "ln(", "自然对数");
            Add("log", "log", "对数与指数", KeyStyle.Function, KeyBehavior.Insert, "log(", "常用对数（底 10）");
            Add("log2", "log₂", "对数与指数", KeyStyle.Function, KeyBehavior.Insert, "log2(", "以 2 为底的对数");
            Add("logb", "log_b", "对数与指数", KeyStyle.Function, KeyBehavior.Insert, "logb(",
                "任意底对数：logb(真数，底)");
            Add("exp", "exp", "对数与指数", KeyStyle.Function, KeyBehavior.Insert, "exp(", "e 的 x 次幂函数");

            // ── 三角函数 ─────────────────────────────────────────
            Add("sin", "sin", "三角函数", KeyStyle.Function, KeyBehavior.Insert, "sin(", "正弦");
            Add("cos", "cos", "三角函数", KeyStyle.Function, KeyBehavior.Insert, "cos(", "余弦");
            Add("tan", "tan", "三角函数", KeyStyle.Function, KeyBehavior.Insert, "tan(", "正切");
            Add("asin", "sin⁻¹", "三角函数", KeyStyle.Function, KeyBehavior.Insert, "asin(", "反正弦");
            Add("acos", "cos⁻¹", "三角函数", KeyStyle.Function, KeyBehavior.Insert, "acos(", "反余弦");
            Add("atan", "tan⁻¹", "三角函数", KeyStyle.Function, KeyBehavior.Insert, "atan(", "反正切");
            Add("sinh", "sinh", "三角函数", KeyStyle.Function, KeyBehavior.Insert, "sinh(", "双曲正弦");
            Add("cosh", "cosh", "三角函数", KeyStyle.Function, KeyBehavior.Insert, "cosh(", "双曲余弦");
            Add("tanh", "tanh", "三角函数", KeyStyle.Function, KeyBehavior.Insert, "tanh(", "双曲正切");
            Add("asinh", "sinh⁻¹", "三角函数", KeyStyle.Function, KeyBehavior.Insert, "asinh(", "反双曲正弦");
            Add("acosh", "cosh⁻¹", "三角函数", KeyStyle.Function, KeyBehavior.Insert, "acosh(", "反双曲余弦");
            Add("atanh", "tanh⁻¹", "三角函数", KeyStyle.Function, KeyBehavior.Insert, "atanh(", "反双曲正切");
            Add("sec", "sec", "三角函数", KeyStyle.Function, KeyBehavior.Insert, "sec(", "正割");
            Add("csc", "csc", "三角函数", KeyStyle.Function, KeyBehavior.Insert, "csc(", "余割");
            Add("cot", "cot", "三角函数", KeyStyle.Function, KeyBehavior.Insert, "cot(", "余切");

            // ── 数值处理 ─────────────────────────────────────────
            Add("abs", "|x|", "数值处理", KeyStyle.Function, KeyBehavior.Insert, "abs(", "绝对值");
            Add("floor", "floor", "数值处理", KeyStyle.Function, KeyBehavior.Insert, "floor(", "向下取整");
            Add("ceil", "ceil", "数值处理", KeyStyle.Function, KeyBehavior.Insert, "ceil(", "向上取整");
            Add("int", "Int", "数值处理", KeyStyle.Function, KeyBehavior.Insert, "int(", "取整数部分（向零取整）");
            Add("frac", "Frac", "数值处理", KeyStyle.Function, KeyBehavior.Insert, "frac(", "取小数部分");
            Add("round", "round", "数值处理", KeyStyle.Function, KeyBehavior.Insert, "round(", "四舍五入");
            Add("fact", "n!", "数值处理", KeyStyle.Function, KeyBehavior.Insert, "!", "阶乘");
            Add("mod", "mod", "数值处理", KeyStyle.Function, KeyBehavior.Insert, "mod ", "取余：a mod b");
            Add("rand", "Rand", "数值处理", KeyStyle.Function, KeyBehavior.RandomNumber, null,
                "插入一个 0~1 之间的随机数");
            Add("sign", "sgn", "数值处理", KeyStyle.Function, KeyBehavior.Insert, "sign(", "符号函数");

            // ── 常量 ─────────────────────────────────────────────
            Add("pi", "π", "常量", KeyStyle.Function, KeyBehavior.Insert, "π", "圆周率 π ≈ 3.14159");
            Add("e", "e", "常量", KeyStyle.Function, KeyBehavior.Insert, "e", "自然常数 e ≈ 2.71828");

            // ── 内存 ─────────────────────────────────────────────
            Add("mc", "MC", "内存", KeyStyle.Function, KeyBehavior.MemoryClear, null, "清除内存");
            Add("mr", "MR", "内存", KeyStyle.Function, KeyBehavior.MemoryRecall, null, "读取内存");
            Add("ms", "MS", "内存", KeyStyle.Function, KeyBehavior.MemoryStore, null, "把当前值存入内存");
            Add("mplus", "M+", "内存", KeyStyle.Function, KeyBehavior.MemoryAdd, null, "内存加上当前值");
            Add("mminus", "M−", "内存", KeyStyle.Function, KeyBehavior.MemorySubtract, null,
                "内存减去当前值");

            // ── 角度 ─────────────────────────────────────────────
            Add("angle", "DEG", "角度", KeyStyle.Function, KeyBehavior.CycleAngleUnit, null,
                "切换角单位：DEG → RAD → GRAD");
            Add("dms", "dms", "角度", KeyStyle.Function, KeyBehavior.Insert, "dms(",
                "十进制度转度分秒（1.5 → 1.3）");
            Add("deg", "deg", "角度", KeyStyle.Function, KeyBehavior.Insert, "deg(",
                "度分秒转十进制度（1.3 → 1.5）");
        }

        private static void Add(string id, string label, string category, KeyStyle style,
            KeyBehavior behavior, string insert, string tooltip, UnaryKind unary = UnaryKind.Reciprocal)
        {
            var item = new KeyAction
            {
                Id = id,
                Label = label,
                Category = category,
                Style = style,
                Behavior = behavior,
                Insert = insert,
                Tooltip = tooltip,
                Unary = unary
            };

            Items.Add(item);
            Map[id] = item;
        }

        public static IReadOnlyList<KeyAction> All => Items;

        public static KeyAction Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            return Map.TryGetValue(id, out KeyAction action) ? action : null;
        }

        /// <summary>按分类分组（分类顺序固定，空分类不出现）。</summary>
        public static IEnumerable<IGrouping<string, KeyAction>> ByCategory()
        {
            return CategoryOrder
                .Select(category => (IGrouping<string, KeyAction>)new CategoryGroup(category,
                    Items.Where(i => i.Category == category).ToList()))
                .Where(g => g.Any());
        }

        private sealed class CategoryGroup : IGrouping<string, KeyAction>
        {
            private readonly List<KeyAction> _items;

            public CategoryGroup(string key, List<KeyAction> items)
            {
                Key = key;
                _items = items;
            }

            public string Key { get; }

            public IEnumerator<KeyAction> GetEnumerator() => _items.GetEnumerator();

            System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()
                => _items.GetEnumerator();
        }
    }
}
