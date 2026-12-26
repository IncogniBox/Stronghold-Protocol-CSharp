using Stronghold.Sim;

namespace Stronghold.Server
{
    /// <summary>
    /// `server/studio/gameplayTrial.js`（以及它依赖的 `rulesTrial.js`）：试玩的备战演练 —— 建一局 solo 的 Match、
    /// 把场景里的棋子摆上去、派发一个隔离事件、走过交互窗口，再把改动写回战斗 spec。
    /// </summary>
    internal static class StudioGameplayTrial
    {
        static readonly Dictionary<string, string> HookNames = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["income"] = "onIncome", ["refresh"] = "onRefresh", ["gain"] = "onTraitGain",
            ["deploy"] = "onTraitDeploy", ["roundStart"] = "onRoundStart", ["buy"] = "onBuy",
            ["sell"] = "onSold", ["merge"] = "onMerge", ["levelUp"] = "onLevelUp",
            ["battleResult"] = "onBattleResult",
        };

        static Dictionary<string, object> D(params object[] kv) => KitShared.M(kv);
        static List<object> L(params object[] xs) => new List<object>(xs);
        static object Get(Dictionary<string, object> o, string k)
            => o != null && o.TryGetValue(k, out var v) ? v : null;
        static Dictionary<string, object> Obj(object v) => v as Dictionary<string, object>;
        static List<object> Arr(object v) => v as List<object>;
        static bool Truthy(object v) => Json.Truthy(v);
        static string Str(object v) => Wire.Str(v);
        static double Num(object v, double d = 0) => v is double n && !double.IsNaN(n) && !double.IsInfinity(n) ? n : d;

        /// <summary>`MetaRegistry.register`（DSL 元处理器注册要用它的最小写面）。</summary>
        sealed class RegistrySink : IMetaRegistrySink
        {
            readonly MatchMetaRegistry _registry;
            public RegistrySink(MatchMetaRegistry registry) { _registry = registry; }
            public void Register(string key, object handler)
            {
                // `CompileDslMeta` 返回的是强类型钩子表；注册表与派发器认 Delegate 值的 object 字典
                //（与原工程 `registerDslMeta` 交出的普通对象同一形状）。
                if (handler is Dictionary<string, Action<DslMetaCtx, Dictionary<string, object>>> typed)
                    _registry.Register(key, typed.ToDictionary(kv => kv.Key, kv => (object)kv.Value));
                else _registry.Register(key, handler);
            }
        }

        static void Bad(string detail) => throw new StudioError("PLUGIN_STUDIO_TRIAL_SCENARIO", 400,
            new Dictionary<string, object>(StringComparer.Ordinal) { ["detail"] = detail });

