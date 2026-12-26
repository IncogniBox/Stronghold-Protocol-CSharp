// Stronghold.Sim / Observe.cs
//
// 逐行移植自 public/js/battle/observe.js：观战规则、‹ › 视角层与标签（纯逻辑部分）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class Observe
    {
        static readonly HashSet<string> COMBAT = new HashSet<string>(StringComparer.Ordinal)
        {
            Phase.COMBAT, Phase.UNITE, Phase.FINAL_ASSAULT, Phase.HIDDEN_CORE,
        };

        static object Get(object o, string k) => KitShared.Get(o, k);
        static bool IsObj(object v) => GameLogicShared.IsObj(v);

        static bool Truthy(object v) => Json.Truthy(v);

        static List<Dictionary<string, object>> Players(Dictionary<string, object> pub)
            => (Get(pub, "players") as List<object> ?? new List<object>())
                .Where(x => IsObj(x)).Select(x => (Dictionary<string, object>)x).ToList();

        static List<Dictionary<string, object>> Fields(Dictionary<string, object> pub)
            => (Get(pub, "fields") as List<object> ?? new List<object>())
                .Where(x => IsObj(x)).Select(x => (Dictionary<string, object>)x).ToList();

        /// <summary>服务器是否跑客户端战斗（m.public.combatMode）。</summary>
        public static bool IsClientCombat(Dictionary<string, object> pub)
            => pub != null && Equals(Get(pub, "combatMode"), "client");

        /// <summary>列出某个玩家的战场，或 null。</summary>
        public static Dictionary<string, object> FieldOf(Dictionary<string, object> pub, object playerId)
            => Fields(pub).FirstOrDefault(f =>
                Get(f, "players") is List<object> ps && ps.Any(x => Equals(x, playerId)));

        /// <summary>玩家显示名（未知时「队友」）。</summary>
        public static string NameOf(Dictionary<string, object> pub, object playerId)
        {
            var p = Players(pub).FirstOrDefault(x => Equals(Get(x, "playerId"), playerId));
            var n = Get(p, "name");
            if (Truthy(n)) return n as string ?? Str(n);
            return "队友";
        }

        static string Str(object v)
        {
            if (v is string s) return s;
            if (v is double d) return GameLogicShared.JsNum(d);
            return v == null ? "null" : v.ToString();
        }

        /// <summary>点队友行：{ back } / { fieldId } / { reason }。</summary>
        public static Dictionary<string, object> ObserveTarget(Dictionary<string, object> p, Dictionary<string, object> pub,
            object myId, bool observing = false, bool ownDone = false, bool liveWatch = true)
        {
            if (!IsObj(p)) return R("reason", "无效的目标");
            if (Equals(Get(p, "playerId"), myId))
                return observing ? R("back", true) : R("reason", null);
            if (Equals(Get(p, "alive"), false) || Equals(Get(p, "status"), "left"))
                return R("reason", "该队友已被淘汰，无法查看");
            var phase = Get(pub, "phase") as string;
            var me = Players(pub).FirstOrDefault(x => Equals(Get(x, "playerId"), myId));
            bool meAlive = me != null ? !Equals(Get(me, "alive"), false) : true;
            if (phase == null || !COMBAT.Contains(phase))
                return R("fieldId", "n:" + Str(Get(p, "playerId")));
            var target = FieldOf(pub, Get(p, "playerId"));
            if (target == null) return R("reason", "该队友当前没有战场");
            var own = FieldOf(pub, myId);
            if (!meAlive || own == null) return R("fieldId", Get(target, "fieldId"));
            if (Equals(Get(own, "fieldId"), Get(target, "fieldId")))
                return R("reason", "队友与你在同一战场，使用 ‹ › 切换视角");
            if (!liveWatch && !Equals(Get(own, "live"), false) && !ownDone)
                return R("reason", "作战结束后可前往查看；作战中查看需在设置中打开「作战中查看队友」");
            return R("fieldId", Get(target, "fieldId"));
        }

        static Dictionary<string, object> R(string k, object v)
            => new Dictionary<string, object>(StringComparer.Ordinal) { [k] = v };

        /// <summary>刷新 / 重连后是否接管「正在看的那场队友战斗」。</summary>
        public static Dictionary<string, object> ResumedWatch(Dictionary<string, object> b,
            Dictionary<string, object> pub = null, object myId = null, bool alive = true, string watching = null, string seen = null)
        {
            var keep = new Dictionary<string, object>(StringComparer.Ordinal) { ["seen"] = seen, ["fieldId"] = null };
            if (pub == null || b == null) return keep;
            var battleId = Get(b, "battleId") as string;
            if (battleId == null || battleId.Length == 0 || battleId == seen) return keep;
            bool loading = Truthy(Get(b, "loading"));
            if (loading && watching == null) return keep;
            var done = new Dictionary<string, object>(StringComparer.Ordinal) { ["seen"] = battleId, ["fieldId"] = null };
            if (loading || watching != null || !alive || !IsClientCombat(pub)) return done;
            var phase = Get(pub, "phase") as string;
            string kind = phase == Phase.COMBAT ? "normal" : phase == Phase.FINAL_ASSAULT ? "boss"
                : phase == Phase.HIDDEN_CORE ? "hidden" : null;
            if (kind == null || !Truthy(Get(b, "watch")) || !Equals(Get(b, "kind"), kind)) return done;
            var fid = Get(b, "fieldId") as string;
            if (fid == null || fid.Length == 0) return done;
            var f = Fields(pub).FirstOrDefault(x => Equals(Get(x, "fieldId"), fid));
            if (f == null || !Equals(Get(f, "kind"), kind) || !(Get(f, "players") is List<object> fps)
                || fps.Any(x => Equals(x, myId))) return done;
            return new Dictionary<string, object>(StringComparer.Ordinal) { ["seen"] = battleId, ["fieldId"] = fid };
        }

        /// <summary>服务器推给旁观者的准备期棋盘是否该接管为观战棋盘。</summary>
        public static string FollowedScout(Dictionary<string, object> field = null, string watching = null,
            bool alive = true, bool spectator = false, object myId = null)
        {
            if (watching != null || (alive && !spectator) || field == null || !Truthy(Get(field, "prep"))) return null;
            var fid = Get(field, "fieldId") as string;
            if (fid == null || !fid.StartsWith("n:", StringComparison.Ordinal) || fid == "n:" + Str(myId)) return null;
            return fid;
        }

        /// <summary>队友进度（等待胶囊）。</summary>
        public static List<object> TeammateProgress(Dictionary<string, object> pub, object myId)
        {
            var outp = new List<object>();
            foreach (var f in Fields(pub))
            {
                if (!Equals(Get(f, "kind"), "normal") || !(Get(f, "players") is List<object> ps)) continue;
                var pid = ps.Count > 0 ? ps[0] : null;
                if (Equals(pid, myId)) continue;
                var p = Players(pub).FirstOrDefault(x => Equals(Get(x, "playerId"), pid));
                var pr = Get(f, "progress") as Dictionary<string, object>;
                var killed = FiniteOrNull(Get(pr, "killed"));
                outp.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["playerId"] = pid,
                    ["name"] = Truthy(Get(p, "name")) ? Get(p, "name") : "队友",
                    ["isBot"] = Truthy(Get(p, "isBot")),
                    ["killed"] = killed,
                    ["resolved"] = FiniteOrNull(Get(pr, "resolved")) ?? killed,
                    ["total"] = FiniteOrNull(Get(pr, "total")),
                    ["done"] = Equals(Get(f, "live"), false) || Truthy(Get(pr, "done")),
                });
            }
            return outp;
        }

        static object FiniteOrNull(object v) => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) ? (object)d : null;

        /// <summary>本地战场 meta 里每个玩家的侧别（sides 优先，否则按座位）。</summary>
        public static Dictionary<string, string> SidesOf(Dictionary<string, object> field)
        {
            var outp = new Dictionary<string, string>(StringComparer.Ordinal);
            if (Get(field, "sides") is Dictionary<string, object> sides)
            {
                foreach (var kv in sides) outp[kv.Key] = kv.Value as string;
                return outp;
            }
            var ps = Get(field, "players") as List<object> ?? new List<object>();
            for (int i = 0; i < ps.Count; i++)
                if (ps[i] is string pid) outp[pid] = i == 1 ? "R" : "L";
            return outp;
        }

        /// <summary>联防 / boss 战场的 ‹ › 相机层（0.4：不再有镜像双带普通场的特例，也不再读布局）。</summary>
        public static List<object> CameraLayers(Dictionary<string, object> field, Dictionary<string, object> pub,
            object myId)
        {
            if (!IsObj(field)) return new List<object>();
            var kind = Get(field, "kind") as string;
            if (kind != "unite" && kind != "boss" && kind != "hidden") return new List<object>();
            var sides = SidesOf(field);
            string At(string side)
            {
                foreach (var kv in sides) if (kv.Value == side) return kv.Key;
                return null;
            }
            string Label(string pid) => pid == null ? "无人在家"
                : Equals(pid, myId) ? "你自己" : NameOf(pub, pid);
            var left = At("L");
            var right = At("R");
            if ((kind == "boss" || kind == "hidden") && (left == null || right == null))
                return new List<object>();
            return new List<object>
            {
                new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["key"] = "L", ["label"] = Label(left), ["self"] = Equals(left, myId),
                    ["watch"] = left != null && !Equals(left, myId),
                },
                new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["key"] = "ALL", ["label"] = "全景", ["self"] = false, ["watch"] = false,
                },
                new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["key"] = "R", ["label"] = Label(right), ["self"] = Equals(right, myId),
                    ["watch"] = right != null && !Equals(right, myId),
                },
            };
        }

        /// <summary>某层的相机参数（view.setCamera）。</summary>
        public static Dictionary<string, object> LayerCamera(Dictionary<string, object> field, string layer, string mySide = "L")
        {
            var rect = Get(field, "rect");
            if (layer == "L" || layer == "R")
                return new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["rect"] = rect, ["side"] = layer, ["half"] = true,
                };
            return new Dictionary<string, object>(StringComparer.Ordinal) { ["rect"] = rect, ["side"] = mySide };
        }

        /// <summary>单助手的联防场里唯一被占的半场。</summary>
        public static string LoneHalf(Dictionary<string, object> field)
        {
            if (!Equals(Get(field, "kind"), "unite")) return null;
            var occupied = new[] { "L", "R" }.Where(side => SidesOf(field).Values.Contains(side)).ToList();
            return occupied.Count == 1 ? occupied[0] : null;
        }

        /// <summary>观战镜像的效果列（效果 id 经 bands / effects 解析）。</summary>
        public static List<object> SpectateEffects(Dictionary<string, object> spec, List<object> members,
            Func<List<object>> listBands = null, Func<string, Dictionary<string, object>> lookupEffect = null)
        {
            if (members == null || members.Count != 1 || spec == null) return null;
            var players = Get(spec, "players") as List<object>;
            var p = (players ?? new List<object>()).FirstOrDefault(x => IsObj(x)
                && Equals(Get(x, "playerId"), members[0])) as Dictionary<string, object>;
            if (p == null || !(Get(p, "playerEffects") is List<object> effects)) return null;
            var outp = new List<object>();
            foreach (var peRaw in effects)
            {
                var pe = peRaw as Dictionary<string, object>;
                if (pe == null || !(Get(pe, "id") is string id) || id.Length == 0) continue;
                var counter = Get(pe, "counter") != null
                    ? new Dictionary<string, object>(StringComparer.Ordinal) { ["counter"] = Get(pe, "counter") }
                    : new Dictionary<string, object>(StringComparer.Ordinal);
                if (Equals(Get(pe, "source"), "band"))
                {
                    var band = (listBands?.Invoke() ?? new List<object>())
                        .Where(IsObj).Select(x => (Dictionary<string, object>)x)
                        .FirstOrDefault(b => Equals(Get(b, "effectId"), id));
                    if (band != null)
                    {
                        var entry = new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["id"] = id,
                            ["name"] = Truthy(Get(band, "effectName")) ? Get(band, "effectName") : Get(band, "name"),
                            ["desc"] = Truthy(Get(band, "desc")) ? Get(band, "desc") : "",
                            ["iconKind"] = "band",
                            ["iconId"] = Truthy(Get(band, "iconId")) ? Get(band, "iconId") : Get(band, "bandId"),
                        };
                        foreach (var kv in counter) entry[kv.Key] = kv.Value;
                        outp.Add(entry);
                        continue;
                    }
                }
                var rec = lookupEffect?.Invoke(id);
                var item = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["id"] = id,
                    ["name"] = Truthy(Get(rec, "name")) ? Get(rec, "name") : id,
                    ["desc"] = Truthy(Get(rec, "desc")) ? Get(rec, "desc")
                        : Truthy(Get(rec, "descRaw")) ? Get(rec, "descRaw") : "",
                    ["iconKind"] = Truthy(Get(pe, "source")) ? Get(pe, "source") : "choice",
                    ["iconId"] = id,
                };
                foreach (var kv in counter) item[kv.Key] = kv.Value;
                outp.Add(item);
            }
            return outp;
        }
    }
}


