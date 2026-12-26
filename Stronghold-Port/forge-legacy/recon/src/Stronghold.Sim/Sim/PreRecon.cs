// Stronghold.Sim / PreRecon.cs
//
// 逐行移植自 public/js/screens/preRecon.js 的纯逻辑：重构协助 / 熔芯负载两张表、生效中的负载、
// 本局策略效果行、已交选择的容错形状、候选名字。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class PreRecon
    {
        public const double MAJOR_MAX = 2;
        public const double MINOR_MAX = 3;
        public const double STORY_MAX = 1;

        public static readonly List<object> ASSIST_OPTS = new List<object>
        {
            Opt("recon_assist_bond", "盟约重构",
                "<修整期结束时>已激活层数最高的核心盟约、附加盟约、故事集盟约各+10层。"),
            Opt("recon_assist_equip", "装备重构",
                "每回合前3次销毁装备时，获得1件不低于销毁装备阶级的随机装备，干员的装备可进行拆卸。"),
            Opt("recon_assist_data", "数据重构",
                "场上干员的基础攻击力、基础防御力、基础生命上限提升各+25%，法术抗性+25点。"),
        };

        public static readonly List<object> LOAD_OPTS = new List<object>
        {
            Opt("recon_load_bond", "盟约负载",
                "已激活层数最高的核心盟约、附加盟约、故事集盟约每层使敌人的生命上限提高0.1%。"),
            Opt("recon_load_equip", "装备负载",
                "干员未携带装备时的伤害下降25%，携带的装备阶级高于自身时使该装备的效果-50%并在3回合后自动销毁。（源石辅助仪、变形同构体不受自动销毁影响）"),
            Opt("recon_load_data", "数据负载",
                "敌人的基础攻击力、基础防御力、基础生命上限各+25%，法术抗性+25点。"),
        };

        static readonly Regex DIGITS = new Regex("^[0-9]+$", RegexOptions.CultureInvariant);

        static Dictionary<string, object> Opt(string id, string name, string desc)
            => new Dictionary<string, object>(StringComparer.Ordinal) { ["id"] = id, ["name"] = name, ["desc"] = desc };

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static string T(Func<object, object, string> t, object id, object prms = null) => (t ?? I18n.T)(id, prms);

        static Dictionary<string, object> OptOf(List<object> opts, object id)
        {
            foreach (var raw in opts)
                if (raw is Dictionary<string, object> o && Equals(Get(o, "id"), id)) return o;
            return null;
        }

        /// <summary>三条负载里没被排除的那两条；`load` 不是三条之一时为空（= 不指定，一条都不生效）。</summary>
        public static List<object> ActiveLoadOpts(object load)
        {
            var outp = new List<object>();
            if (load == null) return outp;
            bool known = false;
            foreach (var raw in LOAD_OPTS)
                if (raw is Dictionary<string, object> o && Equals(Get(o, "id"), load)) known = true;
            if (!known) return outp;
            foreach (var raw in LOAD_OPTS)
                if (raw is Dictionary<string, object> o && !Equals(Get(o, "id"), load)) outp.Add(o);
            return outp;
        }

        /// <summary>局内「策略效果」的两类行：本局的重构协助 + 生效中的两条熔芯负载。</summary>
        public static List<object> ReconProtocolRows(Dictionary<string, object> choices, object selfId,
            Func<object, object, string> t = null)
        {
            var outp = new List<object>();
            object cRaw = null;
            if (choices != null && selfId is string sid) choices.TryGetValue(sid, out cRaw);
            if (cRaw == null) return outp;
            var c = cRaw as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var assist = OptOf(ASSIST_OPTS, Get(c, "assist"));
            if (assist != null)
                outp.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["id"] = assist["id"], ["key"] = "assist", ["kind"] = T(t, "重构协助"),
                    ["name"] = T(t, assist["name"]), ["desc"] = T(t, assist["desc"]),
                });
            foreach (var raw in ActiveLoadOpts(Get(c, "load")))
            {
                var o = (Dictionary<string, object>)raw;
                outp.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["id"] = o["id"], ["key"] = "load", ["kind"] = T(t, "熔芯负载"),
                    ["name"] = T(t, o["name"]), ["desc"] = T(t, o["desc"]),
                });
            }
            return outp;
        }

        /// <summary>已交的选择容错成 `{ major, minor, story, bosses, assist, load, ban }`。</summary>
        public static Dictionary<string, object> NormalizeChoice(object raw)
        {
            var o = raw as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var major = new List<object>();
            if (Get(o, "major") is List<object> ml)
                foreach (var x in ml) if (x is string s) major.Add(s);
            var minor = new List<object>();
            if (Get(o, "minor") is List<object> nl)
                foreach (var x in nl) if (x is string s) minor.Add(s);
            var bosses = new Dictionary<string, object>(StringComparer.Ordinal);
            if (Get(o, "bosses") is Dictionary<string, object> bs)
                foreach (var kv in bs)
                    if (kv.Value is string && DIGITS.IsMatch(kv.Key)) bosses[kv.Key] = kv.Value;
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["major"] = major,
                ["minor"] = minor,
                ["story"] = Get(o, "story") is string story ? story : null,
                ["bosses"] = bosses,
                ["assist"] = Get(o, "assist") is string assist ? assist : null,
                ["load"] = Get(o, "load") is string load ? load : null,
                ["ban"] = Get(o, "ban") is string ban ? ban : null,
            };
        }

        /// <summary>候选 id → 它每个 key 上敌人的名字（查不到退回 key），用「、」连接。</summary>
        public static string ChoiceNames(object choices, object id, Func<string, Dictionary<string, object>> enemy,
            Func<object, object, string> t = null)
        {
            Dictionary<string, object> ch = null;
            if (choices is List<object> list)
                foreach (var raw in list)
                    if (raw is Dictionary<string, object> c && Equals(Get(c, "id"), id)) { ch = c; break; }
            if (ch == null) return id as string ?? DataUtils.JsString(id);
            var names = new List<string>();
            if (Get(ch, "keys") is List<object> keys)
                foreach (var k in keys)
                {
                    string key = k as string ?? DataUtils.JsString(k);
                    var rec = enemy?.Invoke(key);
                    object name = Get(rec, "name");
                    names.Add(Json.Truthy(name) ? DataUtils.JsString(name) : key);
                }
            return string.Join(T(t, "、"), names);
        }

        /// <summary>同上，候选来自已移植的 `ReconModes.RECON_TRIAL_BOSSES`。</summary>
        public static string ChoiceNames(IReadOnlyList<ReconTrialChoice> choices, string id,
            Func<string, Dictionary<string, object>> enemy, Func<object, object, string> t = null)
        {
            var ch = choices?.FirstOrDefault(c => c != null && c.id == id);
            if (ch == null) return id;
            var names = new List<string>();
            foreach (var key in ch.keys)
            {
                var rec = enemy?.Invoke(key);
                object name = Get(rec, "name");
                names.Add(Json.Truthy(name) ? DataUtils.JsString(name) : key);
            }
            return string.Join(T(t, "、"), names);
        }

        static string BondName(Func<string, Dictionary<string, object>> bond, string id)
        {
            string name = Get(bond?.Invoke(id), "name") as string;
            return !string.IsNullOrEmpty(name) ? name : id;
        }

        /// <summary>
        /// 已交选择 → 「标签 / 值 / 说明」三段（右侧摘要、确认弹窗、队友详情共用）。
        /// `storyVisible` 为假时不画故事集那一行。
        /// </summary>
        public static List<object> SummaryRows(object c, Func<string, Dictionary<string, object>> bond,
            Func<string, Dictionary<string, object>> enemy, bool storyVisible, Func<object, object, string> t = null)
        {
            var o = NormalizeChoice(c);
            string Names(List<object> ids) => string.Join(T(t, "、"), ids.Select(x => BondName(bond, x as string)));
            string assistId = Get(o, "assist") as string;
            string loadId = Get(o, "load") as string;
            string banId = Get(o, "ban") as string;
            var assist = OptOf(ASSIST_OPTS, assistId);
            var load = OptOf(LOAD_OPTS, loadId);
            string activeLoads = string.Join(T(t, "、"), ActiveLoadOpts(loadId)
                .Select(x => T(t, ((Dictionary<string, object>)x)["name"])));
            var trials = new List<string>();
            var bosses = Get(o, "bosses") as Dictionary<string, object>;
            foreach (var round in ReconModes.RECON_TRIAL_ROUNDS)
            {
                object picked = Get(bosses, round.ToString(System.Globalization.CultureInfo.InvariantCulture));
                if (picked is string pid && pid.Length > 0
                    && ReconModes.RECON_TRIAL_BOSSES.TryGetValue(round, out var list))
                    trials.Add(ChoiceNames(list, pid, enemy, t));
            }

            var rows = new List<object>
            {
                Row(T(t, "主盟约"), (Get(o, "major") as List<object>).Count > 0
                    ? Names((List<object>)Get(o, "major")) : T(t, "未选择")),
                Row(T(t, "副盟约"), (Get(o, "minor") as List<object>).Count > 0
                    ? Names((List<object>)Get(o, "minor")) : T(t, "未选择")),
            };
            if (storyVisible)
                rows.Add(Row(T(t, "故事集盟约"), Get(o, "story") is string story ? BondName(bond, story) : T(t, "未选择")));
            rows.Add(Row(T(t, "试炼首领"), trials.Count > 0 ? string.Join(T(t, "、"), trials) : T(t, "默认随机")));
            rows.Add(RowAlways(T(t, "重构协助"), assist != null ? T(t, assist["name"]) : T(t, "未选择"),
                assist != null ? T(t, assist["desc"]) : null));
            rows.Add(RowAlways(T(t, "熔芯负载"),
                load != null ? T(t, "排除 {name}", new Dictionary<string, object>(StringComparer.Ordinal)
                    { ["name"] = T(t, load["name"]) }) : T(t, "未选择"),
                load != null ? T(t, "生效：{names}", new Dictionary<string, object>(StringComparer.Ordinal)
                    { ["names"] = activeLoads }) : null));
            rows.Add(RowAlways(T(t, "自主禁用"), banId != null ? BondName(bond, banId) : T(t, "无"),
                banId != null ? T(t, "本局这个盟约只从你自己的卡牌池中排除，队友不受影响。") : null));
            return rows;
        }

        static Dictionary<string, object> Row(string k, string v)
            => new Dictionary<string, object>(StringComparer.Ordinal) { ["k"] = k, ["v"] = v };

        static Dictionary<string, object> RowAlways(string k, string v, string desc)
            => new Dictionary<string, object>(StringComparer.Ordinal) { ["k"] = k, ["v"] = v, ["desc"] = desc };

        /// <summary>队友行的一行速览：`协助 数据重构 · 负载 排除装备负载 · 禁用 炎`（没选的写「不指定」）。</summary>
        public static string BriefOf(object c, Func<string, Dictionary<string, object>> bond,
            Func<object, object, string> t = null)
        {
            var o = NormalizeChoice(c);
            string assistId = Get(o, "assist") as string;
            string loadId = Get(o, "load") as string;
            string banId = Get(o, "ban") as string;
            var assistOpt = OptOf(ASSIST_OPTS, assistId);
            string assistName = T(t, assistOpt != null ? assistOpt["name"] : "不指定");
            var loadOpt = OptOf(LOAD_OPTS, loadId);
            string loadName = loadOpt != null
                ? T(t, "排除 {name}", new Dictionary<string, object>(StringComparer.Ordinal)
                    { ["name"] = T(t, loadOpt["name"]) })
                : T(t, "不指定");
            string head = T(t, "协助") + " " + assistName + " · " + T(t, "负载") + " " + loadName;
            return banId != null ? head + " · " + T(t, "禁用") + " " + BondName(bond, banId) : head;
        }
    }
}
