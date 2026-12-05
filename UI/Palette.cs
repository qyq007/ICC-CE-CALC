using System.Windows.Media;

namespace ICCCalc.UI
{
    /// <summary>
    /// 计算器界面配色。跟随宿主深浅色主题切换，避免在白板/暗色界面里刺眼。
    /// </summary>
    public sealed class Palette
    {
        public Brush CardBackground { get; set; }
        public Brush CardBorder { get; set; }
        public Brush TitleForeground { get; set; }
        public Brush SubtleForeground { get; set; }

        public Brush DisplayBackground { get; set; }
        public Brush DisplayBorder { get; set; }
        public Brush ExpressionForeground { get; set; }
        public Brush ResultForeground { get; set; }

        /// <summary>计算失败时的提示色</summary>
        public Brush ErrorForeground { get; set; }

        public Brush KeyBackground { get; set; }
        public Brush KeyForeground { get; set; }
        public Brush KeyHover { get; set; }
        public Brush KeyPressed { get; set; }

        public Brush FunctionBackground { get; set; }
        public Brush FunctionForeground { get; set; }
        public Brush FunctionHover { get; set; }

        public Brush OperatorBackground { get; set; }
        public Brush OperatorForeground { get; set; }
        public Brush OperatorHover { get; set; }

        public Brush EqualsBackground { get; set; }
        public Brush EqualsForeground { get; set; }
        public Brush EqualsHover { get; set; }

        /// <summary>文件夹键（点进去还有一层按键）</summary>
        public Brush FolderBackground { get; set; }
        public Brush FolderForeground { get; set; }
        public Brush FolderHover { get; set; }
        public Brush FolderBorder { get; set; }

        public Brush ChromeHover { get; set; }

        /// <summary>设置界面里的分区底色</summary>
        public Brush SectionBackground { get; set; }
        public Brush SectionBorder { get; set; }

        /// <summary>输入框（TextBox）</summary>
        public Brush InputBackground { get; set; }
        public Brush InputBorder { get; set; }

        public Brush Accent { get; set; }

        /// <summary>按键悬停遮罩（半透明，叠在任意底色上都自然）</summary>
        public Brush HoverOverlay { get; set; }

        /// <summary>按键按下遮罩</summary>
        public Brush PressOverlay { get; set; }

        private static Brush B(string hex)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            brush.Freeze();
            return brush;
        }

        public static Palette Light()
        {
            return new Palette
            {
                CardBackground = B("#FFFFFF"),
                CardBorder = B("#E2E5EA"),
                TitleForeground = B("#1F2328"),
                SubtleForeground = B("#8A9099"),

                DisplayBackground = B("#F6F7F9"),
                DisplayBorder = B("#ECEEF2"),
                ExpressionForeground = B("#8A9099"),
                ResultForeground = B("#1F2328"),
                ErrorForeground = B("#D93025"),

                KeyBackground = B("#F2F3F5"),
                KeyForeground = B("#1F2328"),
                KeyHover = B("#E6E8EB"),
                KeyPressed = B("#D8DBDF"),

                FunctionBackground = B("#EDEFF2"),
                FunctionForeground = B("#4B5563"),
                FunctionHover = B("#E0E3E8"),

                OperatorBackground = B("#E8F0FE"),
                OperatorForeground = B("#1A62D6"),
                OperatorHover = B("#D8E5FD"),

                EqualsBackground = B("#1A62D6"),
                EqualsForeground = B("#FFFFFF"),
                EqualsHover = B("#1554BA"),

                FolderBackground = B("#FBF3E2"),
                FolderForeground = B("#8A5A12"),
                FolderHover = B("#F5E8CF"),
                FolderBorder = B("#EBD9B5"),

                ChromeHover = B("#EDEFF2"),

                SectionBackground = B("#FAFBFC"),
                SectionBorder = B("#E6E9ED"),
                InputBackground = B("#FFFFFF"),
                InputBorder = B("#D9DDE3"),
                Accent = B("#1A62D6"),

                HoverOverlay = B("#12000000"),
                PressOverlay = B("#20000000")
            };
        }

        public static Palette Dark()
        {
            return new Palette
            {
                CardBackground = B("#212429"),
                CardBorder = B("#34383F"),
                TitleForeground = B("#F2F4F7"),
                SubtleForeground = B("#8B929C"),

                DisplayBackground = B("#191C20"),
                DisplayBorder = B("#2C3036"),
                ExpressionForeground = B("#8B929C"),
                ResultForeground = B("#F2F4F7"),
                ErrorForeground = B("#FF7B72"),

                KeyBackground = B("#2C3036"),
                KeyForeground = B("#F2F4F7"),
                KeyHover = B("#373C43"),
                KeyPressed = B("#42474F"),

                FunctionBackground = B("#33383F"),
                FunctionForeground = B("#C8CDD4"),
                FunctionHover = B("#3E444C"),

                OperatorBackground = B("#22314A"),
                OperatorForeground = B("#7FAEFF"),
                OperatorHover = B("#2A3D5C"),

                EqualsBackground = B("#2F6FE0"),
                EqualsForeground = B("#FFFFFF"),
                EqualsHover = B("#3B7BF0"),

                FolderBackground = B("#3A3225"),
                FolderForeground = B("#E8C07D"),
                FolderHover = B("#463C2C"),
                FolderBorder = B("#4E4433"),

                ChromeHover = B("#33383F"),

                SectionBackground = B("#1B1E22"),
                SectionBorder = B("#34383F"),
                InputBackground = B("#26292E"),
                InputBorder = B("#3C4149"),
                Accent = B("#5B95F0"),

                HoverOverlay = B("#14FFFFFF"),
                PressOverlay = B("#22FFFFFF")
            };
        }
    }
}
