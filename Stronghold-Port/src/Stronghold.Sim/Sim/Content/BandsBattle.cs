// Stronghold.Sim / Content/BandsBattle.cs
//
// 逐行移植自原工程 server/sim/content/bands/battle.js（策略（band）的战斗侧）。
// 按 band buff 的 bbStr.key 分发；数值全部来自黑板。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class BandsBattle
    {
        public const string AMEDIC_BAND = "band_amedic";

        public const double PRIO_BAND_REVIVE = ContentItems.PRIO_RESPAWN - 1;

        static object G(object o, string k) => KitShared.Get(o, k);
        static double Num(object v, double d = 0) => KitShared.Num(v, d);
        static Dictionary<string, object> O(object o, string k) => KitShared.Obj(o, k);

        static string KeyOf(string bandId, string part = null)
            => "band:" + bandId + (string.IsNullOrEmpty(part) ? "" : ":" + part);

        static List<Unit> DeployedOps(Battle b, object pid) => ContentSupport.PlayerOps(b, pid, true);

        // -------------------------------------------------------------------------------------------------------------
        // band buff 行为：(battle, ps, params, bandId)

        static readonly Dictionary<string, Action<Battle, PlayerState, Dictionary<string, object>, string>> BY_KEY =
            new Dictionary<string, Action<Battle, PlayerState, Dictionary<string, object>, string>>(StringComparer.Ordinal)
            {
                // 通用属性：规程版本（或指令 commandEffectId 生效）时，全场干员直接乘算攻击/生命并加攻速
                ["attr_common_global_buff"] = (b, ps, p, bandId) =>
                {
                    bool command = ps.input != null && ps.input.TryGetValue("commandEffectId", out var ce) && Json.Truthy(ce);
                    if (!command && !(b.data?.IsVersionData ?? false)) return;
                    var mods = ContentSupport.DirectMods(Num(G(p, "atk")), 0, Num(G(p, "max_hp")),
                        KitShared.M("aspd", Num(G(p, "attack_speed"))));
                    bool goldenOnly = Json.Truthy(G(p, "filter_autochess_golden"));
                    foreach (var u in ContentSupport.PlayerOps(b, ps.playerId))
                    {
                        if (goldenOnly && !ContentSupport.IsElite(u)) continue;
                        ContentSupport.PassiveBuff(b, u, KeyOf(bandId, "attributes"), mods);
                    }
                },

                // 阿米娅 众志合一
                ["act1autochess_band2_buff"] = (b, ps, p, bandId) =>
                {
                    int n = ContentSupport.ActiveBondIds(b, ps.playerId).Count;
                    double atk = 0, hp = 0;
                    for (int i = 1; i <= 9 && G(p, "value_" + i) != null; i++)
                    {
                        if (n >= Num(G(p, "value_" + i), double.PositiveInfinity))
                        {
                            atk = Num(G(p, "atk_" + i));
                            hp = Num(G(p, "max_hp_" + i));
                        }
                    }
                    if (!(atk > 0 || hp > 0)) return;
                    var mods = ContentSupport.DirectMods(atk, 0, hp);
                    foreach (var u in ContentSupport.PlayerOps(b, ps.playerId))
                        ContentSupport.PassiveBuff(b, u, KeyOf(bandId), mods);
                },

                // 埃芒加德 命结之秘
                ["act1autochess_band28_buff"] = (b, ps, p, bandId) =>
                {
                    double max = Math.Floor(Num(G(p, "max_respawn_cnt"), 3));
                    if (!(max > 0)) return;
                    double used = 0;
                    b.On("death", (c, _) =>
                    {
                        var u = G(c, "unit") as Unit;
                        if (used >= max || !ContentSupport.IsOp(u) || !Equals(u.ownerId, ps.playerId)
                            || !ContentItems.ReviveNow(b, (Dictionary<string, object>)c, "band")) return;
                        used++;
                        ContentSupport.FxOn(b, "revive", u, KeyOf(bandId), bandId, KitShared.M("left", max - used));
                    }, PRIO_BAND_REVIVE);
                },

                // 克莱门莎 崇高牺牲
                ["act1autochess_band13_buff"] = (b, ps, p, bandId) =>
                {
                    string bond = G(p, "bond_id") as string;
                    if (string.IsNullOrEmpty(bond)) return;
                    string addType = G(p, "bond_add_type") as string;
                    bool byLevel = addType == null || addType == "by_charlevel";
                    b.On("death", (c, _) =>
                    {
                        var u = G(c, "unit") as Unit;
                        if (Convert.ToString(G(c, "reason")) != "killed" || !ContentSupport.IsOp(u)
                            || !Equals(u.ownerId, ps.playerId) || !ContentSupport.UnitBonds(b, u).Contains(bond)) return;
                        double n = byLevel ? ContentSupport.TierOf(u) : Math.Max(1, Math.Floor(Num(G(p, "value"), 1)));
                        if (ContentSupport.GainLayers(b, new ContentSupport.GainLayersOpts
                        {
                            playerId = ps.playerId, bonds = bond, n = n, requireActive = true, source = u, reason = "band",
                        }) > 0)
                            ContentSupport.FxOn(b, "layer", u, KeyOf(bandId), bandId, KitShared.M("bond", bond, "n", n));
                    });
                },

                // 大帝 加急调派
                ["act1autochess_band16_buff"] = (b, ps, p, bandId) =>
                {
                    double mul = Math.Max(0, 1 + Num(G(p, "respawn_time")));
                    if (mul == 1) return;
                    string key = KeyOf(bandId);
                    // 第一期（act1 版本数据）：历史文案只写「一次减少」，不做「每次部署后」的叠层。
                    if (b.data?.IsFirstPeriod ?? false)
                    {
                        foreach (var u in ContentSupport.PlayerOps(b, ps.playerId))
                            ContentSupport.PassiveBuff(b, u, key, KitShared.M("redeployMul", mul));
                        return;
                    }
                    b.On("deploy", (c, _) =>
                    {
                        var u = G(c, "unit") as Unit;
                        if (!ContentSupport.IsOp(u) || !Equals(u.ownerId, ps.playerId)) return;
                        b.AddBuff(u, KitShared.M("key", key, "mods", KitShared.M("redeployMul", mul),
                            "refresh", "stack", "stacks", 1.0, "maxStacks", double.PositiveInfinity,
                            "persist", true, "allowDead", true));
                    });
                },

                // 桑葚 药枚实验
                ["act1autochess_band17_buff"] = (b, ps, p, bandId) =>
                {
                    double pr = Num(G(p, "prob"));
                    if (!(pr > 0)) return;
                    string key = KeyOf(bandId, "shield");
                    var chosen = new HashSet<Unit>();
                    b.On("battleStart", (_, __) =>
                    {
                        var units = b.Allies(ps.playerId);
                        // 「最右边的所有我方单位」：玩家自己棋盘的最右列（镜像时从场地左侧数）
                        int BoardCol(Unit u) => ps.mirror ? -u.tileC : u.tileC;
                        int front = int.MinValue;
                        foreach (var u in units) front = Math.Max(front, BoardCol(u));
                        foreach (var u in units) if (BoardCol(u) == front) chosen.Add(u);
                    });
                    b.On("attack", (c, _) =>
                    {
                        var u = G(c, "attacker") as Unit;
                        if (u == null || !chosen.Contains(u) || !u.alive) return;
                        if (!(pr >= 1 || b.Rng() < pr)) return;
                        if (ContentItems.AddShieldLayer(b, u, key, 1))
                            ContentSupport.FxOn(b, "shield", u, KeyOf(bandId), bandId);
                    });
                },

                // 休谟斯 回收利用
                ["act1autochess_band18_buff"] = (b, ps, p, bandId) =>
                {
                    double sp = Num(G(p, "sp"));
                    if (!(sp > 0)) return;
                    b.On("skillEnd", (c, _) =>
                    {
                        var u = G(c, "unit") as Unit;
                        if (!ContentSupport.IsOp(u) || !Equals(u.ownerId, ps.playerId)
                            || Convert.ToString(G(c, "reason")) == "death" || !ContentSupport.OnField(u)
                            || !ContentSupport.IsGroundOp(u)) return;
                        var cands = ContentSupport.AlliesAround(b, u, ContentSupport.N4)
                            .Where(a => a.kind == "op" && a.skill != null && !a.skill.noSkill && a.skill.kind != "passive")
                            .ToList();
                        var t = cands.Count > 0 ? b.rng.Pick(cands) : null;
                        if (t == null) return;
                        t.skill.GainSp(sp, "band");
                        ContentSupport.FxOn(b, "spGain", t, KeyOf(bandId), bandId,
                            KitShared.M("n", sp, "from", (double)u.id));
                    });
                },

                // 卡莱莎 食腐之蝶
                ["act1autochess_band15_buff"] = (b, ps, p, bandId) =>
                {
                    double step = Num(G(p, "atk"));
                    double cap = Math.Max(1, Math.Floor(Num(G(p, "max_stack_cnt"), 10)));
                    if (!(step > 0)) return;
                    string key = KeyOf(bandId);
                    b.On("death", (c, _) =>
                    {
                        var d = G(c, "unit") as Unit;
                        if (Convert.ToString(G(c, "reason")) != "killed" || !ContentSupport.IsOp(d)
                            || !Equals(d.ownerId, ps.playerId)) return;
                        foreach (var a in b.Allies(ps.playerId).ToList())
                        {
                            if (a == d) continue;
                            var cur = a.FindBuff(key);
                            double curN = cur?.data != null && cur.data.TryGetValue("n", out var nv) ? Num(nv) : 0;
                            double n = Math.Min(cap, curN + 1);
                            b.AddBuff(a, KitShared.M("key", key, "mods", ContentSupport.DirectMods(step * n),
                                "refresh", "replace", "data", KitShared.M("n", n), "visible", true));
                        }
                    });
                },

                // 陈 以己之长
                ["act1autochess_band19_buff"] = (b, ps, p, bandId) =>
                {
                    b.On("hit", (c, _) =>
                    {
                        var hc = (HitCtx)c;
                        var s = hc.source;
                        if (!ContentSupport.IsOp(s) || !Equals(s.ownerId, ps.playerId)
                            || hc.target == null || hc.target.side != "enemy") return;
                        // 版本数据里（规程之外）只有远程位干员吃这一条。
                        if ((b.data?.IsVersionData ?? false)
                            && Convert.ToString(G(G(b.data.Config, "version"), "family")) != "regulation"
                            && Convert.ToString(G(s.def, "position")) != "RANGED") return;
                        ContentItems.WeaknessRetype(hc.dmg, s, hc.target);
                    }, 5);
                },

                // 第一期：四条策略的追加条款只在标准模拟（FUNNY）生效
                ["act1autochess_band31_buff"] = (b, ps, p, bandId) =>
                {
                    var mode = G(G(b.data?.Config, "modes"), b.modeId);
                    if (Convert.ToString(G(mode, "difficulty")) != "FUNNY") return;
                    var mods = ContentSupport.DirectMods(Num(G(p, "atk")), Num(G(p, "def")), Num(G(p, "max_hp")));
                    foreach (var u in ContentSupport.PlayerOps(b, ps.playerId))
                        ContentSupport.PassiveBuff(b, u, KeyOf(bandId, "standard"), mods);
                },

                // 夕 墨色真颜
                ["act2autochess_band12_buff"] = (b, ps, p, bandId) =>
                {
                    double atk = Num(G(p, "atk"));
                    if (atk == 0) return;
                    b.On("battleStart", (_, __) =>
                    {
                        var groups = new Dictionary<string, List<Unit>>(StringComparer.Ordinal);
                        foreach (var u in DeployedOps(b, ps.playerId))
                        {
                            string k = ContentSupport.BaseChessId(u);
                            if (!groups.TryGetValue(k, out var list)) { list = new List<Unit>(); groups[k] = list; }
                            list.Add(u);
                        }
                        foreach (var list in groups.Values)
                        {
                            if (list.Count < 2) continue;
                            foreach (var u in list)
                                ContentSupport.PassiveBuff(b, u, KeyOf(bandId), ContentSupport.DirectMods(atk));
                        }
                    });
                },

                // 伊奥莱塔 统御号令
                ["act2autochess_band3_buff"] = (b, ps, p, bandId) =>
                {
                    double a = Num(G(p, "atk_per_cnt")), h = Num(G(p, "max_hp_per_cnt"));
                    if (!(a > 0 || h > 0)) return;
                    b.On("battleStart", (_, __) =>
                    {
                        var elites = DeployedOps(b, ps.playerId).Where(ContentSupport.IsElite).ToList();
                        int n = elites.Count;
                        if (n == 0) return;
                        var mods = ContentSupport.DirectMods(a * n, 0, h * n);
                        foreach (var u in elites) ContentSupport.PassiveBuff(b, u, KeyOf(bandId), mods);
                    });
                },
            };

        // -------------------------------------------------------------------------------------------------------------
        // Touch 外勤医疗（auto_chess_change_map，作用于每位玩家的场地）

        public sealed class AmedicVariant
        {
            public string cond;
            public double cnt;
            public List<string> chars = new List<string>();
        }

        /// <summary>band_amedic 的地图角色变体：[{ cond, cnt, chars }]。</summary>
        public static List<AmedicVariant> AmedicVariants(Battle b, string bandId = AMEDIC_BAND)
        {
            var outp = new List<AmedicVariant>();
            foreach (var bf in ContentSupport.BuffsOf(ContentSupport.BandRecord(b, bandId)))
            {
                if (Convert.ToString(G(bf, "key")) != "auto_chess_change_map") continue;
                var p = O(bf, "p");
                var chars = new List<string>();
                foreach (var kv in p)
                {
                    if (!kv.Key.Contains("#") || !(Num(kv.Value) > 0)) continue;
                    string id = kv.Key.Split('#')[0];
                    if (!chars.Contains(id)) chars.Add(id);
                }
                outp.Add(new AmedicVariant
                {
                    cond = Convert.ToString(G(p, "common_condition")) ?? "",
                    cnt = Num(G(p, "cnt"), 0),
                    chars = chars,
                });
            }
            return outp;
        }

        /// <summary>场上 `elites` 名精锐干员时的地图角色。</summary>
        public static List<string> AmedicCharsFor(int elites, List<AmedicVariant> variants)
        {
            foreach (var v in variants)
            {
                bool ok = v.cond.EndsWith("_ge", StringComparison.Ordinal) ? elites >= v.cnt
                    : v.cond.EndsWith("_le", StringComparison.Ordinal) ? elites <= v.cnt : false;
                if (ok) return v.chars;
            }
            return new List<string>();
        }

        static void InstallMapChars(Battle b)
        {
            var variants = AmedicVariants(b);
            if (variants.Count == 0) return;
            var holders = b.players.Where(ps =>
            {
                if (!ContentSupport.MatchBands(b, ps.playerId).Contains(AMEDIC_BAND)) return false;
                // 规程：选了不含地图角色的指令时，起始策略保留的地图角色不再生效
                string commandEffectId = ps.input != null
                    && ps.input.TryGetValue("commandEffectId", out var ce) ? ce as string : null;
                if (string.IsNullOrEmpty(commandEffectId)) return true;
                return ContentSupport.BuffsOf(ContentSupport.EffectRecord(b, commandEffectId)).Any(IsMapCharBuff);
            }).ToList();
            if (holders.Count == 0) return;
            b.On("battleStart", (_, __) =>
            {
                var chars = new List<KeyValuePair<object, string>>();
                foreach (var ps in holders)
                {
                    int elites = DeployedOps(b, ps.playerId).Count(ContentSupport.IsElite);
                    string bandId = Convert.ToString(ps.bandId, System.Globalization.CultureInfo.InvariantCulture);
                    string effectRef = Convert.ToString(G(ContentSupport.BandRecord(b, bandId), "effectRef"));
                    var vs = effectRef == AMEDIC_BAND ? AmedicVariants(b, bandId) : variants;
                    foreach (var id in AmedicCharsFor(elites, vs))
                        chars.Add(new KeyValuePair<object, string>(ps.playerId, id));
                }
                for (int i = 0; i < chars.Count; i++)
                {
                    // 预备医疗占用关卡槽位；Touch 在开战时替换它（[ASSUMED] 槽位优先级早于普通初始部署）
                    var u = TokenKits.SpawnMapChar(b, chars[i].Key, chars[i].Value, null, i - chars.Count);
                    if (u != null) ContentSupport.FxOn(b, "summon", u, KeyOf(AMEDIC_BAND), AMEDIC_BAND);
                }
            });
        }

        // -------------------------------------------------------------------------------------------------------------

        /// <summary>地图角色 buff（auto_chess_change_map 且黑板带 char_/trap_ 角色键）。</summary>
        public static bool IsMapCharBuff(Dictionary<string, object> bf)
        {
            if (Convert.ToString(G(bf, "key")) != "auto_chess_change_map") return false;
            var p = O(bf, "p");
            return p != null && p.Keys.Any(k => (k.StartsWith("char_", StringComparison.Ordinal)
                || k.StartsWith("trap_", StringComparison.Ordinal)) && k.Contains("#"));
        }

        /// <summary>有战斗部分的 band buff key（测试 / 工具用）。</summary>
        public static List<string> BATTLE_BUFF_KEYS()
        {
            var list = new List<string>(BY_KEY.Keys) { "auto_chess_change_map" };
            return list;
        }

        /// <summary>这条 band 是否有战斗部分。</summary>
        public static bool HasBattlePart(Battle b, string bandId)
            => ContentSupport.BuffsOf(ContentSupport.BandRecord(b, bandId)).Any(bf =>
                (Convert.ToString(G(bf, "bbKey")) is string bbKey && BY_KEY.ContainsKey(bbKey)) || IsMapCharBuff(bf));

        public static void Install(Battle b)
        {
            if (b?.players == null) return;
            foreach (var ps in b.players)
            {
                // 规程 指令：当前指令的效果记录取代起始策略的战斗部分
                Dictionary<string, object> band = null;
                string commandEffectId = ps.input != null
                    && ps.input.TryGetValue("commandEffectId", out var ce) ? ce as string : null;
                if (!string.IsNullOrEmpty(commandEffectId)) band = ContentSupport.EffectRecord(b, commandEffectId);
                else if (ps.bandId != null) band = ContentSupport.BandRecord(b, Convert.ToString(ps.bandId));
                if (band == null) continue;
                foreach (var bf in ContentSupport.BuffsOf(band))
                {
                    string bbKey = G(bf, "bbKey") as string;
                    if (bbKey == null || !BY_KEY.TryGetValue(bbKey, out var fn)) continue;
                    try { fn(b, ps, O(bf, "p"), Convert.ToString(ps.bandId)); }
                    catch (Exception e) { b.HandlerError("band:" + ps.bandId, null, e); }
                }
            }
            InstallMapChars(b);
            BandsCommands.Install(b);
        }
    }
}
