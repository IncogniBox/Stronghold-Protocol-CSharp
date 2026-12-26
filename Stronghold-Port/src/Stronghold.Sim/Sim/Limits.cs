// Stronghold.Sim / Limits.cs
//
// 原工程 shared/plugins/limits.js + officialBounds.js 的最小面（技能运行时用来钳制次数）。
// 快照由 SimData 的 DataSource 构造时 EnsureFrom 安装（server/data.js getData 的 rememberOfficialBounds）；
// 未安装时 fieldCap / bbCap 取 PLUGIN_BOUND_FLOOR（64）。
namespace Stronghold.Sim
{
    public static class Limits
    {
        public const double PLUGIN_BOUND_FACTOR = 10;
        public const double PLUGIN_BOUND_FLOOR = 64;

        /// <summary>officialBounds.fieldCap：无快照时取 PLUGIN_BOUND_FLOOR。</summary>
        public static double FieldCap(string name) => OfficialBounds.DataBound(OfficialBounds.FieldMax(name));

        /// <summary>officialBounds.bbCap：无快照时同样取 PLUGIN_BOUND_FLOOR。</summary>
        public static double BbCap(string key) => OfficialBounds.DataBound(OfficialBounds.BbMax(key));

        /// <summary>officialBounds.officialBbMax：无快照时没有官方值。</summary>
        public static double? OfficialBbMax(string key) => OfficialBounds.BbMax(key);

        /// <summary>officialBounds.officialFieldMax：无快照时没有官方值。</summary>
        public static double? OfficialFieldMax(string key) => OfficialBounds.FieldMax(key);

        /// <summary>officialBounds.officialBoundsReady：remember / install 之后为 true。</summary>
        public static bool OfficialBoundsReady() => OfficialBounds.Ready;

        /// <summary>limits.boundedCount（与插件侧同一实现：JS Number 语义，含 bool / 数组）。</summary>
        public static double BoundedCount(object value, double max, double fallback)
            => PluginLimits.BoundedCount(value, max, fallback);
    }
}