        /// <summary>`gameplayTrial(set, scene, draft, request)`：不是玩法模板 / 没有舞台时返回 null。</summary>
        public static Dictionary<string, object> Run(ContentSet set, StudioTrial.Scene scene,
            Dictionary<string, object> draft, Dictionary<string, object> request,
            List<NativeMeta> nativeMetas = null)
        {
            string template = Get(draft, "template") as string;
            if (draft == null || !StudioGameplayModel.IsGameplay(template) || scene?.Stage == null) return null;
            var o = StudioGameplayModel.Options(draft);
            var input = Get(request, "exercise") is Dictionary<string, object> ex
                ? ex : new Dictionary<string, object>(StringComparer.Ordinal);
            int round = input.ContainsKey("round") ? (int)Num(Get(input, "round"), 0) : 1;
            string at = Get(input, "at") as string ?? "prep";
            var actions = Arr(Get(input, "actions")) ?? new List<object>();
            if (round < 1 || round > 99 || (at != "prep" && at != "battleCheck")
                || actions.Count > 32
                || (Get(input, "hook") is string hookIn && Array.IndexOf(StudioGameplayModel.Hooks(template), hookIn) < 0))
                Bad("exercise");

            var scheduler = new VirtualScheduler();
            var registry = MatchDefaultRegistry.Create(set.Data);
            // 原生 mod 的 `sp.meta.register`：与房间同一条路径（内置 + 内容之后、DSL 之前）。
            if (nativeMetas != null)
                foreach (var meta in nativeMetas)
                    registry.RegisterOwned(meta.Key, meta.Handler, meta.PluginId);
            var grants = new List<Dictionary<string, object>>();
            foreach (var kv in Get(set.Data, "dsl") as Dictionary<string, object>
                     ?? new Dictionary<string, object>(StringComparer.Ordinal))
                foreach (var specRaw in Arr(kv.Value) ?? new List<object>())
                {
                    if (!(specRaw is Dictionary<string, object> spec)) continue;
                    MatchDslMeta.RegisterDslMeta(new RegistrySink(registry), spec, new DslOpts { pluginId = kv.Key });
                    grants.Add(D("key", Get(Obj(Get(spec, "meta")), "key"), "battle", false));
                }

            var opts = D(
                "mode", "solo", "modeId", "mode_single_normal",
                "seed", request.ContainsKey("seed") ? Num(Get(request, "seed"), 1) : 1.0,
                "seats", L(D("playerId", "studio", "seat", 0.0, "name", "Studio", "isBot", false)),
                "scheduler", scheduler, "registry", registry,
                "offers", set.Offers ?? new List<object>(),
                "send", (Func<string, Dictionary<string, object>, bool>)((_, __) => true),
                "broadcast", (Action<Dictionary<string, object>>)(_ => { }),
                "onEnd", (Action<Dictionary<string, object>>)(_ => { }));
            if (set.Rules != null) opts["rules"] = set.Rules;
            var m = new MatchSession(opts, set.Data);
            try
            {
                m.round = round;
                m.phase = "PREP";
                var ps = m.players.TryGetValue("studio", out var found) ? found : null;
                if (ps == null) Bad("exercise");
                ps.effects.AddRange(grants);

                var player = Obj(Arr(Get(scene.Spec, "players"))?[0]);
                var pieces = new List<Dictionary<string, object>>();
                foreach (var unitRaw in Arr(Get(player, "units")) ?? new List<object>())
                {
                    var u = Obj(unitRaw);
                    if (u == null) continue;
                    var piece = ps.NewPiece("chess", Str(Get(u, "chessId")));
                    ps.board.Set(Num(Get(u, "row")).ToString("0") + "," + Num(Get(u, "col")).ToString("0"), piece);
                    pieces.Add(piece);
                }
                ps.Recompute();

                if (template == "bond")
                {
                    string id = StudioGameplayModel.BondId(Str(Get(draft, "id")));
                    var record = Get(Get(set.Data, "bonds") as Dictionary<string, object>, id) as Dictionary<string, object>;
                    int tier = (int)Num(Get(o, "effectTier"), 1);
                    var thresholds = Arr(Get(record, "thresholds")) ?? new List<object>();
                    var bond = D("active", true, "tier", (double)tier, "layers", 0.0,
                        "count", tier - 1 < thresholds.Count ? thresholds[tier - 1] : null);
                    ps.bonds[id] = bond;
                    if (Get(player, "bonds") is Dictionary<string, object> playerBonds)
                        playerBonds[id] = new Dictionary<string, object>(bond, StringComparer.Ordinal);
                    else player["bonds"] = D(id, new Dictionary<string, object>(bond, StringComparer.Ordinal));
                }
                if (template == "item")
                {
                    string id = "item_x_" + Str(Get(draft, "id")).Replace('-', '_') + "_" + (Truthy(Get(input, "elite")) ? "b" : "a");
                    var item = Get(Get(set.Data, "items") as Dictionary<string, object>, id) as Dictionary<string, object>;
                    if (item == null) Bad("item form");
                    ps.AcquireItem(id, "grant", false, true);
                    if (Str(Get(item, "itemType")) == "EQUIP"
                        && Arr(Get(player, "units")) is List<object> playerUnits && playerUnits.Count > 0
                        && playerUnits[0] is Dictionary<string, object> first)
                        first["items"] = L(id);
                }

                Dictionary<string, object> Snapshot()
                {
                    var layers = new Dictionary<string, object>(StringComparer.Ordinal);
                    foreach (var kv in ps.bonds)
                        layers[kv.Key] = Get(Obj(kv.Value), "layers");
                    var inventory = new List<object>();
                    foreach (var piece in ps.hand.Concat(ps.temp))
                    {
                        if (piece == null) continue;
                        inventory.Add(D("id", Get(piece, "id"), "kind", Get(piece, "kind")));
                    }
                    return D("funds", ps.funds, "pendingFunds", ps.pendingFunds,
                        "freeRefresh", Get(ps.shop, "freeRefreshes"), "layers", layers,
                        "inventory", inventory, "rules", m.Rules ?? new Dictionary<string, object>(StringComparer.Ordinal));
                }
                var before = Snapshot();
                string hook = Get(input, "hook") as string
                    ?? (template == "bond"
                        ? Str(Get(Obj((Arr(Get(o, "prep")) ?? new List<object>()).FirstOrDefault()), "when"))
                        : template == "trait"
                            ? Str(Get(Obj((Arr(Get(Obj(Get(o, "spec")), "meta")) ?? new List<object>()).FirstOrDefault()), "when"))
                            : null)
                    ?? "roundStart";
                var ev = D("piece", pieces.Count > 0 ? pieces[0] : null, "kind", "chess", "source", "studio",
                    "win", true, "income", 0.0);
                m.DispatchResult(ps, HookNames.TryGetValue(hook, out var hn) ? hn : hook, ev);
                if (hook == "income")
                    ps.AddFunds(Num(Get(ev, "income"), 0) is double inc && inc > 0 ? Math.Truncate(inc) : 0);

                var ruleChecks = template == "rules"
                    ? RulesTrial(m, ps, scene, Obj(Get(o, "rules")))
                    : null;
                if (template == "bond" && Obj(Get(player, "bonds")) is Dictionary<string, object> playerBonds2
                    && playerBonds2.TryGetValue(StudioGameplayModel.BondId(Str(Get(draft, "id"))), out var pb)
                    && Obj(pb) is Dictionary<string, object> pbDict)
                    pbDict["layers"] = Get(Obj(ps.bonds[StudioGameplayModel.BondId(Str(Get(draft, "id")))]), "layers");

                m.OpenOfferWindow(at, round);
                var outcomes = new List<object>();
                foreach (var actionRaw in actions)
                {
                    var action = Obj(actionRaw);
                    string kind = Str(Get(action, "kind"));
                    if (kind != "pick" && kind != "refresh" && kind != "timeout") Bad("action");
                    if (kind == "timeout")
                    {
                        double end = scheduler.Now();
                        foreach (var w in m.offersMgr.OfferWin) end = Math.Max(end, w.Deadline);
                        scheduler.Advance(end - scheduler.Now());
                        outcomes.Add(D("ok", true));
                        continue;
                    }
                    var win = m.offersMgr.OfferWin.FirstOrDefault(w =>
                        w.Id == Str(Get(action, "id")) && w.PluginId == Str(Get(action, "pluginId")));
                    Dictionary<string, object> identity = win == null ? null : D(
                        "pluginId", win.PluginId, "seq", (double)win.Seq, "cardId", Get(action, "cardId"));
                    int? idx = Get(action, "idx") is double di && di == Math.Floor(di) ? (int)di : (int?)null;
                    outcomes.Add(kind == "pick"
                        ? m.RequestOffer(ps, Str(Get(action, "id")), idx, identity)
                        : m.RequestOfferRefresh(ps, Str(Get(action, "id")), idx, identity));
                }

                var result = D("before", before, "after", Snapshot(), "windows", m.OfferViews(),
                    "blocking", m.OfferBlocking(), "outcomes", outcomes, "round", (double)round,
                    "at", at, "hook", hook);
                if (ruleChecks != null) result["ruleChecks"] = ruleChecks;
                return result;
            }
            finally
            {
                m.SchedDispose();
                m.OffersDispose();
                m.Disposed = true;
                scheduler.Dispose();
            }
        }

