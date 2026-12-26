// Stronghold.Sim / Watch.cs
//
// 逐行移植自 public/js/ui/gameLogic/watch.js：战场 id、‹ › 观战切换、队友行点击、表情气泡。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class Watch
    {
        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static bool IsObj(object v) => v is Dictionary<string, object> || v is List<object>;

        static bool Truthy(object v)
        {
            if (v == null) return false;
            if (v is bool b) return b;
            if (v is double d) return d != 0 && !double.IsNaN(d);
            if (v is string s) return s.Length > 0;
            return true;
        }

        static string JsStr(object v)
        {
            if (v is string s) return s;
            if (v is double d) return GameLogicShared.JsNum(d);
            if (v is bool b) return b ? "true" : "false";
            if (v == null) return "null"; // JS 模板串：null 变 "null"
            return v.ToString();
        }

        static string NameOf(Dictionary<string, object> p)
        {
            var n = Get(p, "name");
            if (n is string s && s.Length > 0) return s;
            if (n is double d) return GameLogicShared.JsNum(d);
            return "博士";
        }

        /// <summary>自己的普通战场 id。</summary>
        public static string OwnFieldId(object playerId) => "n:" + JsStr(playerId);

        /// <summary>玩家现在所在的战场（自己的普通战场，或列出他的联防 / boss 战场）。</summary>
        public static string HomeFieldId(Dictionary<string, object> pub, object playerId)
        {
            var fields = Get(pub, "fields") as List<object> ?? new List<object>();
            foreach (var fRaw in fields)
            {
                if (!(fRaw is Dictionary<string, object> f)) continue;
                if (Equals(Get(f, "kind"), "normal")) continue;
                if (!(Get(f, "players") is List<object> ps) || !ps.Any(x => Equals(x, playerId))) continue;
                if (Equals(Get(f, "live"), false)) continue;
                return Get(f, "fieldId") as string;
            }
            foreach (var p in GameLogicShared.SortedPlayers(pub))
                if (Equals(Get(p, "playerId"), playerId) && Get(p, "fieldId") is string fid && fid.Length > 0)
                    return fid;
            return OwnFieldId(playerId);
        }

        /// <summary>下一个 / 上一个可观战战场。</summary>
        public static string CycleField(List<object> fields, string current, double dir = 1)
        {
            var list = (fields ?? new List<object>())
                .Where(f => f is Dictionary<string, object> d && Get(d, "fieldId") is string && !Equals(Get(d, "live"), false))
                .Select(f => (Dictionary<string, object>)f)
                .ToList();
            if (list.Count == 0) return null;
            int i = list.FindIndex(f => Equals(Get(f, "fieldId"), current));
            if (i < 0) return (string)Get(list[0], "fieldId");
            int n = list.Count;
            int idx = (int)(((i + dir) % n + n) % n);
            return (string)Get(list[idx], "fieldId");
        }

        /// <summary>点队友行要看的战场，或不能看的原因。</summary>
        public static Dictionary<string, object> WatchTarget(Dictionary<string, object> p, Dictionary<string, object> pub,
            object myId)
        {
            if (!IsObj(p)) return new Dictionary<string, object>(StringComparer.Ordinal) { ["reason"] = "无效的目标" };
            if (Equals(Get(p, "alive"), false))
                return new Dictionary<string, object>(StringComparer.Ordinal) { ["reason"] = "该队友已被淘汰，无法查看其阵地" };
            bool combat = Phases.IsCombatPhase(Get(pub, "phase") as string);
            string fieldId = (combat && Get(p, "fieldId") is string pf && pf.Length > 0 ? pf : OwnFieldId(Get(p, "playerId")));
            return new Dictionary<string, object>(StringComparer.Ordinal) { ["fieldId"] = fieldId };
        }

        /// <summary>‹ › 切换器标签。</summary>
        public static string SwitcherLabel(Dictionary<string, object> pub, string watching, object myId, bool spectating = false)
        {
            var fields = (Get(pub, "fields") as List<object> ?? new List<object>())
                .Where(x => x is Dictionary<string, object>).Select(x => (Dictionary<string, object>)x).ToList();
            var cur = fields.FirstOrDefault(f => Equals(Get(f, "fieldId"), watching));
            if (cur != null) return FieldLabel(cur, pub, myId);
            if (watching != null && watching.StartsWith("n:", StringComparison.Ordinal) && watching != OwnFieldId(myId))
            {
                var target = watching.Substring(2);
                var p = GameLogicShared.SortedPlayers(pub).FirstOrDefault(x => Equals(Get(x, "playerId"), target));
                if (p != null && Truthy(Get(p, "name"))) return JsStr(Get(p, "name"));
                return "队友";
            }
            return spectating ? "观战" : "自己";
        }

        /// <summary>战场的可读名字。</summary>
        public static string FieldLabel(Dictionary<string, object> field, Dictionary<string, object> pub, object myId)
        {
            if (!IsObj(field)) return "—";
            var names = new Dictionary<object, string>();
            foreach (var p in GameLogicShared.SortedPlayers(pub))
            {
                var pid = Get(p, "playerId");
                if (pid == null) continue;
                names[pid] = NameOf(p);
            }
            var ps = Get(field, "players") as List<object> ?? new List<object>();
            if (Equals(Get(field, "kind"), "unite"))
                return ps.Any(x => Equals(x, myId)) ? "联防（自己）" : "联防阵地";
            if (Equals(Get(field, "kind"), "boss") || Equals(Get(field, "kind"), "hidden"))
            {
                if (ps.Any(x => Equals(x, myId))) return ps.Count > 1 ? "全景" : "自己";
                var joined = string.Join(" · ", ps.Select(id => names.TryGetValue(id, out var nm) ? nm : "博士"));
                return joined.Length > 0 ? joined : "领袖战场";
            }
            if (ps.Any(x => Equals(x, myId)) || Equals(Get(field, "fieldId"), OwnFieldId(myId))) return "自己";
            object id = ps.Count > 0 ? ps[0]
                : System.Text.RegularExpressions.Regex.Replace((Get(field, "fieldId") is string fs ? fs : ""), "^n:", "");
            if (id != null && names.TryGetValue(id, out var own)) return own;
            return "队友";
        }

        /// <summary>活跃的表情气泡（playerId → { id, seq, at }，保持首次插入顺序）。</summary>
        public static List<KeyValuePair<object, Dictionary<string, object>>> ActiveBubbles(List<object> emotes,
            double now, double ttl = 3000)
        {
            var outMap = new Dictionary<object, Dictionary<string, object>>();
            var order = new List<object>();
            foreach (var eRaw in emotes ?? new List<object>())
            {
                if (!(eRaw is Dictionary<string, object> e)) continue;
                if (!(e.TryGetValue("at", out var at) && at is double atD && now - atD < ttl)) continue;
                if (atD > now + 1000) continue;
                var pid = Get(e, "playerId");
                if (pid == null) continue;
                if (!outMap.TryGetValue(pid, out var cur)
                    || (cur.TryGetValue("seq", out var cs) && Get(e, "seq") is double es && cs is double csv && csv < es))
                {
                    if (!outMap.ContainsKey(pid)) order.Add(pid);
                    outMap[pid] = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["id"] = Get(e, "id"), ["seq"] = Get(e, "seq"), ["at"] = Get(e, "at"),
                    };
                }
            }
            return order.Select(k => new KeyValuePair<object, Dictionary<string, object>>(k, outMap[k])).ToList();
        }
    }
}
