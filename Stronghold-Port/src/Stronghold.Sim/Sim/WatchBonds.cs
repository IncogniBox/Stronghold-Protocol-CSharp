// Stronghold.Sim / WatchBonds.cs
//
// 逐行移植自 public/js/ui/watchBonds.js：盟约条跟随谁、实时层数叠加、追随者棋盘与弹窗数据。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class WatchBonds
    {
        static object Get(object o, string k) => KitShared.Get(o, k);
        static bool IsObj(object v) => GameLogicShared.IsObj(v);
        static bool Truthy(object v) => Json.Truthy(v);

        static List<Dictionary<string, object>> PlayersOf(Dictionary<string, object> pub)
            => (Get(pub, "players") as List<object> ?? new List<object>())
                .Where(IsObj).Select(x => (Dictionary<string, object>)x).ToList();

        static List<Dictionary<string, object>> FieldsOf(Dictionary<string, object> pub)
            => (Get(pub, "fields") as List<object> ?? new List<object>())
                .Where(IsObj).Select(x => (Dictionary<string, object>)x).ToList();

        static double ToNum(object v)
        {
            if (v is double d) return d;
            if (v is int i) return i;
            if (v is bool b) return b ? 1 : 0;
            if (v == null) return 0;
            if (v is string s && double.TryParse(s.Trim(), System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var r)) return r;
            return double.NaN;
        }

        /// <summary>屏幕上那个战场（null = 自己的准备期棋盘）。</summary>
        public static string ScreenFieldId(bool combat = false, bool settle = false, bool watchingOther = false,
            string watching = null, string battleFieldId = null, string home = null)
        {
            if (watchingOther && !string.IsNullOrEmpty(watching)) return watching;
            if (!combat && !settle) return null;
            if (!string.IsNullOrEmpty(battleFieldId)) return battleFieldId;
            return !string.IsNullOrEmpty(home) ? home : null;
        }

        /// <summary>盟约条显示谁的盟约。</summary>
        public static string BondOwnerId(Dictionary<string, object> pub, object myId, string fieldId = null,
            Dictionary<string, object> field = null, string layer = "ALL", bool halves = false, string watched = null)
        {
            var known = new HashSet<string>(PlayersOf(pub).Select(p => Get(p, "playerId")).OfType<string>(), StringComparer.Ordinal);
            bool Ok(string pid) => !string.IsNullOrEmpty(pid) && known.Contains(pid);
            if (string.IsNullOrEmpty(fieldId)) return myId as string;
            if (fieldId.StartsWith("n:", StringComparison.Ordinal))
            {
                var pid = fieldId.Substring(2);
                return Ok(pid) ? pid : myId as string;
            }
            var meta = IsObj(field) && Equals(Get(field, "fieldId"), fieldId) ? field : null;
            var sides = meta != null ? Observe.SidesOf(meta) : new Dictionary<string, string>();
            if (halves && meta != null && (layer == "L" || layer == "R"))
            {
                foreach (var kv in sides)
                    if (kv.Value == layer && Ok(kv.Key)) return kv.Key;
            }
            var listed = FieldsOf(pub).FirstOrDefault(f => Equals(Get(f, "fieldId"), fieldId));
            var members = Get(listed, "players") is List<object> lp ? lp
                : Get(meta, "players") is List<object> mp ? mp : new List<object>();
            if (members.Any(x => Equals(x, myId))) return myId as string;
            if (Ok(watched) && members.Any(x => Equals(x, watched))) return watched;
            var first = members.FirstOrDefault(x => x is string s && Ok(s));
            return first as string ?? myId as string;
        }

        /// <summary>正在看屏幕上的这个战场时，前往查看选中的那个玩家。</summary>
        public static string WatchedPlayer(Dictionary<string, object> who, string watching)
        {
            if (!IsObj(who) || !(Get(who, "playerId") is string pid) || pid.Length == 0) return null;
            return !string.IsNullOrEmpty(watching) && Equals(Get(who, "fieldId"), watching) ? pid : null;
        }

        /// <summary>把玩家放在双半场战场的哪一半（‹ › 层），或 null。</summary>
        public static string PlayerLayer(Dictionary<string, object> field, Dictionary<string, object> pub, object myId,
            string playerId)
        {
            if (!IsObj(field) || string.IsNullOrEmpty(playerId)) return null;
            if (Observe.CameraLayers(field, pub, myId).Count == 0) return null;
            var sides = Observe.SidesOf(field);
            return sides.TryGetValue(playerId, out var side) && (side == "L" || side == "R") ? side : null;
        }

        /// <summary>某玩家的盟约列表（自己的 m.private / 队友的 m.public players[].bonds）。</summary>
        public static List<object> OwnerBonds(Dictionary<string, object> pub, Dictionary<string, object> priv,
            object myId, object ownerId)
        {
            Dictionary<string, object> Row(object pid) => PlayersOf(pub).FirstOrDefault(p => Equals(Get(p, "playerId"), pid));
            if (Equals(ownerId, myId))
            {
                if (Get(priv, "bonds") is List<object> pb) return pb;
                var own = Get(Row(myId), "bonds");
                return own as List<object> ?? new List<object>();
            }
            var list = Get(Row(ownerId), "bonds");
            return list as List<object> ?? new List<object>();
        }

        /// <summary>把屏幕那场战斗的实时层数铺到盟约列表上。</summary>
        public static List<object> WithLiveLayers(List<object> bonds, Dictionary<string, object> live, string modeId = null)
        {
            var list = bonds ?? new List<object>();
            if (!IsObj(live)) return list;
            double cap0 = Constants.BOND_LAYER_CAP;
            double cap = cap0 > 0 ? cap0 : double.PositiveInfinity;
            var ids = live.Where(kv => kv.Value is double d && !double.IsNaN(d) && !double.IsInfinity(d) && d > 0)
                .Select(kv => kv.Key).ToList();
            if (ids.Count == 0) return list;
            bool changed = false;
            var outp = new List<object>();
            foreach (var bRaw in list)
            {
                var b = bRaw as Dictionary<string, object>;
                object nRaw = b != null && Get(b, "bondId") is string ? Get(live, Get(b, "bondId") as string) : null;
                if (!(nRaw is double n) || double.IsNaN(n) || double.IsInfinity(n))
                {
                    outp.Add(bRaw);
                    continue;
                }
                var v = Math.Min(cap, n);
                if (!(v > (ToNum(Get(b, "layers")) is double ld && !double.IsNaN(ld) ? ld : 0)))
                {
                    outp.Add(bRaw);
                    continue;
                }
                changed = true;
                var copy = new Dictionary<string, object>(b, StringComparer.Ordinal) { ["layers"] = v };
                outp.Add(copy);
            }
            foreach (var id in ids)
            {
                if (outp.Any(b => IsObj(b) && Equals(Get(b, "bondId"), id))) continue;
                changed = true;
                outp.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["bondId"] = id, ["count"] = 0.0, ["active"] = false, ["tier"] = 0.0,
                    ["layers"] = Math.Min(cap, (double)live[id]),
                });
            }
            return changed ? outp : list;
        }

        /// <summary>队友棋盘（m.private 形状：board/hand/temp）。</summary>
        public static Dictionary<string, object> OwnerBoard(Dictionary<string, object> field, object ownerId, List<object> extra = null)
        {
            var fromField = IsObj(field) && Get(field, "units") is List<object> fu ? fu : null;
            var fromBattle = extra;
            if (fromField == null && fromBattle == null) return null;
            var outp = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["board"] = new List<object>(), ["hand"] = new List<object>(), ["temp"] = new List<object>(),
            };
            var all = new List<object>();
            if (fromField != null) all.AddRange(fromField);
            if (fromBattle != null) all.AddRange(fromBattle);
            foreach (var uRaw in all)
            {
                var u = uRaw as Dictionary<string, object>;
                if (u == null || !Equals(Get(u, "ownerId"), ownerId) || !Equals(Get(u, "kind"), "op")) continue;
                if (!(Get(u, "defId") is string defId)) continue;
                var p = new Dictionary<string, object>(StringComparer.Ordinal) { ["kind"] = "chess", ["id"] = defId };
                if (Get(u, "items") is List<object> items && items.Count > 0)
                    p["items"] = items.Where(x => x is string).ToList();
                if (Get(u, "diy") is Dictionary<string, object> diy && Get(diy, "charId") is string)
                    p["diy"] = diy;
                if (Get(u, "standInFor") is string sif && sif.Length > 0) p["standInFor"] = sif;
                var area = Get(u, "area") as string;
                var bucket = area == "hand" ? "hand" : area == "temp" ? "temp" : "board";
                ((List<object>)outp[bucket]).Add(p);
            }
            return outp;
        }

        /// <summary>盟约条需要的全部：谁、名字（自己为 null）、铺好实时层数的列表。</summary>
        public static Dictionary<string, object> StripView(Dictionary<string, object> pub, Dictionary<string, object> priv,
            object myId, string fieldId = null, Dictionary<string, object> field = null, string layer = "ALL",
            bool halves = false, string watched = null, Dictionary<string, object> live = null)
        {
            var ownerId = BondOwnerId(pub, myId, fieldId, field, layer, halves, watched);
            bool self = Equals(ownerId, myId);
            var liveForOwner = IsObj(live) ? Get(live, ownerId as string) as Dictionary<string, object> : null;
            var bonds = WithLiveLayers(OwnerBonds(pub, priv, myId, ownerId), liveForOwner,
                Get(pub, "modeId") as string);
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["ownerId"] = ownerId, ["self"] = self,
                ["name"] = self ? null : Observe.NameOf(pub, ownerId), ["bonds"] = bonds,
            };
        }

        /// <summary>游戏屏幕状态的盟约条（另带 fieldId）。</summary>
        public static Dictionary<string, object> ScreenStrip(Dictionary<string, object> pub, Dictionary<string, object> priv,
            object myId, bool combat = false, bool settle = false, bool watchingOther = false, string watching = null,
            string home = null, string battleFieldId = null, Dictionary<string, object> field = null,
            List<object> layers = null, string layer = "ALL", Dictionary<string, object> who = null,
            Dictionary<string, object> bondLayers = null)
        {
            var fieldId = ScreenFieldId(combat, settle, watchingOther, watching, battleFieldId, home);
            bool halves = layers != null && layers.Count > 0 && IsObj(field) && Equals(Get(field, "fieldId"), fieldId);
            var live = (combat || settle) && IsObj(bondLayers) ? bondLayers : null;
            var watched = watchingOther ? WatchedPlayer(who, watching) : null;
            var strip = StripView(pub, priv, myId, fieldId, field, layer, halves, watched, live);
            var outp = new Dictionary<string, object>(StringComparer.Ordinal) { ["fieldId"] = fieldId };
            foreach (var kv in strip) outp[kv.Key] = kv.Value;
            return outp;
        }

        /// <summary>任意玩家铺好实时层数的盟约列表（详情卡芯片）。</summary>
        public static List<object> PlayerBonds(Dictionary<string, object> pub, Dictionary<string, object> priv,
            object myId, object ownerId, Dictionary<string, object> live = null)
            => WithLiveLayers(OwnerBonds(pub, priv, myId, ownerId),
                IsObj(live) ? Get(live, ownerId as string) as Dictionary<string, object> : null, Get(pub, "modeId") as string);

        /// <summary>详情卡的盟约芯片显示谁的。</summary>
        public static string DetailBondOwner(Dictionary<string, object> target, Dictionary<string, object> pub, object myId,
            string stripOwnerId = null)
        {
            bool Known(object pid) => pid is string s && s.Length > 0
                && PlayersOf(pub).Any(p => Equals(Get(p, "playerId"), pid));
            if (IsObj(target))
            {
                if (Equals(Get(target, "kind"), "unit") && Known(Get(Get(target, "unit") as Dictionary<string, object>, "ownerId")))
                    return (string)Get(Get(target, "unit") as Dictionary<string, object>, "ownerId");
                if (Equals(Get(target, "kind"), "piece")) return myId as string;
                if (Equals(Get(target, "kind"), "chess") && Known(Get(target, "owner"))) return (string)Get(target, "owner");
            }
            return !string.IsNullOrEmpty(stripOwnerId) ? stripOwnerId : myId as string;
        }

        /// <summary>开 / 关盟约弹窗。</summary>
        public static Dictionary<string, object> ToggleBond(Dictionary<string, object> open, string id, object ownerId, string from)
        {
            if (IsObj(open) && Equals(Get(open, "id"), id) && Equals(Get(open, "ownerId"), ownerId)) return null;
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["id"] = id, ["ownerId"] = ownerId, ["from"] = from,
            };
        }

        /// <summary>盟约弹窗的数据（打开时指定的那个玩家）。</summary>
        public static Dictionary<string, object> PopupView(Dictionary<string, object> open, Dictionary<string, object> pub,
            Dictionary<string, object> priv, object myId, Dictionary<string, object> field = null,
            List<object> units = null, Dictionary<string, object> live = null)
        {
            if (!IsObj(open) || !(Get(open, "id") is string id) || id.Length == 0) return null;
            var ownerId = Get(open, "ownerId") is string oid && oid.Length > 0 ? oid : myId as string;
            bool self = Equals(ownerId, myId);
            var entry = PlayerBonds(pub, priv, myId, ownerId, live)
                .FirstOrDefault(b => IsObj(b) && Equals(Get(b, "bondId"), id));
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["bondId"] = id, ["ownerId"] = ownerId, ["self"] = self,
                ["name"] = self ? null : Observe.NameOf(pub, ownerId),
                ["entry"] = entry,
                ["priv"] = self ? priv : OwnerBoard(field, ownerId, units),
            };
        }
    }
}