        // ---- rulesTrial.js ----------------------------------------------------------------------

        /// <summary>`rulesTrial(m, ps, scene, declared)`：四组固定、有界的备战夹具。</summary>
        static List<object> RulesTrial(MatchSession m, MatchPlayerState ps, StudioTrial.Scene scene,
            Dictionary<string, object> declared)
        {
            declared ??= new Dictionary<string, object>(StringComparer.Ordinal);
            var checks = new List<object>();
            var holder = ps.board.Values.FirstOrDefault();

            Dictionary<string, object> Equip(Dictionary<string, object> owner, string id)
            {
                var item = ps.NewPiece("item", id);
                ps.Stow(item);
                return D("item", item, "result", m.Platform.Handle(ps.playerId, D(
                    "t", "g.equip", "itemUid", Get(item, "uid"), "targetUid", Get(owner, "uid"))));
            }

            if (declared.ContainsKey("shopBias"))
            {
                ps.shop["level"] = 1.0;
                ps.shop["freeRefreshes"] = 12.0;
                var members = new List<Dictionary<string, object>>();
                foreach (var cRaw in (Get(m.data, "chess") as Dictionary<string, object>
                         ?? new Dictionary<string, object>(StringComparer.Ordinal)).Values)
                {
                    var c = Obj(cRaw);
                    if (c == null || Truthy(Get(c, "isGolden")) || Truthy(Get(c, "isDiy")) || !Truthy(Get(c, "visible"))) continue;
                    if ((Arr(Get(c, "bonds")) ?? new List<object>()).Contains("victoriaShip")) members.Add(c);
                }
                var victoria = Get(Get(m.data, "bonds") as Dictionary<string, object>, "victoriaShip") as Dictionary<string, object>;
                double firstThreshold = Num(Arr(Get(victoria, "thresholds"))?[0], 0);
                var slots = new List<string>();
                for (int i = 0; i < members.Count && i < firstThreshold; i++)
                {
                    string at = "11," + (3 + i);
                    ps.board.Set(at, ps.NewPiece("chess", Str(Get(members[i], "chessId"))));
                    slots.Add(at);
                }
                ps.Recompute();
                var draws = new List<object>();
                var outcomes = new List<object>();
                for (int i = 0; i < 12; i++)
                {
                    outcomes.Add(m.Platform.Handle(ps.playerId, D("t", "g.refresh")));
                    foreach (var sRaw in Arr(Get(ps.shop, "slots")) ?? new List<object>())
                    {
                        var s = Obj(sRaw);
                        if (Str(Get(s, "kind")) != "item") continue;
                        var item = m.Gd.Item(Str(Get(s, "id")));
                        draws.Add(D("id", Get(s, "id"), "bond", Get(item, "giveBondId")));
                    }
                }
                bool active = ps.bonds.TryGetValue("victoriaShip", out var vb) && Truthy(Get(Obj(vb), "active"));
                checks.Add(D("rule", "shopBias", "outcomes", outcomes, "draws", draws, "active", active));
                foreach (var at in slots) ps.board.Delete(at);
                ps.Recompute();
            }
            if (declared.ContainsKey("prepLoadout"))
            {
                var before = (Dictionary<string, object>)DataUtils.Clone(ps.loadout);
                var chess = m.Gd.Chess(Str(Get(holder, "id")));
                var result = m.Platform.SetLoadout(ps.playerId, D(Str(Get(chess, "baseId")) ?? Str(Get(holder, "id")),
                    D("skill", 0.0)));
                checks.Add(D("rule", "prepLoadout", "before", before,
                    "after", DataUtils.Clone(ps.loadout), "result", result));
            }
            if (declared.ContainsKey("morphPairing"))
            {
                var outcomes = new List<object>();
                foreach (var id in new[] { "chess_item_1_01_e_a", "chess_item_2_03_e_a", "chess_item_6_09_e_a" })
                    outcomes.Add(Equip(holder, id)["result"]);
                var items = new List<object>();
                foreach (var iRaw in Arr(Get(holder, "items")) ?? new List<object>())
                    items.Add(Get(Obj(iRaw), "id"));
                checks.Add(D("rule", "morphPairing", "outcomes", outcomes, "items", items,
                    "bonds", MatchBondsMeta.PieceBonds(m.Gd, holder, m.Rules)));
            }
            // 把真实装备与配置带回回放，用生产侧的玩家序列化。
            var battleInput = ps.BattleInput();
            var player = Obj(Arr(Get(scene.Spec, "players"))?[0]);
            if (player != null) foreach (var kv in battleInput) player[kv.Key] = kv.Value;
            if (Equals(Get(m.Rules as Dictionary<string, object>, "morphPairing"), "plus"))
                scene.Spec["morphPairing"] = "plus";
            if (declared.ContainsKey("unequip"))
            {
                var owner = ps.NewPiece("chess", Str(Get(holder, "id")));
                ps.Stow(owner);
                var equipped = Equip(owner, "chess_item_1_01_e_b");
                var item = Obj(Get(equipped, "item"));
                var result = m.Platform.Handle(ps.playerId, D("t", "g.unequip", "itemUid", Get(item, "uid")));
                var items = new List<object>();
                foreach (var iRaw in Arr(Get(owner, "items")) ?? new List<object>())
                    items.Add(Get(Obj(iRaw), "id"));
                bool returned = ps.hand.Concat(ps.temp).Any(p => p != null && Equals(Get(p, "uid"), Get(item, "uid")));
                checks.Add(D("rule", "unequip", "equipped", Get(equipped, "result"), "result", result,
                    "items", items, "returned", returned));
            }
            return checks;
        }
    }
}
