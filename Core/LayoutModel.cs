using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace ICCCalc.Core
{
    /// <summary>
    /// 布局节点：要么是一个按键，要么是一个文件夹。
    /// 文件夹可以嵌套文件夹，所以「设置里的组件」是一棵树而不是一排按钮。
    /// </summary>
    public sealed class LayoutNode
    {
        /// <summary>"key" 或 "folder"。</summary>
        public string Type { get; set; } = "key";

        /// <summary>按键 = 组件库里的 KeyAction.Id；文件夹留空。</summary>
        public string Action { get; set; }

        /// <summary>显示文本覆盖。为空时用 KeyAction 的默认文本。</summary>
        public string Label { get; set; }

        /// <summary>样式覆盖："Digit" / "Function" / "Operator" / "Equals"；空 = 跟随组件默认。</summary>
        public string Style { get; set; }

        /// <summary>按键占几列（1-3）。</summary>
        public int Span { get; set; } = 1;

        /// <summary>文件夹内每行几列（1-8）。</summary>
        public int Columns { get; set; } = 4;

        /// <summary>覆盖键盘（默认）：点文件夹后整块键盘换成文件夹里的内容。</summary>
        public const string ModeOverlay = "Overlay";

        /// <summary>左侧小窗：点文件夹在旁边弹出一个小面板，主键盘保持可见。</summary>
        public const string ModePopover = "Popover";

        /// <summary>
        /// 文件夹的打开方式："Overlay" / "Popover"；空 = Overlay（旧配置不用迁移）。
        /// 按键节点忽略这个字段。
        /// </summary>
        public string OpenMode { get; set; }

        public List<LayoutNode> Children { get; set; } = new List<LayoutNode>();

        [JsonIgnore]
        public bool IsFolder => string.Equals(Type, "folder", StringComparison.OrdinalIgnoreCase);

        /// <summary>这个文件夹是否用「左侧小窗」打开。</summary>
        [JsonIgnore]
        public bool IsPopover => IsFolder && string.Equals(OpenMode, ModePopover, StringComparison.OrdinalIgnoreCase);

        [JsonIgnore]
        public KeyAction Key => KeyCatalog.Find(Action);

        public LayoutNode Clone()
        {
            var copy = new LayoutNode
            {
                Type = Type,
                Action = Action,
                Label = Label,
                Style = Style,
                Span = Span,
                Columns = Columns,
                OpenMode = OpenMode
            };

            if (Children != null)
                foreach (LayoutNode child in Children)
                    copy.Children.Add(child.Clone());

            return copy;
        }

        /// <summary>这个节点显示的文字。</summary>
        public string DisplayLabel()
        {
            if (!string.IsNullOrWhiteSpace(Label)) return Label;
            if (IsFolder) return "文件夹";
            return Key?.Label ?? "?";
        }

        /// <summary>把握不到的样式字段解析成枚举。</summary>
        public KeyStyle ResolveStyle(KeyStyle fallback)
        {
            if (string.IsNullOrWhiteSpace(Style)) return Key?.Style ?? fallback;
            return Enum.TryParse(Style, true, out KeyStyle parsed) ? parsed : fallback;
        }

        /// <summary>文件夹的有效列数。</summary>
        public int EffectiveColumns => Math.Max(1, Math.Min(10, Columns <= 0 ? 4 : Columns));

        public static LayoutNode KeyNode(string actionId, string label = null, string style = null)
        {
            return new LayoutNode
            {
                Type = "key",
                Action = actionId,
                Label = label,
                Style = style
            };
        }

        public static LayoutNode Folder(string label, int columns, params LayoutNode[] children)
        {
            var folder = new LayoutNode
            {
                Type = "folder",
                Label = label,
                Columns = columns
            };

            if (children != null)
                foreach (LayoutNode child in children)
                    folder.Children.Add(child);

            return folder;
        }
    }

    /// <summary>安装后使用的默认布局：科学模式主键盘 + 科学 / 三角 / 双曲 / 内存 文件夹。</summary>
    public static class DefaultLayout
    {
        public static LayoutNode Create()
        {
            var root = new LayoutNode { Type = "folder", Label = "计算器", Columns = 6 };

            // 科学
            var science = LayoutNode.Folder("科学", 4,
                LayoutNode.KeyNode("ln"),
                LayoutNode.KeyNode("log"),
                LayoutNode.KeyNode("log2"),
                LayoutNode.KeyNode("logb"),
                LayoutNode.KeyNode("powexp"),
                LayoutNode.KeyNode("pow10"),
                LayoutNode.KeyNode("pow2"),
                LayoutNode.KeyNode("ee"),
                LayoutNode.KeyNode("cube"),
                LayoutNode.KeyNode("cbrt"),
                LayoutNode.KeyNode("nroot"),
                LayoutNode.KeyNode("fact"),
                LayoutNode.KeyNode("abs"),
                LayoutNode.KeyNode("floor"),
                LayoutNode.KeyNode("ceil"),
                LayoutNode.KeyNode("mod"),
                LayoutNode.KeyNode("rand"),
                LayoutNode.KeyNode("dms"),
                LayoutNode.KeyNode("comma"),
                LayoutNode.KeyNode("exp"));

            // 双曲（演示「文件夹里再放文件夹」）
            var hyperbolic = LayoutNode.Folder("双曲", 4,
                LayoutNode.KeyNode("sinh"),
                LayoutNode.KeyNode("cosh"),
                LayoutNode.KeyNode("tanh"),
                LayoutNode.KeyNode("asinh"),
                LayoutNode.KeyNode("acosh"),
                LayoutNode.KeyNode("atanh"));

            // 三角
            var trigonometry = LayoutNode.Folder("三角", 4,
                LayoutNode.KeyNode("sin"),
                LayoutNode.KeyNode("cos"),
                LayoutNode.KeyNode("tan"),
                LayoutNode.KeyNode("angle"),
                LayoutNode.KeyNode("asin"),
                LayoutNode.KeyNode("acos"),
                LayoutNode.KeyNode("atan"),
                hyperbolic,
                LayoutNode.KeyNode("sec"),
                LayoutNode.KeyNode("csc"),
                LayoutNode.KeyNode("cot"),
                LayoutNode.KeyNode("deg"));

            // 内存
            var memory = LayoutNode.Folder("内存", 3,
                LayoutNode.KeyNode("mc"),
                LayoutNode.KeyNode("mr"),
                LayoutNode.KeyNode("ms"),
                LayoutNode.KeyNode("mplus"),
                LayoutNode.KeyNode("mminus"));

            root.Children.Add(science);
            root.Children.Add(trigonometry);
            root.Children.Add(memory);

            root.Children.Add(LayoutNode.KeyNode("back"));
            root.Children.Add(LayoutNode.KeyNode("clear"));
            root.Children.Add(LayoutNode.KeyNode("div"));

            root.Children.Add(LayoutNode.KeyNode("sqr"));
            root.Children.Add(LayoutNode.KeyNode("sqrt"));

            for (int i = 7; i <= 9; i++)
                root.Children.Add(LayoutNode.KeyNode(i.ToString()));

            root.Children.Add(LayoutNode.KeyNode("mul"));

            root.Children.Add(LayoutNode.KeyNode("recip"));
            root.Children.Add(LayoutNode.KeyNode("pow"));

            for (int i = 4; i <= 6; i++)
                root.Children.Add(LayoutNode.KeyNode(i.ToString()));

            root.Children.Add(LayoutNode.KeyNode("sub"));

            root.Children.Add(LayoutNode.KeyNode("pi"));
            root.Children.Add(LayoutNode.KeyNode("lparen"));

            for (int i = 1; i <= 3; i++)
                root.Children.Add(LayoutNode.KeyNode(i.ToString()));

            root.Children.Add(LayoutNode.KeyNode("add"));

            root.Children.Add(LayoutNode.KeyNode("e"));
            root.Children.Add(LayoutNode.KeyNode("rparen"));
            root.Children.Add(LayoutNode.KeyNode("0"));
            root.Children.Add(LayoutNode.KeyNode("dot"));
            root.Children.Add(LayoutNode.KeyNode("neg"));
            root.Children.Add(LayoutNode.KeyNode("eq"));

            return root;
        }

        /// <summary>只保留合法的按键（组件库里已经不存在的 Id 会被换成 0），并补全字段。</summary>
        public static LayoutNode Sanitize(LayoutNode node)
        {
            if (node == null) return Create();

            node.Type = node.IsFolder ? "folder" : "key";

            if (node.IsFolder)
            {
                if (node.Columns <= 0) node.Columns = 4;
                node.Children = node.Children ?? new List<LayoutNode>();

                // 打开方式只认两个值；认不出来（含旧配置的空值）一律当「覆盖键盘」
                node.OpenMode = node.IsPopover ? LayoutNode.ModePopover : null;

                var kept = new List<LayoutNode>();
                foreach (LayoutNode child in node.Children)
                {
                    if (child == null) continue;
                    LayoutNode fixedChild = Sanitize(child);

                    // 空文件夹要保留：用户可能刚建好还没往里放东西
                    kept.Add(fixedChild);
                }

                node.Children = kept;
            }
            else
            {
                if (string.IsNullOrEmpty(node.Action) || KeyCatalog.Find(node.Action) == null)
                    node.Action = "0";

                if (node.Span <= 0) node.Span = 1;
                node.OpenMode = null;
            }

            return node;
        }
    }
}
