using System.Globalization;
using Stronghold.Sim;

namespace Stronghold.Server
{
    /// <summary>
    /// `server/studio/console.js buildConsoleScenario`：战斗沙盒（`POST /studio/api/console/build`）—— 校验场景形状、
    /// 组装布阵地图 / 召唤物 / 盟约 / 悬赏，再产出 `{ scenario, spec, cap, maps, tokens, scale }`。
    /// 语义错误一律是 `PLUGIN_STUDIO_CONSOLE_SCENARIO` 400（`path` / `reason`），由路由层包成 StudioError。
    /// </summary>
    internal static class StudioConsole
    {
        static object Get(Dictionary<string, object> o, string k) => o != null && o.TryGetValue(k, out var v) ? v : null;
        static Dictionary<string, object> Obj(object v) => v as Dictionary<string, object>;
        static List<object> Arr(object v) => v as List<object>;
        static string Str(object v) => v as string;
        static double Num(object v) => Json.Num(v);
        static bool Truthy(object v) => Json.Truthy(v);
        static bool Has(Dictionary<string, object> d, string k) => d != null && d.ContainsKey(k);
        static Dictionary<string, object> M(params object[] kv) => KitShared.M(kv);
        static string PlayerId(int i) => "console-" + (i + 1);

        /// <summary>`console.js requireRecord`：找不到（或 id 不是字符串）⇒ ScenarioError(path, 'unknown')。</summary>
        static Dictionary<string, object> RequireRecord(Dictionary<string, object> map, string id, string path)
        {
            if (id != null && map != null && map.TryGetValue(id, out var v))
                return v as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
            throw new ScenarioError(path, "unknown");
        }

        /// <summary>JS `{...u}` 的 loadout 视图（getChess / getToken 的第二参数）。</summary>
        static BattleLoadout LoadoutOf(Dictionary<string, object> u)
        {
            var lo = new BattleLoadout();
            if (Get(u, "skillIndex") is double si) lo.skillIndex = si;
            if (Str(Get(u, "moduleId")) is string mid) lo.moduleId = mid;
            if (Get(u, "potential") is double pot) lo.potential = pot;
            if (Truthy(Get(u, "standIn"))) lo.standIn = true;
            if (Obj(Get(u, "diy")) is Dictionary<string, object> diy) lo.diy = diy;
            return lo;
        }

        static void Fail(string path, string reason) => throw new ScenarioError(path, reason);

        static IEnumerable<Dictionary<string, object>> Dicts(List<object> list)
            => (list ?? new List<object>()).OfType<Dictionary<string, object>>();

        /// <summary>JS `Array.from({length: count})` 的 ToLength。</summary>
        static int ToLength(object count)
        {
            double n = Num(count);
            if (double.IsNaN(n) || n <= 0) return 0;
            return n >= 9007199254740991.0 ? int.MaxValue : (int)Math.Floor(n);
        }

        /// <summary>棋盘键里数字的 JS 文本（整数不给小数点）。</summary>
        static string JsNumText(object v)
        {
            double n = Num(v);
            return n == Math.Floor(n) ? ((long)n).ToString(CultureInfo.InvariantCulture)
                : n.ToString("R", CultureInfo.InvariantCulture);
        }

        static Dictionary<string, object> RectOf(Rect r) => M(
            "r0", (double)r.r0, "r1", (double)r.r1, "c0", (double)r.c0, "c1", (double)r.c1);

        /// <summary>
        /// 设备此刻是否生效：覆盖层（别名）优先，其次记录自己的 `active`，最后默认 `!hidden`。
        /// </summary>
        static bool DeviceActive(Dictionary<string, object> d, Dictionary<string, bool> overrides)
        {
            string alias = Str(Get(d, "alias"));
            if (alias != null && overrides != null && overrides.TryGetValue(alias, out var ov)) return ov;
            if (Get(d, "active") is bool b) return b;
            return !Truthy(Get(d, "hidden"));
        }

