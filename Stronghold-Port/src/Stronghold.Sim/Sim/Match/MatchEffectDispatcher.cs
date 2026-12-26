// Stronghold.Sim / Match/MatchEffectDispatcher.cs
//
// 逐行移植自原工程 server/match/effectsMeta.js 的 **EffectDispatcher**（第 629 批）：
// 注册表的派发编排（global → band → bonds → 干员特质 → 特质 /  garrison → 已装备 → 持久效果）、
// onPrice 的「价格棋子的特质先跑」、onRefresh 的开跑快照、连带 / 排除 / 深度上限、执行预算（插件处理器）、
// 错误槽（按 key.hook 聚合）、被淘汰者只跑 afterElimination 的持久效果、装备专属三钩子、runKey、触发特质，
// 以及预览隔离（`ev.preview` 时另起一个 dispatcher + 克隆事件 / RNG）。
//
// C# 的建模：处理器对象仍是 `Dictionary<string, object>`（与 MatchMetaRegistry 一致）；具体「统一 ctx → 各模块
// 强类型 ctx」的适配与调用由宿主 `IMatchEffectDispatcherHost.Invoke` 负责——这一层是内容模块的运行时接线，
// 派发顺序与门槛全部留在本文件。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public sealed class EffectBudgetSlot
    {
        public double used;
        public double limit = 8000;
        public bool disabled;
        public bool reported;
    }

    public sealed class EffectErrorRec
    {
        public int count;
        public string stack;
    }

    /// <summary>派发器要读的一局 / 一局的内容层接线。</summary>
    public interface IMatchEffectDispatcherHost
    {
        IMatchGameData Gd { get; }
        int Round { get; }
        string RoomCode { get; }
        /// <summary>`this.m.rngMeta`（预览隔离时会被 clone）。</summary>
        Rng RngMeta { get; }
        void LogWarn(string message);
        void ReportError(string label, Exception e);

        /// <summary>处理器有没有这个钩子（hook 方法，或 garrison 的 `run`）。</summary>
        bool HasHook(Dictionary<string, object> handler, string hook, Dictionary<string, object> source);
        /// <summary>真正调用处理器（typing adapter 由宿主负责）。</summary>
        void Invoke(Dictionary<string, object> handler, string hook, Dictionary<string, object> ctx,
            Dictionary<string, object> ev);
        /// <summary>`makeCtx(..., preview)`。</summary>
        Dictionary<string, object> MakeCtx(MatchPlayerState ps, Dictionary<string, object> source, string hook,
            Dictionary<string, object> ev, MatchPreview.State preview);
        /// <summary>`extensionMetaOwner(handler)`：插件处理器 → pluginId，否则 null。</summary>
        string PluginIdOf(Dictionary<string, object> handler);
    }

    public sealed class MatchEffectDispatcher
    {
        static object Get(object o, string k) => KitShared.Get(o, k);
        static Dictionary<string, object> Obj(object o) => o as Dictionary<string, object>;
        static Dictionary<string, object> Obj(object o, string k) => Get(o, k) as Dictionary<string, object>;
        static List<object> Arr(object o) => o as List<object>;
        static bool Truthy(object v) => Json.Truthy(v);
        static double Num(object v, double d = 0) => KitShared.Num(v, d);

        public readonly IMatchEffectDispatcherHost Host;
        public readonly MatchMetaRegistry Registry;
        public int Depth;
        public int Errors;
        readonly HashSet<string> _errKeys = new HashSet<string>(StringComparer.Ordinal);
        /// <summary>`${key}.${hook}: message` → { count, stack }。</summary>
        public readonly Dictionary<string, EffectErrorRec> ErrorsByKey =
            new Dictionary<string, EffectErrorRec>(StringComparer.Ordinal);
        /// <summary>预览路：这一份 dispatcher 自己的 RNG / 数据视图 / 棋手副本。</summary>
        public MatchPreview.State Preview;
        int _scriptRound;
        Dictionary<string, EffectBudgetSlot> _scriptBudget;

        public MatchEffectDispatcher(IMatchEffectDispatcherHost host, MatchMetaRegistry registry)
        {
            Host = host;
            Registry = registry;
        }

        void Report(string key, string hook, Exception e)
        {
            if (Preview != null) return;
            Errors++;
            var msg = key + "." + hook + ": " + (e == null ? "" : e.Message);
            if (ErrorsByKey.TryGetValue(msg, out var rec)) rec.count++;
            else if (ErrorsByKey.Count < 500) ErrorsByKey[msg] = new EffectErrorRec { count = 1, stack = e?.ToString() };
            if (_errKeys.Contains(msg)) return;
            _errKeys.Add(msg);
            if (_errKeys.Count > 500) _errKeys.Clear();
            Host.ReportError(key + "." + hook, e);
        }

        /// <summary>插件处理器的执行预算（每回合一份；与战斗侧同一套 8000 次门槛）。</summary>
        bool AllowScript(Dictionary<string, object> handler, string hook)
        {
            var pluginId = Host.PluginIdOf(handler);
            if (!string.IsNullOrEmpty(pluginId) && _scriptRound != Host.Round)
            {
                _scriptRound = Host.Round;
                _scriptBudget = new Dictionary<string, EffectBudgetSlot>(StringComparer.Ordinal);
            }
            if (string.IsNullOrEmpty(pluginId)) return true;
            if (!_scriptBudget.TryGetValue(pluginId, out var slot))
            {
                slot = new EffectBudgetSlot();
                _scriptBudget[pluginId] = slot;
            }
            if (slot.disabled) return false;
            if (slot.used >= slot.limit)
            {
                slot.disabled = true;
                if (!slot.reported)
                {
                    slot.reported = true;
                    Report("plugin:" + pluginId, hook, new InvalidOperationException("action budget " + slot.limit + " exceeded"));
                }
                return false;
            }
            slot.used += 1;
            return true;
        }

        public void Call(MatchPlayerState ps, string key, Dictionary<string, object> handler, string hook,
            Dictionary<string, object> source, Dictionary<string, object> ev, int repeat = 1)
        {
            if (!Host.HasHook(handler, hook, source)) return;
            Dictionary<string, object> ctx;
            try { ctx = Host.MakeCtx(ps, source, hook, ev, Preview); }
            catch (Exception e) { Report(key, hook, e); return; }
            for (int i = 0; i < repeat; i++)
            {
                if (!AllowScript(handler, hook)) break;
                try { Host.Invoke(handler, hook, ctx, ev); }
                catch (Exception e) { Report(key, hook, e); }
            }
        }

        /// <summary>
        /// `dispatch(ps, hook, ev, { quiet, skipKey })`：按 global → band → bonds → 干员特质 → 特质 → 已装备 →
        /// 持久效果的顺序派发；`ev.preview` 且本 dispatcher 不是预览时另起一份隔离的。
        /// </summary>
        public Dictionary<string, object> Dispatch(MatchPlayerState ps, string hook,
            Dictionary<string, object> ev = null, bool quiet = false, string skipKey = null)
        {
            ev = ev ?? new Dictionary<string, object>(StringComparer.Ordinal);
            if (Truthy(Get(ev, "preview")) && Preview == null)
            {
                var isolated = new MatchEffectDispatcher(Host, Registry)
                {
                    Preview = new MatchPreview.State
                    {
                        rng = Host.RngMeta != null ? Host.RngMeta.Clone() : null,
                        players = ps != null
                            ? new Dictionary<string, MatchPlayerState>(StringComparer.Ordinal) { [ps.playerId] = ps }
                            : null,
                    },
                };
                var result = isolated.Dispatch(ps, hook,
                    (Dictionary<string, object>)MatchPreview.CloneData(ev), quiet: true, skipKey: skipKey);
                foreach (var kv in result) ev[kv.Key] = kv.Value;
                return ev;
            }
            if (ps == null || Depth >= MatchMetaRegistry.MAX_DEPTH)
            {
                if (ps != null && !quiet)
                    Host.LogWarn("[match " + (Host.RoomCode ?? "----") + "] meta dispatch depth limit (" + hook + ")");
                return ev;
            }
            Depth++;
            bool deferItems = hook == "onPrepEnd";
            if (deferItems) ps._deferItemMerge++;
            try
            {
                var reg = Registry;
                List<Dictionary<string, object>> refreshed = hook == "onRefresh" ? RefreshPieces(ps) : null;
                // 0. onPrice：标价棋子的特质先跑
                if (hook == "onPrice") Garrisons(ps, hook, ev);
                // 1. global
                foreach (var item in reg.Globals())
                {
                    var pair = (List<object>)item;
                    Call(ps, (string)pair[0], (Dictionary<string, object>)pair[1], hook,
                        KitShared.M("kind", "global", "key", pair[0]), ev);
                }
                // 2. band
                if (!string.IsNullOrEmpty(ps.bandId))
                {
                    var key = "band:" + ps.bandId;
                    var band = Host.Gd.Band(ps.bandId);
                    var baseH = reg.Get(key) ?? reg.Get("band:" + (Get(band, "effectRef") as string ?? ""));
                    // 规程 指令：当前指令的被动钩子与起始策略的处理器合并
                    var h = MatchBandCommands.MetaHandler(ps, baseH);
                    if (h != null)
                        Call(ps, key, h, hook, KitShared.M("kind", "band", "key", key, "bandId", ps.bandId, "band", band), ev);
                }
                // 3. bonds
                foreach (var bondId in Host.Gd.BondIds)
                {
                    var key = "bond:" + bondId;
                    var h = reg.Get(key);
                    if (h != null)
                        Call(ps, key, h, hook, KitShared.M("kind", "bond", "key", key, "bondId", bondId,
                            "bond", ps.bonds.TryGetValue(bondId, out var bv) ? bv : null), ev);
                }
                MatchOperatorTraitsDispatch.Dispatch(this, ps, hook, ev);
                StardustBondsMeta.Dispatch(ps, hook, ev);
                // 4. 特质（onPrice 已在第 0 步跑过）
                if (hook != "onPrice") Garrisons(ps, hook, ev, refreshed);
                // 5. 已装备（装备专属三钩子不走这条路）
                if (hook != "onEquip" && hook != "onArt" && hook != "onDestroy")
                {
                    var pairs = new List<KeyValuePair<Dictionary<string, object>, Dictionary<string, object>>>();
                    foreach (var holder in OwnedChess(ps))
                        foreach (var raw in Arr(Get(holder, "items")) ?? new List<object>())
                            if (raw is Dictionary<string, object> it)
                                pairs.Add(new KeyValuePair<Dictionary<string, object>, Dictionary<string, object>>(holder, it));
                    foreach (var pair in pairs)
                    {
                        var holder = pair.Key;
                        var it = pair.Value;
                        var rec = Host.Gd.Item(Get(it, "id") as string);
                        var key = "item:" + Host.Gd.ItemKey(Get(rec, "effectRef") as string ?? Get(it, "id") as string);
                        var h = reg.Get(key);
                        if (h != null && StillEquipped(ps, holder, it))
                            Call(ps, key, h, hook, KitShared.M("kind", "item", "key", key,
                                "piece", it, "holder", holder, "item", rec), ev);
                    }
                }
                // 6. 持久效果
                foreach (var rf in ps.effects.ToList())
                {
                    var refKey = Get(rf, "key") as string;
                    if (refKey == null || refKey == skipKey) continue;
                    var h = reg.Get(refKey);
                    if (h != null)
                        Call(ps, refKey, h, hook, KitShared.M("kind", "effect", "key", refKey, "ref", rf), ev);
                }
            }
            finally
            {
                if (deferItems) ps._deferItemMerge--;
                Depth--;
            }
            return ev;
        }

        /// <summary>`dispatchEliminated`：被淘汰者只跑 afterElimination 的持久效果。</summary>
        public Dictionary<string, object> DispatchEliminated(MatchPlayerState ps, string hook,
            Dictionary<string, object> ev = null)
        {
            ev = ev ?? new Dictionary<string, object>(StringComparer.Ordinal);
            if (ps == null || ps.alive || Depth >= MatchMetaRegistry.MAX_DEPTH) return ev;
            Depth++;
            try
            {
                foreach (var rf in ps.effects.ToList())
                {
                    var refKey = Get(rf, "key") as string;
                    if (refKey == null) continue;
                    var h = Registry.Get(refKey);
                    if (h != null && Equals(Get(h, "afterElimination"), true))
                        Call(ps, refKey, h, hook, KitShared.M("kind", "effect", "key", refKey, "ref", rf), ev);
                }
            }
            finally { Depth--; }
            return ev;
        }

        /// <summary>特质处理器在哪些钩子上跑：eventType 的那个，或 `handler.garrisonHooks(garrison)`。</summary>
        List<string> GarrisonHooks(Dictionary<string, object> handler, Dictionary<string, object> g)
        {
            if (Get(handler, "garrisonHooks") is Delegate fn)
            {
                try
                {
                    var list = fn.DynamicInvoke(g) as List<object>;
                    if (list != null && list.Count > 0) return list.OfType<string>().ToList();
                }
                catch (Exception e) { Report("garrison:" + (Get(g, "effectKey") as string), "garrisonHooks", e); }
            }
            string fallback = null;
            if (MatchMetaRegistry.GARRISON_HOOK.TryGetValue(Get(g, "eventType") as string ?? "", out var fh))
                fallback = fh;
            return new List<string> { fallback };
        }

        void Garrisons(MatchPlayerState ps, string hook, Dictionary<string, object> ev,
            List<Dictionary<string, object>> refreshed = null)
        {
            var gd = ps.gd ?? Host.Gd;
            void Run(Dictionary<string, object> piece, string where)
            {
                var rec = gd.Chess(Get(piece, "id") as string);
                if (rec == null) return;
                // 特训学员：自己的特质 ∪ 教官的
                var ids = ps.PieceGarrisonIds(piece).Cast<object>().ToList();
                foreach (var gid in ids)
                {
                    var g = gd.Garrison(gid as string);
                    if (g == null) continue;
                    var key = "garrison:" + (Get(g, "effectKey") as string ?? "");
                    var h = Registry.Get(key);
                    if (h == null || !GarrisonHooks(h, g).Contains(hook)) continue;
                    if (where == "hand" && Equals(Get(Obj(g, "bbStr"), "conditionkey"), "character_target_inboard")) continue;
                    int repeat = hook == "onGain" ? (int)MatchEffectsMeta.InvestRepeat(gd, ps) : 1;
                    Call(ps, key, h, hook, KitShared.M("kind", "garrison", "key", key, "piece", piece,
                        "garrisonId", gid, "garrison", g, "bb", Obj(g, "bb") ?? new Dictionary<string, object>(StringComparer.Ordinal),
                        "bbStr", Obj(g, "bbStr") ?? new Dictionary<string, object>(StringComparer.Ordinal), "where", where), ev, repeat);
                }
            }
            if (hook == "onGain" || hook == "onSold")
            {
                if (Obj(ev, "piece") is Dictionary<string, object> piece && Equals(Get(piece, "kind"), "chess"))
                    Run(piece, hook == "onGain" ? "gained" : "sold");
                return;
            }
            if (hook == "onPrice")
            {
                if (Obj(ev, "slot") is Dictionary<string, object> slot && Equals(Get(slot, "kind"), "chess"))
                    Run(KitShared.M("uid", 0.0, "kind", "chess", "id", Get(slot, "id"), "items", new List<object>()), "shop");
                return;
            }
            if (hook != "onRoundStart" && hook != "onPrepEnd" && hook != "onRefresh") return;
            if (refreshed != null)
            {
                foreach (var entry in refreshed)
                {
                    var piece = (Dictionary<string, object>)entry["piece"];
                    var area = entry["area"] as string;
                    var loc = ps.Find(Num(Get(piece, "uid"), double.NaN));
                    if (loc != null && ReferenceEquals(Obj(loc, "piece"), piece)
                        && (Equals(Get(loc, "area"), "board") || Equals(Get(loc, "area"), "hand")))
                        Run(piece, Get(loc, "area") as string);
                    else if (loc == null && Get(piece, "mergedInto") != null)
                        Run(piece, area);
                }
                return;
            }
            foreach (var e in MatchBoard.BoardOrder(ps.board.Entries))
                if (Equals(Get(e.piece, "kind"), "chess")) Run(e.piece, "board");
            foreach (var p in ps.hand)
                if (p != null && Equals(Get(p, "kind"), "chess")) Run(p, "hand");
        }

        /// <summary>`ctx.triggerGarrisons(uid, eventType, { asUid })`：按事件重跑另一枚棋子的特质。</summary>
        public int TriggerGarrisons(MatchPlayerState ps, Dictionary<string, object> piece, string eventType,
            Dictionary<string, object> opts = null)
        {
            var gd = ps.gd ?? Host.Gd;
            string hook = eventType == "SERVER_PRICE" ? null
                : (MatchMetaRegistry.GARRISON_HOOK.TryGetValue(eventType ?? "", out var h) ? h : null);
            var rec = piece != null && Equals(Get(piece, "kind"), "chess") ? gd.Chess(Get(piece, "id") as string) : null;
            var ids = rec != null ? ps.PieceGarrisonIds(piece).Cast<object>().ToList() : null;
            if (hook == null || rec == null || ids == null || Depth >= MatchMetaRegistry.MAX_DEPTH) return 0;
            var asPiece = Get(opts, "asPiece") as Dictionary<string, object>;
            var self = asPiece ?? piece;
            int n = 0;
            Depth++;
            try
            {
                foreach (var gid in ids)
                {
                    var g = gd.Garrison(gid as string);
                    if (g == null || !Equals(Get(g, "eventType"), eventType)) continue;
                    var key = "garrison:" + (Get(g, "effectKey") as string ?? "");
                    Dictionary<string, object> handler;
                    if (Get(g, "operatorTrait") is Dictionary<string, object> tr && eventType == "SERVER_GAIN")
                        handler = OperatorTraits.OperatorTraitHandler(tr, hook)
                            ?.ToDictionary(kv => kv.Key, kv => (object)kv.Value);
                    else handler = Registry.Get(key);
                    if (handler == null) continue;
                    var ev = hook == "onGain" ? KitShared.M("piece", self, "kind", "chess", "source", "trigger")
                        : hook == "onSold" ? KitShared.M("piece", self, "gain", 0.0)
                        : hook == "onRefresh" ? KitShared.M("slots", Get(ps.shop, "slots"), "free", true, "price", 0.0, "trigger", true)
                        : KitShared.M("round", (double)Host.Round, "trigger", true);
                    int repeat = hook == "onGain" ? (int)MatchEffectsMeta.InvestRepeat(gd, ps) : 1;
                    var loc = ps.Find(Num(Get(self, "uid"), double.NaN));
                    var where = loc != null ? (Equals(Get(loc, "area"), "board") ? "board" : Get(loc, "area") as string) : "trigger";
                    Call(ps, key, handler, hook, KitShared.M("kind", "garrison", "key", key, "piece", self,
                        "copiedFrom", asPiece != null ? piece : null, "garrisonId", gid, "garrison", g,
                        "bb", Obj(g, "bb") ?? new Dictionary<string, object>(StringComparer.Ordinal),
                        "bbStr", Obj(g, "bbStr") ?? new Dictionary<string, object>(StringComparer.Ordinal),
                        "where", where, "trigger", true, "triggeredBy", Get(opts, "triggeredBy")), ev, repeat);
                    n++;
                }
            }
            finally { Depth--; }
            return n;
        }

        /// <summary>装备专属钩子（onEquip / onArt / onDestroy）：0.4 只跑装备自己的处理器（不再追加 global）。</summary>
        public Dictionary<string, object> DispatchItem(MatchPlayerState ps, Dictionary<string, object> item,
            Dictionary<string, object> holder, string hook, Dictionary<string, object> ev)
        {
            ev = ev ?? new Dictionary<string, object>(StringComparer.Ordinal);
            if (item == null || Depth >= MatchMetaRegistry.MAX_DEPTH) return ev;
            var rec = Host.Gd.Item(Get(item, "id") as string);
            var key = "item:" + Host.Gd.ItemKey(Get(rec, "effectRef") as string ?? Get(item, "id") as string);
            var h = Registry.Get(key);
            if (h == null) return ev;
            Depth++;
            try
            {
                Call(ps, key, h, hook, KitShared.M("kind", "item", "key", key, "piece", item, "holder", holder, "item", rec), ev);
            }
            finally { Depth--; }
            return ev;
        }

        /// <summary>`runKey`：直接跑一个注册项（机变卡）。返回「有没有这个处理器」。</summary>
        public bool RunKey(MatchPlayerState ps, string key, string hook, Dictionary<string, object> source,
            Dictionary<string, object> ev)
        {
            var h = Registry.Get(key);
            if (h == null) return false;
            if (!Host.HasHook(h, hook, source)) return false;
            if (Depth >= MatchMetaRegistry.MAX_DEPTH) return true;
            Depth++;
            try
            {
                var src = new Dictionary<string, object>(source ?? new Dictionary<string, object>(StringComparer.Ordinal),
                    StringComparer.Ordinal) { ["key"] = key };
                var ctx = Host.MakeCtx(ps, src, hook, ev, null);
                try
                {
                    if (AllowScript(h, hook)) Host.Invoke(h, hook, ctx, ev);
                }
                catch (Exception e) { Report(key, hook, e); }
            }
            finally { Depth--; }
            return true;
        }

        /// <summary>`ownedChess(ps)`：棋盘（阅读顺序）→ 手牌 → 临时区。</summary>
        public static List<Dictionary<string, object>> OwnedChess(MatchPlayerState ps)
        {
            var outp = new List<Dictionary<string, object>>();
            foreach (var e in MatchBoard.BoardOrder(ps.board.Entries))
                if (Equals(Get(e.piece, "kind"), "chess")) outp.Add(e.piece);
            foreach (var p in ps.hand)
                if (p != null && Equals(Get(p, "kind"), "chess")) outp.Add(p);
            foreach (var p in ps.temp)
                if (p != null && Equals(Get(p, "kind"), "chess")) outp.Add(p);
            return outp;
        }

        /// <summary>`refreshPieces(ps)`：刷新那一刻的棋盘 / 手牌棋子与所在区。</summary>
        public static List<Dictionary<string, object>> RefreshPieces(MatchPlayerState ps)
        {
            var outp = new List<Dictionary<string, object>>();
            foreach (var e in MatchBoard.BoardOrder(ps.board.Entries))
                if (Equals(Get(e.piece, "kind"), "chess"))
                    outp.Add(KitShared.M("piece", e.piece, "area", "board"));
            foreach (var p in ps.hand)
                if (p != null && Equals(Get(p, "kind"), "chess"))
                    outp.Add(KitShared.M("piece", p, "area", "hand"));
            return outp;
        }

        /// <summary>装备还挂在同一位仍持有的棋子身上吗。</summary>
        public static bool StillEquipped(MatchPlayerState ps, Dictionary<string, object> holder,
            Dictionary<string, object> it)
        {
            if (!(Get(holder, "items") is List<object> items) || !items.Contains(it)) return false;
            var loc = ps.Find(Num(Get(holder, "uid"), double.NaN));
            return loc != null && ReferenceEquals(Get(loc, "piece"), holder);
        }
    }
}
