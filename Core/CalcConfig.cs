using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ICCCalc.Core
{
    /// <summary>插件配置：布局树 + 全局计算选项。</summary>
    public sealed class CalcConfig
    {
        public int Version { get; set; } = 2;

        /// <summary>根节点（一个文件夹，代表主键盘）。</summary>
        public LayoutNode Root { get; set; } = DefaultLayout.Create();

        /// <summary>角单位：Deg / Rad / Grad。</summary>
        public string AngleUnit { get; set; } = "Deg";

        /// <summary>结果最多保留的小数位。</summary>
        public int DecimalPlaces { get; set; } = 10;

        /// <summary>结果是否加千分位。</summary>
        public bool GroupDigits { get; set; } = true;

        /// <summary>输入过程中是否实时预览结果。</summary>
        public bool LivePreview { get; set; } = true;

        /// <summary>首次使用引导是否已经看过。</summary>
        public bool FirstRunGuideDone { get; set; }
    }

    /// <summary>
    /// 配置读写。文件放在宿主分配的插件配置目录里（通常是
    /// &lt;ICC-CE&gt;\PluginConfigs\com.iccce.calculator\calculator-settings.json）。
    /// 所有界面都通过这里读写，任何一处保存后其它界面通过 <see cref="Changed"/> 刷新。
    /// </summary>
    public static class ConfigStore
    {
        private const string FileName = "calculator-settings.json";

        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        private static string _folder;

        public static CalcConfig Current { get; private set; } = new CalcConfig();

        /// <summary>配置发生变化（保存、重置、外部导入）时触发。</summary>
        public static event Action Changed;

        /// <summary>日志回调，由插件入口注入。</summary>
        public static Action<string> Logger { get; set; }

        public static string FilePath => Path.Combine(_folder ?? string.Empty, FileName);

        /// <summary>由插件入口在 Initialize 时调用一次。</summary>
        public static void Initialize(string configFolder)
        {
            _folder = ResolveFolder(configFolder);
            Load();
        }

        public static void Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    string json = File.ReadAllText(FilePath);
                    CalcConfig loaded = JsonSerializer.Deserialize<CalcConfig>(json, JsonOptions);
                    if (loaded != null)
                    {
                        Current = loaded;
                        Normalize(Current);
                        return;
                    }
                }
            }
            catch (Exception ex)
            {
                Log("读取配置失败，改用默认配置：" + ex.Message);
            }

            Current = new CalcConfig();
            Normalize(Current);
            Save(silent: true);
        }

        /// <summary>保存到磁盘并通知所有界面刷新。</summary>
        public static void Save(bool silent = false)
        {
            Normalize(Current);

            try
            {
                Directory.CreateDirectory(_folder);
                string json = JsonSerializer.Serialize(Current, JsonOptions);
                File.WriteAllText(FilePath, json);
            }
            catch (Exception ex)
            {
                Log("保存配置失败：" + ex.Message);
            }

            if (!silent) RaiseChanged();
        }

        /// <summary>只通知界面刷新，不写盘（用于拖拽过程中的即时预览）。</summary>
        public static void RaiseChanged()
        {
            try
            {
                Changed?.Invoke();
            }
            catch (Exception ex)
            {
                Log("刷新界面失败：" + ex.Message);
            }
        }

        public static void ResetLayout()
        {
            Current.Root = DefaultLayout.Create();
            Save();
        }

        public static void ResetAll()
        {
            bool firstRunDone = Current.FirstRunGuideDone;
            Current = new CalcConfig { FirstRunGuideDone = firstRunDone };
            Normalize(Current);
            Save();
        }

        public static AngleUnit GetAngleUnit()
        {
            switch ((Current.AngleUnit ?? "Deg").ToLowerInvariant())
            {
                case "rad": return AngleUnit.Radian;
                case "grad": return AngleUnit.Gradian;
                default: return AngleUnit.Degree;
            }
        }

        public static void SetAngleUnit(AngleUnit unit)
        {
            Current.AngleUnit = unit == AngleUnit.Radian ? "Rad"
                              : unit == AngleUnit.Gradian ? "Grad" : "Deg";
        }

        public static string AngleUnitText()
        {
            switch (GetAngleUnit())
            {
                case AngleUnit.Radian: return "RAD";
                case AngleUnit.Gradian: return "GRAD";
                default: return "DEG";
            }
        }

        /// <summary>按当前配置构造一个求值器。</summary>
        public static CalculatorEngine CreateEngine()
        {
            return new CalculatorEngine
            {
                AngleUnit = GetAngleUnit(),
                GroupDigits = Current.GroupDigits,
                MaxDecimals = Current.DecimalPlaces
            };
        }

        // ─────────────────────────── 内部 ───────────────────────────

        private static void Normalize(CalcConfig config)
        {
            if (config.Root == null) config.Root = DefaultLayout.Create();
            config.Root = DefaultLayout.Sanitize(config.Root);

            if (config.DecimalPlaces < 0) config.DecimalPlaces = 0;
            if (config.DecimalPlaces > 15) config.DecimalPlaces = 15;

            string unit = (config.AngleUnit ?? "Deg").ToLowerInvariant();
            if (unit != "rad" && unit != "grad" && unit != "deg") config.AngleUnit = "Deg";
            else config.AngleUnit = char.ToUpperInvariant(unit[0]) + unit.Substring(1);
        }

        private static string ResolveFolder(string preferred)
        {
            if (!string.IsNullOrWhiteSpace(preferred))
            {
                try
                {
                    Directory.CreateDirectory(preferred);
                    return preferred;
                }
                catch (Exception ex)
                {
                    Log("插件配置目录不可用，改用用户目录：" + ex.Message);
                }
            }

            string fallback = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ICC-Calc");
            Directory.CreateDirectory(fallback);
            return fallback;
        }

        private static void Log(string message)
        {
            try
            {
                Logger?.Invoke(message);
            }
            catch
            {
                // 日志失败不影响配置读写
            }
        }
    }
}