        /// <summary>`buildConsoleScenario(input, raw)`：形状校验 + 组装（ScenarioError 原样抛给路由层翻译）。</summary>
        public static Dictionary<string, object> Build(object input, Dictionary<string, object> raw)
        {
            var s = StudioScenario.ValidateShape(input);
            string kind = Str(Get(s, "kind"));
            bool bossLike = kind == "boss" || kind == "hidden";
            string stageId = Str(Get(s, "stageId"));
            string modeId = Str(Get(s, "modeId"));
            double roundNum = Num(Get(s, "round"));
            int round = (int)roundNum;
            double seconds = Num(Get(s, "seconds"));
            var playersIn = Arr(Get(s, "players")) ?? new List<object>();
            var scenarioFlags = Obj(Get(s, "flags")) ?? new Dictionary<string, object>(StringComparer.Ordinal);

            var stages = Obj(Get(raw, "stages")) ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var waves = Obj(Get(raw, "waves")) ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var bosses = Obj(Get(raw, "bosses")) ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var enemies = Obj(Get(raw, "enemies")) ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var effects = Obj(Get(raw, "effects")) ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var chess = Obj(Get(raw, "chess")) ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var items = Obj(Get(raw, "items")) ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var bondsRaw = Obj(Get(raw, "bonds")) ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var bands = Obj(Get(raw, "bands")) ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var cards = Obj(Get(Obj(Get(raw, "choices")), "cards"));
            var tactics = Arr(Get(cards, "tactic")) ?? new List<object>();
            string enemyMode = Str(Get(s, "enemyMode"));

            var stage = RequireRecord(stages, stageId, "stageId");
            RequireRecord(Obj(Get(Obj(Get(raw, "config")), "modes")), modeId, "modeId");

            var gd = new MatchGameData(raw, modeId);
            var ds = new SimData.DataSource(raw, null);
            var rng = Rng.Create(Num(Get(s, "seed")));
            var setup = MatchWaves.SetupMatchWaves(gd, rng);

            MatchWaves.WaveBuild wave;
            string bossId = Str(Get(s, "bossId"));
            if (bossLike)
            {
                if (bossId == null) bossId = kind == "hidden" ? "boss_8" : "boss_1";
                var boss = RequireRecord(bosses, bossId, "bossId");
                if (Truthy(Get(boss, "hidden")) != (kind == "hidden")) Fail("bossId", "field");
                string candidate = Str(Get(s, "waveId"));
                if (candidate == null)
                    candidate = Str(Get(Obj(Get(Obj(Get(boss, "templates")), modeId)), "template"));
                if (candidate == null)
                    foreach (var kv in waves)
                        if (kv.Value is Dictionary<string, object> wd && Str(Get(wd, "bossId")) == bossId
                            && kv.Key.EndsWith("_s", StringComparison.Ordinal))
                        {
                            candidate = kv.Key;
                            break;
                        }
                var tpl = RequireRecord(waves, candidate, "waveId");
                if (Str(Get(tpl, "bossId")) != bossId || Str(Get(tpl, "kind")) != kind) Fail("waveId", "field");
                // [ASSUMED] 作者可在任意回合试任意官方模板；只有所选回合的倍率生效。
                var bt = new Dictionary<string, object>(StringComparer.Ordinal) { [bossId] = candidate };
                wave = MatchWaves.BuildBossWave(gd, rng, setup, round, bossId, playersIn.Count == 1,
                    bossTemplatesOverride: bt);
            }
            else if (kind == "unite")
            {
                if (Str(Get(s, "waveId")) != null) Fail("waveId", "unsupported");
                if (bossId != null) Fail("bossId", "field");
                // [ASSUMED] 孤立演练：所选普通波次的敌人就是漏怪。
                var normal = MatchWaves.BuildNormalWave(gd, rng, setup, round);
                var leaked = new List<Dictionary<string, object>>();
                foreach (var e in Dicts(normal.spawns))
                {
                    int count = ToLength(Get(e, "count"));
                    for (int k = 0; k < count; k++)
                    {
                        var copy = MatchWaves.Copy(e);
                        copy["sourcePlayerId"] = PlayerId(0);
                        leaked.Add(copy);
                    }
                }
                var uw = MatchWaves.BuildUniteWave(gd, leaked, playersIn.Count, gd.CombatTimeLimit(round));
                wave = new MatchWaves.WaveBuild
                {
                    templateId = Str(Get(uw, "templateId")),
                    spawns = Arr(Get(uw, "spawns")) ?? new List<object>(),
                    routes = Arr(Get(uw, "routes")) ?? new List<object>(),
                    overrides = new Dictionary<string, object>(StringComparer.Ordinal),
                    timeLimit = gd.CombatTimeLimit(round),
                };
            }
            else
            {
                if (bossId != null) Fail("bossId", "field");
                string templateOverride = null;
                if (Str(Get(s, "waveId")) is string wid)
                {
                    var tpl = RequireRecord(waves, wid, "waveId");
                    string tkind = Str(Get(tpl, "kind"));
                    if (!(tkind == "normal" || tkind == "training") || Truthy(Get(tpl, "bossId")))
                        Fail("waveId", "field");
                    templateOverride = wid;
                }
                wave = MatchWaves.BuildNormalWave(gd, rng, setup?.factions, round, setup, templateOverride);
            }
            if (wave.routes == null || wave.routes.Count == 0) Fail("round", "wave");

            var maps = new List<object>();
            var tokens = new List<object>();
            var players = new List<object>();
            for (int i = 0; i < playersIn.Count; i++)
            {
                var p = playersIn[i] as Dictionary<string, object>;
                var overrides = new Dictionary<string, bool>(StringComparer.Ordinal);
                string bandId = Str(Get(p, "bandId"));
                if (bandId != null)
                {
                    var band = RequireRecord(bands, bandId, "bandId");
                    foreach (var kv in Choices.MapAliases(band)) overrides[kv.Key] = kv.Value != 0;
                }

                double handUnits = Num(Get(p, "handUnits"));
                var playerEffects = new List<object>();
                int choiceIndex = 0;
                foreach (var idRaw in Arr(Get(p, "choices")) ?? new List<object>())
                {
                    string id = idRaw as string;
                    var effect = RequireRecord(effects, id, "choices");
                    bool supported = tactics.Any(c =>
                        c is Dictionary<string, object> cd && Str(Get(cd, "effectId")) == id);
                    if (!supported || !Choices.HasBattlePart(effect)) Fail("choices", "unsupported");
                    foreach (var kv in Choices.MapAliases(effect))
                    {
                        // 地图卡会点名所有别名（含别的场）；不在地图上的别名无害，也不算新设备。
                        if (Dicts(Arr(Get(stage, "devices"))).Any(d => Str(Get(d, "alias")) == kv.Key))
                            overrides[kv.Key] = kv.Value != 0;
                    }
                    playerEffects.Add(M(
                        "id", "choice:" + id + "#" + choiceIndex,
                        "key", "choice:" + id,
                        "data", M("effectId", id),
                        "params", M("prepOk", Choices.BenchGate(Choices.GateOf(effect), handUnits))));
                    choiceIndex++;
                }

                var ownDevices = StudioScenario.ScenarioDevices(stage, s, (double)i);
                var deviceOverrides = Obj(Get(p, "deviceOverrides")) ?? new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv in deviceOverrides)
                    if (!ownDevices.Any(d => d is Dictionary<string, object> dd && Str(Get(dd, "alias")) == kv.Key))
                        Fail("deviceOverrides", "field");
                foreach (var kv in deviceOverrides) overrides[kv.Key] = kv.Value is bool bv && bv;

                string field = bossLike ? (i > 0 ? "bossR" : "bossL") : "normal";
                // 联防的右半场读自己那块地形 / 设备，再翻回棋盘坐标。
                Dictionary<string, object> deployStage = stage;
                if (kind == "unite" && i == 1)
                {
                    var rows = new List<object>();
                    foreach (var rowRaw in Arr(Get(stage, "rows")) ?? new List<object>())
                    {
                        string row = rowRaw as string ?? "";
                        string sliced = row.Length > 8 ? row.Substring(8) : "";
                        rows.Add(sliced.PadRight(21, '#'));
                    }
                    var devs = new List<object>();
                    foreach (var d in Dicts(Arr(Get(stage, "devices"))))
                    {
                        var copy = MatchWaves.Copy(d);
                        var pos = Arr(Get(d, "pos")) ?? new List<object>();
                        copy["pos"] = new List<object>
                        {
                            pos.Count > 0 ? pos[0] : 0.0,
                            (pos.Count > 1 ? Num(pos[1]) : 0.0) - 8,
                        };
                        devs.Add(copy);
                    }
                    deployStage = new Dictionary<string, object>(stage, StringComparer.Ordinal)
                    {
                        ["rows"] = rows, ["devices"] = devs,
                    };
                }
                var map = MatchBoard.BuildDeployMap(deployStage,
                    new DeployMapOpts { deviceOverrides = overrides, field = field });
                var mapList = new List<object>();
                foreach (var kv in map)
                {
                    var parts = kv.Key.Split(',');
                    mapList.Add(M("row", (double)int.Parse(parts[0], CultureInfo.InvariantCulture),
                        "col", (double)int.Parse(parts[1], CultureInfo.InvariantCulture), "type", kv.Value));
                }
                maps.Add(mapList);

                var records = new Dictionary<double, Dictionary<string, object>>();
                var used = new HashSet<string>(StringComparer.Ordinal);
                var available = new List<object>();
                var units = Arr(Get(p, "units")) ?? new List<object>();
                var diyData = new DiyData { chess = chess, backups = Obj(Get(raw, "backups")) };
                foreach (var u in Dicts(units))
                {
                    if (Str(Get(u, "kind")) != "chess") continue;
                    string chessId = Str(Get(u, "chessId"));
                    var rec = RequireRecord(chess, chessId, "chessId");
                    var uDiy = Obj(Get(u, "diy"));
                    if (Truthy(Get(rec, "isDiy")))
                    {
                        if (uDiy == null || Diy.CheckDiyPick(chessId, uDiy, diyData).error != null)
                            Fail("unit.diy", "loadout");
                        if (Truthy(Get(u, "standIn")) || Has(u, "skillIndex") || Has(u, "moduleId"))
                            Fail("unit.diy", "loadout");
                        string uni = Str(Get(uDiy, "uniEquipId"));
                        var mod = uni != null ? Diy.DiyModuleOf(chessId, Str(Get(uDiy, "charId")), uni, diyData) : null;
                        if (mod != null && !Diy.IsDiyModule(mod)) Fail("unit.diy.uniEquipId", "loadout");
                    }
                    else if (uDiy != null) Fail("unit.diy", "loadout");

                    if (Truthy(Get(u, "standIn")))
                    {
                        if (ds.GetStandIn(chessId) == null
                            || new[] { "potential", "cultivate", "skillIndex", "moduleId" }.Any(k => Has(u, k)))
                            Fail("unit.standIn", "loadout");
                    }
                    else if (uDiy == null)
                    {
                        if (Has(u, "skillIndex")
                            && !Dicts(Arr(Get(rec, "skills"))).Any(sk => Num(Get(sk, "index")) == Num(Get(u, "skillIndex"))))
                            Fail("unit.skillIndex", "loadout");
                        if (Has(u, "moduleId") && Str(Get(u, "moduleId")) != "none"
                            && !Dicts(Arr(Get(rec, "modules"))).Any(m => Str(Get(m, "uniEquipId")) == Str(Get(u, "moduleId"))))
                            Fail("unit.moduleId", "loadout");
                    }

                    foreach (var idRaw in Arr(Get(u, "items")) ?? new List<object>())
                    {
                        var item = RequireRecord(items, idRaw as string, "unit.items");
                        if (Str(Get(item, "itemType")) != "EQUIP") Fail("unit.items", "unsupported");
                    }

                    var loadout = LoadoutOf(u);
                    var def = ds.GetChess(chessId, loadout);
                    if (def == null) Fail("chessId", "loadout");
                    var defRaw = Obj(Get(def, "raw"));
                    if (Truthy(Get(defRaw, "diyProto")) && (Has(u, "potential") || Has(u, "cultivate")))
                        Fail("unit.diy", "loadout");
                    records[Num(Get(u, "uid"))] = defRaw;

                    IMatchGameData ownerData = gd;
                    if (uDiy != null)
                    {
                        var recMap = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal)
                        {
                            [chessId] = defRaw,
                        };
                        ownerData = new DiyGameDataView(gd, recMap, diyData);
                    }
                    if (!Truthy(Get(u, "standIn")))
                        foreach (var t in ownerData.PlaceableTokens(chessId, Obj(Get(def, "loadout"))))
                        {
                            string tokenId = Str(Get(t, "tokenId"));
                            var td = ds.GetToken(tokenId, chessId, loadout);
                            var tdRaw = Obj(Get(td, "raw"));
                            var sources = Arr(Get(td, "sources"));
                            if (tdRaw != null && Truthy(Get(tdRaw, "placeable")) && sources != null
                                && sources.Any(src => Equals(src, "skill") || Equals(src, "talent")))
                                available.Add(M(
                                    "ownerUid", Num(Get(u, "uid")),
                                    "tokenId", tokenId,
                                    "name", Get(td, "name"),
                                    "count", Get(t, "count")));
                        }
                }
                tokens.Add(available);

