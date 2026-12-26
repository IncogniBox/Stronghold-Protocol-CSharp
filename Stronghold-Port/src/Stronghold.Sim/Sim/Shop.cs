// Stronghold.Sim / Shop.cs
//
// 逐行移植自 public/js/ui/gameLogic/shop.js 的纯逻辑：价格色调、合成进度 / 合成落点、手牌满、
// 本次购买是否立即合成、免费选择头、商店动作不可用原因、准备时的余钱确认、准备就绪折叠商店。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class Shop
    {
        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static object Get(object o, string k)
            => o is Dictionary<string, object> d ? Get(d, k) : null;

        static bool IsObj(object v) => v is Dictionary<string, object> || v is List<object>;

        static bool Truthy(object v)
        {
            if (v == null) return false;
            if (v is bool b) return b;
            if (v is double d) return d != 0 && !double.IsNaN(d);
            if (v is string s) return s.Length > 0;
            return true;
        }

        static bool IsInt(object v)
            => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && Math.Floor(d) == d;

        static bool IsFinite(double d) => !double.IsNaN(d) && !double.IsInfinity(d);

        /// <summary>JS 的数字转数：`Number(d[k])`（缺键 = undefined → NaN；显式 null → 0）。</summary>
        static double NumProp(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? Num(v) : double.NaN;

        /// <summary>JS 的 `Number(x) || 0`。</summary>
        static double Falsy0(double x) => x == 0 || double.IsNaN(x) ? 0 : x;

        /// <summary>JS 的 Number()。</summary>
        static double Num(object v)
        {
            switch (v)
            {
                case null: return 0;
                case bool b: return b ? 1 : 0;
                case double d: return d;
                case string s:
                    return double.TryParse(s.Trim(), System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out var p) ? p
                        : (s.Trim().Length == 0 ? 0 : double.NaN);
                default: return double.NaN;
            }
        }

        static List<object> AllPieces(Dictionary<string, object> priv)
        {
            var outp = new List<object>();
            foreach (var key in new[] { "board", "hand", "temp" })
                if (Get(priv, key) is List<object> l) outp.AddRange(l);
            return outp;
        }

        static string Str(object v)
        {
            if (v is string s) return s;
            if (v is double d) return GameLogicShared.JsNum(d);
            if (v is bool b) return b ? "true" : "false";
            return null;
        }

        /// <summary>价格色调：折扣 / 加价 / 普通。</summary>
        public static string PriceTone(Dictionary<string, object> slot)
        {
            if (!IsObj(slot)) return "gold";
            double p = NumProp(slot, "price");
            double b = NumProp(slot, "basePrice");
            if (IsFinite(p) && p == 0) return "discount";
            if (!IsFinite(p) || !IsFinite(b)) return "gold";
            if (p < b) return "discount";
            if (p > b) return "premium";
            return "gold";
        }

        /// <summary>已拥有的同名普通复制品数量与合成所需数（精锐恒 0 份）。</summary>
        public static (double copies, double need) MergeProgress(Dictionary<string, object> priv, string chessId,
            Func<object, object> getChess = null)
        {
            var c = getChess?.Invoke(chessId) as Dictionary<string, object>;
            object baseId = Truthy(Get(c, "baseId")) ? Get(c, "baseId") : chessId;
            double need = IsInt(Get(c, "upgradeNum")) && (double)Get(c, "upgradeNum") > 0
                ? (double)Get(c, "upgradeNum") : 3;
            if (Truthy(Get(c, "isGolden"))) return (0, need);
            double copies = 0;
            foreach (var pRaw in AllPieces(priv))
            {
                if (!(pRaw is Dictionary<string, object> p)) continue;
                if (!Equals(Get(p, "kind"), "chess") || Truthy(Get(p, "golden"))) continue;
                var rec = getChess?.Invoke(Get(p, "id")) as Dictionary<string, object>;
                bool sameBase = Equals(Get(p, "id"), baseId) || Equals(Get(rec, "baseId"), baseId);
                if (!sameBase) continue;
                object elite = Get(rec, "isGolden");
                bool isElite = elite != null ? Truthy(elite)
                    : Str(Get(p, "id")) is string id && id.EndsWith("_b", StringComparison.Ordinal);
                if (!isElite) copies += 1;
            }
            return (copies, need);
        }

        /// <summary>再得一张就合成时精锐落在哪（部署位优先：列升序、行降序），否则 null。</summary>
        public static Dictionary<string, object> MergeTarget(Dictionary<string, object> priv, string chessId,
            Func<object, object> getChess = null)
        {
            var (copies, need) = MergeProgress(priv, chessId, getChess);
            if (!(copies > 0 && copies + 1 >= need)) return null;
            var c = getChess?.Invoke(chessId) as Dictionary<string, object>;
            object baseId = Truthy(Get(c, "baseId")) ? Get(c, "baseId") : chessId;
            var board = new List<Dictionary<string, object>>();
            foreach (var pRaw in Get(priv, "board") as List<object> ?? new List<object>())
            {
                if (!(pRaw is Dictionary<string, object> p)) continue;
                if (!Equals(Get(p, "kind"), "chess") || Truthy(Get(p, "golden"))) continue;
                if (!IsInt(Get(p, "row")) || !IsInt(Get(p, "col"))) continue;
                var rec = getChess?.Invoke(Get(p, "id")) as Dictionary<string, object>;
                object elite = Get(rec, "isGolden");
                bool isElite = elite != null ? Truthy(elite)
                    : Str(Get(p, "id")) is string id && id.EndsWith("_b", StringComparison.Ordinal);
                if (isElite) continue;
                if (!Equals(Get(p, "id"), baseId) && !Equals(Get(rec, "baseId"), baseId)) continue;
                board.Add(p);
            }
            if (board.Count == 0) return null;
            var first = board.OrderBy(p => (double)Get(p, "col")).ThenByDescending(p => (double)Get(p, "row")).First();
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["row"] = Get(first, "row"), ["col"] = Get(first, "col"),
                ["dir"] = Truthy(Get(first, "dir")) ? Get(first, "dir") : "RIGHT",
            };
        }

        /// <summary>整备区是否已满（所有手牌槽都被占用）。</summary>
        public static bool HandFull(Dictionary<string, object> priv, string kind = "chess", object config = null)
        {
            if (kind == "item" && Equals(Get(Get(Get(config, "version"), "rules"), "equipHand"), true))
            {
                var temp = Get(priv, "temp") as List<object> ?? new List<object>();
                var row = temp.Take(Geo.TEMP_SIZE).ToList();
                return row.Count >= Geo.TEMP_SIZE && row.All(p => p != null);
            }
            var hand = Get(priv, "hand") as List<object> ?? new List<object>();
            return hand.Count >= Geo.HAND_SIZE && hand.All(p => p != null);
        }

        /// <summary>再得一张是否立即合成（棋子的普通复制 / 装备合成）。</summary>
        public static bool CompletesMerge(Dictionary<string, object> priv, Dictionary<string, object> slot,
            Func<object, object> getChess = null, Func<object, object> getItem = null, double itemMergeCount = 2)
        {
            if (slot == null || !(Get(slot, "id") is string slotId)) return false;
            if (Equals(Get(slot, "kind"), "item"))
            {
                var rec = getItem?.Invoke(slotId) as Dictionary<string, object>;
                if (rec == null || Truthy(Get(rec, "isGolden")) || !Equals(Get(rec, "itemType"), "EQUIP")
                    || !Truthy(Get(rec, "mergeable"))) return false;
                double n = IsInt(Get(rec, "upgradeNum")) ? (double)Get(rec, "upgradeNum") : itemMergeCount;
                var upgradeId = Truthy(Get(rec, "upgradeChessId")) ? Get(rec, "upgradeChessId") : Get(rec, "goldenId");
                if (!(n > 1 && n < 100) || getItem?.Invoke(upgradeId) == null) return false;
                double have = 0;
                foreach (var pRaw in AllPieces(priv))
                {
                    if (!(pRaw is Dictionary<string, object> p)) continue;
                    if (Equals(Get(p, "kind"), "item") && Equals(Get(p, "id"), slotId)) have += 1;
                    if (Equals(Get(p, "kind"), "chess") && Get(p, "items") is List<object> items)
                        foreach (var itRaw in items)
                            if (itRaw is Dictionary<string, object> it && Equals(Get(it, "id"), slotId)) have += 1;
                }
                return have + 1 >= n;
            }
            var c = getChess?.Invoke(slotId) as Dictionary<string, object>;
            if (c == null || Truthy(Get(c, "isGolden"))) return false;
            var baseRec = getChess?.Invoke(Get(c, "baseId")) as Dictionary<string, object> ?? c;
            Dictionary<string, object> golden = null;
            if (Truthy(Get(baseRec, "goldenId")))
                golden = getChess?.Invoke(Get(baseRec, "goldenId")) as Dictionary<string, object>;
            if (golden == null)
            {
                object cid = Truthy(Get(baseRec, "chessId")) ? Get(baseRec, "chessId") : slotId;
                var key = System.Text.RegularExpressions.Regex.Replace(Str(cid) ?? "", "_a$", "_b");
                golden = getChess?.Invoke(key) as Dictionary<string, object>;
            }
            if (golden == null) return false;
            var (copies, need) = MergeProgress(priv, slotId, getChess);
            return need > 1 && copies + 1 >= need;
        }

        /// <summary>免费选择头（晋升奖励 / 特殊招募 / 装备补给）。</summary>
        public static Dictionary<string, object> OfferHeader(Dictionary<string, object> offer)
        {
            var slots = Get(offer, "slots") as List<object> ?? new List<object>();
            bool items = slots.Any(s => s is Dictionary<string, object> sd && Equals(Get(sd, "kind"), "item"));
            object labelObj = Get(offer, "label");
            string label = labelObj is string ls && ls.Length > 0 ? ls : null;
            double queued = IsInt(Get(offer, "queued")) && (double)Get(offer, "queued") > 0
                ? (double)Get(offer, "queued") : 0;
            object more = queued != 0 ? "之后还有 " + GameLogicShared.JsNum(queued) + " 项" : null;
            Dictionary<string, object> D(params (string k, object v)[] kv)
            {
                var d = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var (k, v) in kv) d[k] = v;
                d["queued"] = queued;
                d["more"] = more;
                return d;
            }
            if (!items && (offer == null || Equals(Get(offer, "source"), "merge") || Get(offer, "source") == null) && label == null)
                return D(("title", "晋升奖励"), ("micro", "PROMOTION"), ("sub", "免费选择 1 名"), ("icon", "crown"),
                    ("items", false), ("pill", "晋升奖励待选择"));
            string title = label ?? (items ? "装备补给" : "特殊招募");
            return D(("title", title), ("micro", "SPECIAL"), ("sub", items ? "免费选择 1 件" : "免费选择 1 名"),
                ("icon", "refresh"), ("items", items), ("pill", title + "待选择"));
        }

        /// <summary>商店动作不可用的原因（null = 可用）。</summary>
        public static string ShopBlockReason(string kind, Dictionary<string, object> priv, bool editable,
            Dictionary<string, object> slot = null, object config = null)
        {
            if (priv == null) return "尚未就绪";
            if (Equals(Get(priv, "alive"), false)) return "你已被淘汰";
            if (kind == "ready")
            {
                if (Truthy(Get(priv, "commandDraft"))) return "请先完成指令选择";
                if (Truthy(Get(priv, "personalChoice"))) return "请先完成教鞭选择";
                if (Equals(Get(priv, "canReady"), false))
                    return Equals(Get(Get(Get(config, "version"), "rules"), "equipHand"), true)
                        ? "暂存 " + GameLogicShared.JsNum(Falsy0(NumProp(priv, "stashCount")))
                            + " 个单位：有空位时自动移入；休整期结束时仍在暂存的单位将被销毁"
                        : "临时整备区不为空，请先处理溢出的资源";
                return null;
            }
            if (!editable)
            {
                if (kind == "reward") return "当前无法选择";
                return Truthy(Get(priv, "ready")) ? "已准备就绪，取消准备后才能操作" : "当前阶段无法进行该操作";
            }
            double funds = Falsy0(NumProp(priv, "funds"));
            var shopRec = Get(priv, "shop") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
            if (kind == "buy" || kind == "reward")
            {
                if (slot == null || Truthy(Get(slot, "sold")))
                    return kind == "reward" ? "已选择" : "已售出";
                double price = Falsy0(NumProp(slot, "price"));
                if (price > funds) return "资金不足";
                if (HandFull(priv, Get(slot, "kind") as string ?? "", config))
                    return Equals(Get(slot, "kind"), "item")
                        && Equals(Get(Get(Get(config, "version"), "rules"), "equipHand"), true)
                        ? "装备区已满" : "整备区已满";
                return null;
            }
            if (kind == "refresh")
            {
                double rp = Falsy0(NumProp(shopRec, "refreshPrice"));
                return rp > funds ? "资金不足" : null;
            }
            if (kind == "levelUp")
            {
                double lvlRaw = NumProp(shopRec, "level");
                double lvl = lvlRaw == 0 || double.IsNaN(lvlRaw) ? 1 : lvlRaw;
                double maxRaw = NumProp(shopRec, "maxLevel");
                double max = maxRaw == 0 || double.IsNaN(maxRaw) ? 6 : maxRaw;
                if (lvl >= max) return "调度中心已达最高等级";
                double up = Falsy0(NumProp(shopRec, "upgradePrice"));
                return up > funds ? "资金不足" : null;
            }
            return null;
        }

        /// <summary>准备就绪时的余钱确认（无提示返回 null）。</summary>
        public static Dictionary<string, object> ReadyFundsPrompt(Dictionary<string, object> priv, bool ready = true,
            List<object> keptBands = null, bool autoplay = false)
        {
            if (!ready || autoplay || !IsObj(priv) || Equals(Get(priv, "alive"), false) || Truthy(Get(priv, "ready")))
                return null;
            double raw = Falsy0(NumProp(priv, "funds"));
            double funds = Math.Truncate(raw);
            if (!(funds > 0)) return null;
            var kept = keptBands ?? new List<object> { "band_cannot" };
            if (Get(priv, "bandId") is string band && kept.Any(k => Equals(k, band))) return null;
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["title"] = "剩余资金", ["micro"] = "FUNDS LEFT",
                ["okText"] = "准备就绪", ["cancelText"] = "继续整备",
                ["text"] = "还有 " + GameLogicShared.JsNum(funds) + " 资金未使用。休整期结束时，本回合的剩余资金将清零。确定准备就绪吗？",
            };
        }

        /// <summary>准备就绪变化时折叠 / 展开商店条。</summary>
        public static string ReadyShopFold(Dictionary<string, object> prev, Dictionary<string, object> cur)
        {
            if (!IsObj(prev) || !IsObj(cur)) return null;
            if (!Equals(Get(prev, "round"), Get(cur, "round"))) return null;
            if (Truthy(Get(prev, "ready")) == Truthy(Get(cur, "ready"))) return null;
            return Truthy(Get(cur, "ready")) ? "fold" : "unfold";
        }
    }
}
