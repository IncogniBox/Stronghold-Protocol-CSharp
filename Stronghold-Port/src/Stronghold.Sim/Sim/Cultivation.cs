// Stronghold.Sim / Cultivation.cs
//
// 逐行移植自 public/js/screens/cultivation.js 的纯逻辑：练度名称 / 效果文案、潜能能不能改、以及一行养成视图。
// data 的查询由宿主注入（`lookup('effects', id)`），协议判据用 ProtocolExtras.CharPotentialChanges。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class Cultivation
    {
        /// <summary>effects.json 未载入时的练度全名（msgid）。</summary>
        public static readonly string[] FALLBACK_NAMES =
            { "未精英化", "精英阶段1", "精英阶段2", "精英阶段2-60级" };

        /// <summary>下拉里显示的短名（全名作 title）。</summary>
        public static readonly string[] SHORT_NAMES =
            { "未精英化", "精英1", "精英2", "精英2 Lv.60" };

        static object Get(object o, string k) => KitShared.Get(o, k);

        static bool Truthy(object v) => Json.Truthy(v);

        /// <summary>JS 的数组下标：整数、或规范的数字字符串（`'01'` 不是下标）；其余没有这一项。</summary>
        static int? IndexOf(object n, int count)
        {
            double d;
            if (n is double dv) d = dv;
            else if (n is string s && s.Length > 0 && (s == "0" || (s[0] != '0' && s.All(char.IsDigit)))
                && double.TryParse(s, System.Globalization.NumberStyles.Integer,
                    System.Globalization.CultureInfo.InvariantCulture, out var parsed)) d = parsed;
            else return null;
            if (double.IsNaN(d) || double.IsInfinity(d) || Math.Floor(d) != d) return null;
            if (d < 0 || d >= count) return null;
            return (int)d;
        }

        static string EffectId(object n)
        {
            var i = IndexOf(n, Potential.CULTIVATE_EFFECTS.Length);
            return i.HasValue ? Potential.CULTIVATE_EFFECTS[i.Value] : null;
        }

        static string FallbackName(object n)
        {
            var i = IndexOf(n, FALLBACK_NAMES.Length);
            return i.HasValue ? FALLBACK_NAMES[i.Value] : "";
        }

        /// <summary>练度 `n` 的官方名（effects.json `name`），没有就退回缺省名。</summary>
        public static string CultivateName(object n, Func<string, Dictionary<string, object>> lookupEffects)
        {
            string id = EffectId(n);
            var rec = id != null ? lookupEffects?.Invoke(id) : null;
            object name = Get(rec, "name");
            if (name is string ns && ns.Length > 0) return ns;
            return I18n.T(FallbackName(n));
        }

        /// <summary>练度 `n` 的官方效果文案（effects.json `desc`），没有就是空串。</summary>
        public static string CultivateDesc(object n, Func<string, Dictionary<string, object>> lookupEffects)
        {
            string id = EffectId(n);
            var rec = id != null ? lookupEffects?.Invoke(id) : null;
            object desc = Get(rec, "desc");
            return desc is string ds ? ds : "";
        }

        /// <summary>官方的 charId 恒可改；插件 `char_x_` 只有带潜能曲线才可改。</summary>
        public static bool PotentialEditable(string charId, Dictionary<string, object> tables)
            => ProtocolExtras.CharPotentialChanges(tables, charId);

        /// <summary>
        /// 一行养成：当前潜能 / 练度、潜能能不能改，以及「是否偏离缺省」——控件不显示的潜能不算可见变化，
        /// 练度仍然算。
        /// </summary>
        public static Dictionary<string, object> CultivationView(string charId, object ops, Dictionary<string, object> tables)
        {
            var cur = LoadoutModel.OpsOf(ops, charId);
            bool potentialOn = PotentialEditable(charId, tables);
            double potential = (double)cur["potential"];
            double cultivate = (double)cur["cultivate"];
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["potential"] = potential,
                ["cultivate"] = cultivate,
                ["potentialOn"] = potentialOn,
                ["changed"] = cultivate != Potential.CULTIVATE_DEFAULT
                    || (potentialOn && potential != Potential.POTENTIAL_DEFAULT),
            };
        }
    }
}