                foreach (var u in Dicts(units))
                {
                    var rec = records.TryGetValue(Num(Get(u, "uid")), out var hit) ? hit : null;
                    if (Str(Get(u, "kind")) == "token")
                    {
                        double ownerUid = Num(Get(u, "ownerUid"));
                        string tokenId = Str(Get(u, "tokenId"));
                        var owner = Dicts(units).FirstOrDefault(o =>
                            Num(Get(o, "uid")) == ownerUid && Str(Get(o, "kind")) == "chess");
                        var slot = available.OfType<Dictionary<string, object>>().FirstOrDefault(t =>
                            Num(Get(t, "ownerUid")) == ownerUid && Str(Get(t, "tokenId")) == tokenId);
                        if (owner == null || slot == null) Fail("unit.ownerUid", "summon");
                        int same = Dicts(units).Count(t =>
                            Str(Get(t, "kind")) == "token" && Num(Get(t, "ownerUid")) == ownerUid
                            && Str(Get(t, "tokenId")) == tokenId);
                        if (same > Num(Get(slot, "count"))) Fail("unit.tokenId", "limit");
                        rec = Obj(Get(ds.GetToken(tokenId, Str(Get(owner, "chessId")), LoadoutOf(owner)), "raw"));
                        var ownerRec = records[Num(Get(owner, "uid"))];
                        var cells = LoadoutRecord.AttackRangeGrid(ownerRec);
                        List<object> grid = cells?.Select(c => (object)new List<object> { (double)c.r, (double)c.c }).ToList();
                        var keys = MatchBoard.OwnerRangeKeys(grid, (int)Num(Get(owner, "row")),
                            (int)Num(Get(owner, "col")), Str(Get(owner, "dir")));
                        string at = JsNumText(Get(u, "row")) + "," + JsNumText(Get(u, "col"));
                        if ((Truthy(Get(rec, "ownerRange")) && !keys.Contains(at))
                            || (Truthy(Get(rec, "ownerRangeOutside")) && keys.Contains(at)))
                            Fail("unit.tokenId", "range");
                        var carry = Obj(Get(u, "carryState"));
                        if (carry != null && (carry.ContainsKey("hpPct") || carry.ContainsKey("down")))
                            Fail("unit.carryState", "unsupported");
                    }
                    string key = JsNumText(Get(u, "row")) + "," + JsNumText(Get(u, "col"));
                    if (used.Contains(key)) Fail("unit", "occupied");
                    if (!MatchBoard.CanPlace(map, MatchBoard.PositionClass(rec), Num(Get(u, "row")), Num(Get(u, "col"))))
                        Fail("unit", "tile");
                    // 运转中的炮塔即使不改变地形类别也占一格。
                    double sr = bossLike ? Num(Get(u, "row")) - 7 : Num(Get(u, "row"));
                    double sc = bossLike && i > 0 ? 20 - Num(Get(u, "col"))
                        : Num(Get(u, "col")) + (kind == "unite" ? 8 * i : 0);
                    if (Dicts(Arr(Get(stage, "devices"))).Any(d =>
                            Str(Get(d, "role")) == "turret"
                            && (Arr(Get(d, "pos")) is List<object> dp && dp.Count > 1
                                && Num(dp[0]) == sr && Num(dp[1]) == sc)
                            && DeviceActive(d, overrides)))
                        Fail("unit", "occupied");
                    used.Add(key);
                }

                var bondsOut = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv in Obj(Get(p, "bonds")) ?? new Dictionary<string, object>(StringComparer.Ordinal))
                {
                    var b = kv.Value as Dictionary<string, object>;
                    var bondRec = RequireRecord(bondsRaw, kv.Key, "bonds");
                    var thresholds = Arr(Get(bondRec, "thresholds")) ?? new List<object>();
                    double tier = Num(Get(b, "tier"));
                    if (tier > thresholds.Count) Fail("bonds", "tier");
                    bondsOut[kv.Key] = M(
                        "active", tier > 0,
                        "tier", tier,
                        "layers", Get(b, "layers"),
                        "count", tier > 0 ? thresholds[(int)tier - 1] : 0.0);
                }
                if (bandId != null) RequireRecord(bands, bandId, "bandId");
                var facts = Obj(Get(p, "facts"));
                foreach (var idRaw in Arr(Get(facts, "extraBands")) ?? new List<object>())
                    RequireRecord(bands, idRaw as string, "facts.extraBands");

                var matchBands = new List<object>();
                void AddBand(object id)
                {
                    if (id is string bid && bid.Length > 0 && !matchBands.Contains(bid)) matchBands.Add(bid);
                }
                foreach (var other in playersIn) AddBand(Str(Get(other as Dictionary<string, object>, "bandId")));
                foreach (var id in Arr(Get(facts, "extraBands")) ?? new List<object>()) AddBand(id);

                var teammates = new List<object>();
                for (int j = 0; j < playersIn.Count; j++)
                {
                    if (i == j) continue;
                    teammates.Add(M("playerId", PlayerId(j),
                        "bandId", Str(Get(playersIn[j] as Dictionary<string, object>, "bandId"))));
                }

                var contentInfo = M(
                    "round", roundNum,
                    "kind", kind,
                    "shopLevel", Get(facts, "shopLevel") is double sl ? sl : 1.0,
                    "funds", Get(facts, "funds") is double fu ? fu : 0.0,
                    "handUnits", handUnits,
                    "handChess", Get(facts, "handChess") is double hc ? hc : 0.0,
                    "roundStats", Obj(Get(facts, "roundStats")) ?? new Dictionary<string, object>(StringComparer.Ordinal),
                    "matchBands", matchBands,
                    "teammates", teammates);

                players.Add(M(
                    "playerId", PlayerId(i),
                    "seat", (double)i,
                    "side", i > 0 ? "R" : "L",
                    "colOffset", kind == "unite" ? (double)(i * 8) : 0.0,
                    "units", units,
                    "bonds", bondsOut,
                    "bandId", bandId,
                    "playerEffects", playerEffects,
                    "deviceOverrides", overrides,
                    "contentInfo", contentInfo));
            }

            var bounties = new List<Dictionary<string, object>>();
            var bountyIds = Arr(Get(s, "bounties")) ?? new List<object>();
            for (int i = 0; i < bountyIds.Count; i++)
            {
                var effect = RequireRecord(effects, bountyIds[i] as string, "bounties");
                var card = Choices.BountyOf(effect);
                if (card == null) Fail("bounties", "unsupported");
                bounties.Add(M("id", "console-bounty-" + i, "card", card));
            }

            var spawns = wave.spawns;
            if (enemyMode == "custom")
            {
                var list = new List<object>();
                var scale = gd.EnemyScale(round);
                foreach (var e in Dicts(Arr(Get(s, "enemies"))))
                {
                    string enemyKey = Str(Get(e, "enemyKey"));
                    var rec = RequireRecord(enemies, enemyKey, "enemyKey");
                    int routeIndex = (int)Num(Get(e, "routeIndex"));
                    if (!(routeIndex >= 0 && routeIndex < wave.routes.Count)) Fail("enemy.routeIndex", "route");
                    bool isBoss = bosses.Values.Any(b =>
                        b is Dictionary<string, object> bd && Str(Get(bd, "enemyKey")) == enemyKey);
                    if (isBoss && (!bossLike || Str(Get(Obj(bosses[bossId]), "enemyKey")) != enemyKey))
                        Fail("enemyKey", "leader");
                    bool fly = Str(Get(Obj(Get(rec, "stats")), "motion")) == "FLY";
                    bool routeFly = Str(Get(wave.routes[routeIndex] as Dictionary<string, object>, "motion")) == "FLY";
                    if (routeFly != fly) Fail("enemy.routeIndex", "motion");
                    var copy = new Dictionary<string, object>(e, StringComparer.Ordinal);
                    copy["mods"] = isBoss
                        ? M("atkMul", Get(scale, "atkMul"), "speedMul", Get(scale, "speedMul"))
                        : (object)MatchWaves.RoundMods(scale);
                    if (isBoss) { copy["tag"] = "boss"; copy["countInTotal"] = false; }
                    copy["sourcePlayerId"] = PlayerId(0);
                    list.Add(copy);
                }
                spawns = list;
            }
            else if ((Arr(Get(s, "enemies")) ?? new List<object>()).Count > 0) Fail("enemies", "inactive");

            var merged = new MatchWaves.WaveBuild
            {
                templateId = wave.templateId,
                spawns = spawns ?? new List<object>(),
                routes = wave.routes,
                actions = enemyMode == "custom" ? new List<object>() : wave.actions,
            };
            var allSpawns = MatchWaves.WithBounties(gd, round, merged, bounties, PlayerId(0));

            var flags = new Dictionary<string, object>(StringComparer.Ordinal) { ["layerGainsEnabled"] = kind == "normal" };
            foreach (var kv in gd.Dp) flags[kv.Key] = kv.Value;
            if (bossLike) flags["enemyScale"] = gd.EnemyScale(round);
            foreach (var kv in scenarioFlags) flags[kv.Key] = kv.Value;
            if (Num(Get(flags, "dpInit")) > Num(Get(flags, "dpMax"))) Fail("flags.dpInit", "limit");

            double? hp = bossLike ? gd.BossPoolHp(bossId, playersIn.Count) : (double?)null;
            double waveLimit = wave.timeLimit;
            double timeLimit = Math.Min(seconds, waveLimit > 0 ? waveLimit : seconds);
            var specIn = M(
                "battleId", "studio-console",
                "fieldId", "studio-console",
                "seed", Num(Get(s, "seed")),
                "kind", kind,
                "modeId", modeId,
                "round", roundNum,
                "stageId", stageId,
                "rect", RectOf(bossLike ? Geo.BOSS_RECT : kind == "unite" ? Geo.UNITE_RECT : Geo.NORMAL_RECT),
                "timeLimit", timeLimit,
                "players", players,
                "spawns", allSpawns,
                "routes", wave.routes,
                "flags", flags,
                "waveId", wave.templateId,
                "bossId", bossId,
                "enemyOverrides", wave.overrides,
                "boss", hp.HasValue ? M("poolHp", hp.Value, "poolMax", hp.Value) : null);
            var spec = Spec.BuildBattleSpec(specIn);

            return M(
                "scenario", s,
                "spec", spec,
                "cap", seconds,
                "maps", maps,
                "tokens", tokens,
                "scale", gd.EnemyScale(round));
        }
    }
}
