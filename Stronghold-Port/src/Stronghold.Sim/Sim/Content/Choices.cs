// Stronghold.Sim / Content/Choices.cs
//
// 逐行移植自原工程 server/sim/content/choices.js：
//   机变卡：自愈 / 无瑕 / 排斥·责罚·裁决（敌人减益）/ 战术决策的干员增益 / 征召的同行门禁；
//   备战侧的悬赏 / 道具 / 层数 / 资金走 BOUNTY_HANDLER / ITEM_HANDLER / TACTIC_HANDLER 与 Install。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class Choices
    {
        public static readonly string[] BOUNTY_KEYS =
        {
            "add_enemy_kill_gain_coin", "add_enemy_selfbattle_win_gain_coin", "next_battle_add_enemy_win_gain_coin",
        };

        public const string KEY_GAIN_EQUIP = "global_special_choice_gain_equip";
        public const string KEY_ADD_LAYER = "global_special_choice_bond_addlayer";
        public const string KEY_GAIN_COIN = "global_special_choice_gain_coin";
        public const string KEY_FREE_REFRESH = "global_special_choice_refresh_free";
        public const string KEY_GOLDEN_ITEM = "single_special_choice_gloden_equip_chess";
        public const string KEY_ELITE_CHESS = "single_special_choice_gloden_char_chess";
        public const string KEY_BOND_CHESS = "single_special_choice_gain_bond_chess";
        public const string KEY_MAP = "auto_chess_change_map";
        public const string KEY_ALWAYS = "global_special_choice_all_activated";
        public const string KEY_BENCH_AT_LEAST = "global_special_choice_prep_finish_bench_at_least";
        public const string KEY_BENCH_AT_MOST = "global_special_choice_prep_finish_bench_at_most";
        public const string KEY_SAME_ROW = "global_special_choice_prep_finish_same_row_at_least";

        static readonly HashSet<string> PREP_KEYS = new HashSet<string>(StringComparer.Ordinal)
        {
            KEY_GAIN_EQUIP, KEY_ADD_LAYER, KEY_GAIN_COIN, KEY_FREE_REFRESH, KEY_GOLDEN_ITEM, KEY_ELITE_CHESS, KEY_BOND_CHESS,
        };

        static readonly HashSet<string> GATE_KEYS = new HashSet<string>(StringComparer.Ordinal)
        {
            KEY_ALWAYS, KEY_BENCH_AT_LEAST, KEY_BENCH_AT_MOST, KEY_SAME_ROW,
        };

        public static readonly Dictionary<string, string> BUILTIN_REFS = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["goldenItem"] = "effect:builtin_next_buy_golden_item",
            ["eliteChess"] = "effect:builtin_next_buy_elite",
        };

        const string RUNE_HEAL = "act1autochess_debuff_3";
        const string RUNE_FLAWLESS = "act1autochess_debuff_9";

        static object G(object o, string k) => KitShared.Get(o, k);
        static Dictionary<string, object> O(object o, string k) => KitShared.Obj(o, k);
        static double Num(object v, double d = 0) => KitShared.Num(v, d);
        static bool Fin(double v) => !double.IsNaN(v) && !double.IsInfinity(v);

        static int Int(object v, int d = 0)
        {
            double n = Num(v, double.NaN);
            return Fin(n) ? (int)Math.Truncate(n) : d;
        }

        static object Own(object o, string k)
            => o is Dictionary<string, object> d && k != null && d.TryGetValue(k, out var v) ? v : null;

        // -------------------------------------------------------------------------------------------------------------
        // 数据助手（纯函数）

        /// <summary>悬赏效果自己的赏金（choices.json 卡片形状），没有则 null。</summary>
        public static Dictionary<string, object> BountyOf(Dictionary<string, object> effect, Dictionary<string, object> card = null)
        {
            if (effect == null || !(G(effect, "buffs") is List<object> buffs) || buffs.Count == 0) return null;
            var list = buffs.OfType<Dictionary<string, object>>()
                .Where(bf => BOUNTY_KEYS.Contains(Convert.ToString(G(bf, "key")))
                             && G(O(bf, "bbStr"), "enemy_id") is string)
                .ToList();
            if (list.Count == 0) return null;
            list.Sort((a, b) => Array.IndexOf(BOUNTY_KEYS, Convert.ToString(G(a, "key")))
                .CompareTo(Array.IndexOf(BOUNTY_KEYS, Convert.ToString(G(b, "key")))));
            var hit = list[0];
            var bb = O(hit, "bb") ?? new Dictionary<string, object>(StringComparer.Ordinal);
            int coin = Math.Max(0, Int(G(bb, "coin"), Int(G(effect, "enemyPrice"), 0)));
            string key = Convert.ToString(G(hit, "key"));
            int rounds = key == "next_battle_add_enemy_win_gain_coin" ? 1 : Math.Max(1, Math.Min(99, Int(G(bb, "round"), 1)));
            double? cardTier = card != null ? G(card, "tier") as double? : null;
            int tier = cardTier.HasValue && Fin(cardTier.Value) ? (int)Math.Floor(cardTier.Value)
                : Math.Max(1, Math.Min(3, coin != 0 ? coin : 1));
            return KitShared.M(
                "effectId", G(effect, "effectId"), "name", G(effect, "name") ?? (card != null ? G(card, "name") : null) ?? "悬赏",
                "desc", G(effect, "desc") ?? (card != null ? G(card, "desc") : null) ?? "",
                "tier", (double)tier, "coin", (double)coin,
                "payout", key == "add_enemy_kill_gain_coin" ? "kill" : "perfect",
                "rounds", (double)rounds, "multiRound", rounds > 1,
                "enemyKey", G(O(hit, "bbStr"), "enemy_id"),
                "count", (double)Math.Max(1, Int(G(bb, "count"), 1)));
        }

        /// <summary>auto_chess_change_map 的设备别名（trap_…#nnn → 开 / 关）。</summary>
        public static Dictionary<string, double> MapAliases(Dictionary<string, object> effect)
        {
            var outp = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (var bf in ContentSupport.BuffsOf(effect))
            {
                if (Convert.ToString(G(bf, "key")) != KEY_MAP) continue;
                var p = O(bf, "p") ?? new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv in p)
                    if (kv.Key.Contains("#")) outp[kv.Key] = Num(kv.Value, 0) != 0 ? 1 : 0;
            }
            return outp;
        }

        public sealed class Gate
        {
            public string kind = "always";
            public int count;
        }

        /// <summary>战斗卡的门禁。</summary>
        public static Gate GateOf(Dictionary<string, object> effect)
        {
            foreach (var bf in ContentSupport.BuffsOf(effect))
            {
                string key = Convert.ToString(G(bf, "key"));
                var p = O(bf, "p") ?? new Dictionary<string, object>(StringComparer.Ordinal);
                if (key == KEY_BENCH_AT_LEAST) return new Gate { kind = "benchAtLeast", count = Math.Max(0, Int(G(p, "count"), 0)) };
                if (key == KEY_BENCH_AT_MOST) return new Gate { kind = "benchAtMost", count = Math.Max(0, Int(G(p, "count"), 0)) };
                if (key == KEY_SAME_ROW) return new Gate { kind = "sameRow", count = Math.Max(1, Int(G(p, "count"), 3)) };
            }
            return new Gate { kind = "always", count = 0 };
        }

        /// <summary>手牌区有 n 张时的备战门禁。</summary>
        public static bool BenchGate(Gate gate, double n)
        {
            if (gate == null) return true;
            if (gate.kind == "benchAtLeast") return n >= gate.count;
            if (gate.kind == "benchAtMost") return n <= gate.count;
            return true;
        }

        /// <summary>战术决策效果是否有战斗部分（除备战键与门禁键之外的任何键）。</summary>
        public static bool HasBattlePart(Dictionary<string, object> effect)
            => ContentSupport.BuffsOf(effect).Any(bf =>
            {
                string key = Convert.ToString(G(bf, "key"));
                return !string.IsNullOrEmpty(key) && !PREP_KEYS.Contains(key) && !GATE_KEYS.Contains(key);
            });

        /// <summary>机变抽卡可能产出的全部 id。</summary>
        public static Dictionary<string, object> ChoiceCardIds(Dictionary<string, object> data)
        {
            var bounty = new List<string>();
            var tactic = new List<string>();
            if (G(data, "effects") is Dictionary<string, object> effects)
            {
                foreach (var kv in effects.OrderBy(k => k.Key, StringComparer.Ordinal))
                {
                    string id = kv.Key;
                    var e = kv.Value as Dictionary<string, object>;
                    if (e == null) continue;
                    string type = Convert.ToString(G(e, "effectType"));
                    if (type == "ENEMY_GAIN") bounty.Add(id);
                    else if (type == "BUFF_GAIN") tactic.Add(id);
                }
            }
            var cards = O(G(data, "choices"), "cards") ?? new Dictionary<string, object>(StringComparer.Ordinal);
            if (G(cards, "bounty") is List<object> bl)
                foreach (var c in bl.OfType<Dictionary<string, object>>())
                {
                    string id = Convert.ToString(G(c, "effectId"));
                    if (!string.IsNullOrEmpty(id) && !bounty.Contains(id)) bounty.Add(id);
                }
            if (G(cards, "tactic") is List<object> tl)
                foreach (var c in tl.OfType<Dictionary<string, object>>())
                {
                    string id = Convert.ToString(G(c, "effectId"));
                    if (!string.IsNullOrEmpty(id) && !tactic.Contains(id)) tactic.Add(id);
                }
            var items = new List<string>();
            if (G(data, "items") is Dictionary<string, object> itemTable)
                foreach (var kv in itemTable)
                    if (kv.Value is Dictionary<string, object> it && SimData.IsShopItem(it)) items.Add(kv.Key);
            bounty.Sort(StringComparer.Ordinal);
            tactic.Sort(StringComparer.Ordinal);
            items.Sort(StringComparer.Ordinal);
            return KitShared.M("bounty", bounty.Cast<object>().ToList(), "tactic", tactic.Cast<object>().ToList(),
                "items", items.Cast<object>().ToList());
        }

        // -------------------------------------------------------------------------------------------------------------
        // 战斗侧

        /// <summary>env_gbuff 黑板的干员修正（属性走直接乘算）。</summary>
        public static Dictionary<string, object> OpModsOf(Dictionary<string, object> p)
        {
            var extra = new Dictionary<string, object>(StringComparer.Ordinal);
            double directAtk = 0, directDef = 0, directHp = 0;
            void Add(string k, double v)
            {
                if (!Fin(v) || v == 0) return;
                double cur = extra.TryGetValue(k, out var cv) ? Num(cv) : 0;
                extra[k] = cur + v;
            }
            void Mul(string k, double v)
            {
                if (!Fin(v) || v == 0) return;
                double cur = extra.TryGetValue(k, out var cv) ? Num(cv, 1) : 1;
                extra[k] = cur * (1 + v);
            }
            foreach (var kv in p ?? new Dictionary<string, object>(StringComparer.Ordinal))
            {
                double v = Num(kv.Value, double.NaN);
                if (!Fin(v)) continue;
                switch (kv.Key)
                {
                    case "magic_resist_penetrate_fixed": Add("resIgnoreFlat", v); break;
                    case "magic_resist_penetrate": Add("resIgnorePct", v); break;
                    case "def_penetrate": Add("defIgnorePct", v); break;
                    case "def_penetrate_fixed": Add("defIgnoreFlat", v); break;
                    case "atk": directAtk += v; break;
                    case "def": directDef += v; break;
                    case "max_hp": directHp += v; break;
                    case "attack_speed": Add("aspd", Math.Abs(v) < 1 ? v * 100 : v); break;
                    case "damage_scale": Mul("dmgDealtMul", v); break;
                    default: break;
                }
            }
            return ContentSupport.DirectMods(directAtk, directDef, directHp, extra);
        }

        static readonly Dictionary<string, string> ENEMY_MUL = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["atk"] = "atkMul", ["def"] = "defMul", ["max_hp"] = "hpMul", ["magic_resistance"] = "resMul", ["move_speed"] = "moveMul",
        };

        static readonly Dictionary<string, string> ENEMY_ADD = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["atk"] = "atkFlat", ["def"] = "defFlat", ["max_hp"] = "hpFlat", ["magic_resistance"] = "resFlat",
            ["move_speed"] = "moveFlat", ["attack_speed"] = "aspd",
        };

        /// <summary>enemy_attribute_mul / _add 黑板的敌人修正。</summary>
        public static Dictionary<string, object> EnemyModsOf(Dictionary<string, object> p, bool isMul)
        {
            var mods = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in p ?? new Dictionary<string, object>(StringComparer.Ordinal))
            {
                double v = Num(kv.Value, double.NaN);
                if (!Fin(v)) continue;
                if (isMul)
                {
                    if (kv.Key == "attack_speed")
                    {
                        if (v != 1) mods["aspd"] = Num(mods.TryGetValue("aspd", out var av) ? av : null) + (v - 1) * 100;
                        continue;
                    }
                    if (ENEMY_MUL.TryGetValue(kv.Key, out var mk) && v > 0 && v != 1)
                        mods[mk] = (mods.TryGetValue(mk, out var mv) ? Num(mv, 1) : 1) * v;
                }
                else if (ENEMY_ADD.TryGetValue(kv.Key, out var ak) && v != 0)
                {
                    mods[ak] = (mods.TryGetValue(ak, out var av2) ? Num(av2) : 0) + v;
                }
            }
            return mods;
        }

        public sealed class EnemyMod
        {
            public string rank;
            public Dictionary<string, object> mods;
            public string key;
        }

        public sealed class Plan
        {
            public string effectId;
            public string key;
            public Gate gate = new Gate();
            public double heal;
            public Dictionary<string, object> flawless;
            public Dictionary<string, object> opMods;
            public List<EnemyMod> enemy = new List<EnemyMod>();
        }

        /// <summary>一张卡 EffectRef 的战斗计划；没有战斗内容时 null。</summary>
        public static Plan BattlePlanOf(Battle b, Dictionary<string, object> reference)
        {
            string effectId = reference != null && G(O(reference, "data"), "effectId") is string eid && eid.Length > 0
                ? eid
                : reference != null && G(reference, "key") is string rk && rk.StartsWith("choice:", StringComparison.Ordinal)
                    ? rk.Substring(7) : null;
            if (effectId == null) return null;
            var eff = b.data.RawEffect(effectId);
            if (eff == null || !(G(eff, "buffs") is List<object>)) return null;
            // buff key：ref id（choice:<effectId>#<n>，每次选择唯一）—— 每张卡一个 buff，重复选择叠加
            string id = Convert.ToString(G(reference, "id"), System.Globalization.CultureInfo.InvariantCulture) ?? "";
            string key = id.StartsWith("choice:" + effectId + "#", StringComparison.Ordinal)
                ? id : "choice:" + effectId + "#" + id;
            var plan = new Plan { effectId = effectId, key = key, gate = GateOf(eff) };
            void MergeOp(Dictionary<string, object> mods)
            {
                if (mods == null || mods.Count == 0) return;
                plan.opMods = plan.opMods ?? new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv in mods)
                {
                    string k = kv.Key;
                    if (k.EndsWith("Mul", StringComparison.Ordinal))
                        plan.opMods[k] = (plan.opMods.TryGetValue(k, out var mv) ? Num(mv, 1) : 1) * Num(kv.Value);
                    else plan.opMods[k] = (plan.opMods.TryGetValue(k, out var av) ? Num(av) : 0) + Num(kv.Value);
                }
            }
            foreach (var bf in ContentSupport.BuffsOf(eff))
            {
                string bkey = Convert.ToString(G(bf, "key"));
                string bbKey = Convert.ToString(G(bf, "bbKey"));
                if (string.IsNullOrEmpty(bkey) || PREP_KEYS.Contains(bkey) || GATE_KEYS.Contains(bkey) || bkey == KEY_MAP) continue;
                var p = O(bf, "p") ?? new Dictionary<string, object>(StringComparer.Ordinal);
                if (bkey == "env_gbuff_new" || bkey == "env_gbuff_new_with_verify")
                {
                    if (bbKey == RUNE_HEAL) plan.heal += Math.Max(0, Num(G(p, "value"), 0));
                    else if (bbKey == RUNE_FLAWLESS) plan.flawless = OpModsOf(KitShared.M("atk", G(p, "atk"), "def", G(p, "def")));
                    else MergeOp(OpModsOf(p));
                }
                else if (bkey == "char_respawntime_mul")
                {
                    double s = Num(G(p, "scale"), double.NaN);
                    if (Fin(s) && s >= 0) MergeOp(KitShared.M("redeployMul", s));
                }
                else if (bkey == "enemy_attribute_mul" || bkey == "enemy_attribute_add")
                {
                    var mods = EnemyModsOf(p, bkey == "enemy_attribute_mul");
                    string rankRaw = G(p, "enemy_level_type") as string;
                    string rank = !string.IsNullOrEmpty(rankRaw) ? rankRaw.ToUpperInvariant() : null;
                    if (mods.Count > 0) plan.enemy.Add(new EnemyMod { rank = rank, mods = mods, key = key });
                }
            }
            return plan.heal > 0 || plan.flawless != null || plan.opMods != null || plan.enemy.Count > 0 ? plan : null;
        }

        static string RankOf(Unit e)
        {
            object r = G(e?.def, "rank") ?? G(O(e?.def, "raw"), "rank") ?? "NORMAL";
            return Convert.ToString(r, System.Globalization.CultureInfo.InvariantCulture).ToUpperInvariant();
        }

        static bool IsOwnOp(Unit u, object pid)
            => u != null && u.kind == "op" && u.side == "ally" && Equals(u.ownerId, pid);

        /// <summary>本场战斗里这张备战门禁卡是否生效（params.prepOk 优先，contentInfo.handUnits 兜底）。</summary>
        static bool PrepGateOn(PlayerState ps, Dictionary<string, object> reference, Gate gate)
        {
            if (gate.kind != "benchAtLeast" && gate.kind != "benchAtMost") return true;
            var p = O(reference, "params");
            if (G(p, "prepOk") is bool ok) return ok;
            var ci = ps?.input != null ? O(ps.input, "contentInfo") : null;
            object handUnits = G(ci, "handUnits") is double hn && Fin(hn) ? hn : null;
            return handUnits == null ? false : BenchGate(gate, Num(handUnits));
        }

        /// <summary>同一行上该玩家已部署干员的最大数量（倒地干员不算）。</summary>
        static int MaxRowOps(Battle b, object pid)
        {
            var rows = new Dictionary<int, int>();
            foreach (var u in b.allyUnits)
                if (IsOwnOp(u, pid) && u.alive && u.deployed)
                    rows[u.tileR] = (rows.TryGetValue(u.tileR, out var n) ? n : 0) + 1;
            int best = 0;
            foreach (var n in rows.Values) best = Math.Max(best, n);
            return best;
        }

        sealed class Card
        {
            public object pid;
            public Dictionary<string, object> reference;
            public Plan plan;
            public bool rowOk;
        }

        public static void Install(Battle b)
        {
            var cards = new List<Card>();
            foreach (var ps in b.players ?? new List<PlayerState>())
            {
                foreach (var rv in ps.playerEffects ?? new List<object>())
                {
                    var reference = rv as Dictionary<string, object>;
                    if (reference == null || !(G(reference, "key") is string key) || !key.StartsWith("choice:", StringComparison.Ordinal)) continue;
                    var plan = BattlePlanOf(b, reference);
                    if (plan == null || !PrepGateOn(ps, reference, plan.gate)) continue;
                    cards.Add(new Card { pid = ps.playerId, reference = reference, plan = plan });
                }
            }
            if (cards.Count == 0) return;

            var heal = new Dictionary<string, double>(StringComparer.Ordinal);     // pid → 每次伤害的自愈量
            var flawless = new Dictionary<string, List<KeyValuePair<string, Dictionary<string, object>>>>(StringComparer.Ordinal);
            var enemy = new Dictionary<string, List<EnemyMod>>(StringComparer.Ordinal);
            var opCards = new List<Card>();

            void Enable(Card c)
            {
                string pid = Convert.ToString(c.pid, System.Globalization.CultureInfo.InvariantCulture) ?? "";
                if (c.plan.heal > 0) heal[pid] = (heal.TryGetValue(pid, out var hv) ? hv : 0) + c.plan.heal;
                if (c.plan.flawless != null && c.plan.flawless.Count > 0)
                {
                    if (!flawless.TryGetValue(pid, out var fl)) { fl = new List<KeyValuePair<string, Dictionary<string, object>>>(); flawless[pid] = fl; }
                    fl.Add(new KeyValuePair<string, Dictionary<string, object>>(c.plan.key, c.plan.flawless));
                }
                if (c.plan.enemy.Count > 0)
                {
                    if (!enemy.TryGetValue(pid, out var el)) { el = new List<EnemyMod>(); enemy[pid] = el; }
                    el.AddRange(c.plan.enemy);
                }
                if (c.plan.opMods != null) opCards.Add(c);
            }

            // 征召的同行判定要用开战时的棋盘；其余卡从第一个 tick 起生效
            var late = cards.Where(c => c.plan.gate.kind == "sameRow").ToList();
            foreach (var c in cards) if (c.plan.gate.kind != "sameRow") Enable(c);
            bool wantsHeal = cards.Any(c => c.plan.heal > 0);
            bool wantsFlawless = cards.Any(c => c.plan.flawless != null);

            // 无瑕：满血干员持有（受伤时检查，每 tick 也同步治疗 / 再部署 / 上限变化）
            void SyncFlawless(Unit u)
            {
                if (u == null || u.kind != "op" || u.side != "ally") return;
                if (!flawless.TryGetValue(Convert.ToString(u.ownerId, System.Globalization.CultureInfo.InvariantCulture) ?? "", out var list)) return;
                bool full = u.alive && u.deployed && u.hp >= u.s.maxHp - 1e-6;
                foreach (var f in list)
                {
                    bool has = u.FindBuff(f.Key) != null;
                    if (full && !has) b.AddBuff(u, KitShared.M("key", f.Key, "mods", f.Value));
                    else if (!full && has) b.RemoveBuff(u, f.Key);
                }
            }

            b.On("battleStart", (_, __) =>
            {
                foreach (var c in late)
                {
                    c.rowOk = MaxRowOps(b, c.pid) >= c.plan.gate.count;
                    if (c.rowOk) Enable(c);
                }
                foreach (var c in opCards)
                    foreach (var u in b.allyUnits)
                        if (IsOwnOp(u, c.pid)) ContentSupport.PassiveBuff(b, u, c.plan.key, c.plan.opMods);
                if (flawless.Count > 0) foreach (var u in b.allyUnits) SyncFlawless(u);
            }, -10);

            if (wantsHeal || wantsFlawless)
            {
                b.On("damaged", (ctx, _) =>
                {
                    var dc = (DamagedCtx)ctx;
                    var t = dc.target;
                    if (t == null || t.side != "ally" || (t.kind != "op" && t.kind != "token")) return;
                    // 自愈：己方单位受到的每次伤害（不含流失、元素损伤充能、禁疗）
                    string pid = Convert.ToString(t.ownerId, System.Globalization.CultureInfo.InvariantCulture) ?? "";
                    double amt = heal.TryGetValue(pid, out var hv) ? hv : 0;
                    if (amt > 0 && dc.amount > 0 && dc.type != "element" && !Damage.IsHpLoss(dc.dmg)
                        && t.alive && t.deployed && t.hp > 0 && !(t.s.flags.TryGetValue("noHeal", out var nh) && nh))
                        b.Heal(null, t, amt, new HealOpts { self = true });
                    if (flawless.Count > 0 && t.kind == "op") SyncFlawless(t);
                });
            }
            if (wantsFlawless)
            {
                b.On("tick", (_, __) =>
                {
                    if (flawless.Count == 0) return;
                    foreach (var u in b.allyUnits)
                        if (u.kind == "op" && flawless.ContainsKey(Convert.ToString(u.ownerId, System.Globalization.CultureInfo.InvariantCulture) ?? ""))
                            SyncFlawless(u);
                });
            }

            // 敌人减益：该玩家半场（ownerId）里对应等阶的敌人在出生时获得
            if (cards.Any(c => c.plan.enemy.Count > 0))
            {
                b.On("enemySpawn", (ctx, _) =>
                {
                    var e = G(ctx, "enemy") as Unit;
                    if (e == null || !e.alive || enemy.Count == 0) return;
                    object pid = e.ownerId ?? (b.players.Count == 1 ? b.players[0].playerId : null);
                    string pidKey = Convert.ToString(pid, System.Globalization.CultureInfo.InvariantCulture) ?? "";
                    if (!enemy.TryGetValue(pidKey, out var list)) return;
                    string rank = RankOf(e);
                    foreach (var d in list)
                        if (d.rank == null || d.rank == rank)
                            b.AddBuff(e, KitShared.M("key", d.key, "mods", d.mods, "persist", true));
                });
            }
        }

        // =============================================================================================================
        // 备战侧（choices.js registerMeta）：悬赏 / 道具 / 战术决策

        /// <summary>一次机变卡 handler 的 ctx（比赛层提供）。</summary>
        public interface IChoiceMetaCtx
        {
            Dictionary<string, object> data { get; }
            /// <summary>`{ kind, ref }`：本次派发的来源。</summary>
            Dictionary<string, object> source { get; }
            double round { get; }
            Dictionary<string, object> Enemy(string key);
            Dictionary<string, object> Item(string id);
            Dictionary<string, object> Effect(string id);
            List<object> Hand();
            List<object> Temp();
            void AddBounty(Dictionary<string, object> spec);
            void GrantItem(string id, string source);
            object GrantChess(string id, string source);
            string RollChess(string bond, double? maxTier = null);
            Dictionary<string, object> RollPool(string poolId);
            string RollItem(double tier);
            double IncCounter(string key, double n);
            void AddLayers(string bond, double n, bool requireActive, string reason);
            void AddFunds(double n, string reason);
            void GrantFreeRefresh(double n);
            void AddEffect(Dictionary<string, object> effect);
            void SetDeviceActive(string alias, bool on);
            double ShopLevel();
        }

        const double GAIN_COUNT_MAX = 32; // shared/plugins/limits.js PLUGIN_GAIN_COUNT_MAX

        /// <summary>choices.json cards.&lt;family&gt; 里 effect id 对应的卡片记录。</summary>
        public static Dictionary<string, object> CardRecord(Dictionary<string, object> data, string family, string id)
        {
            var list = G(O(O(data, "choices"), "cards"), family) as List<object>;
            if (list == null) return null;
            return list.OfType<Dictionary<string, object>>().FirstOrDefault(c => Convert.ToString(G(c, "effectId")) == id);
        }

        static Dictionary<string, object> EffectOf(IChoiceMetaCtx ctx, string id)
            => (G(O(ctx.data, "effects"), id) as Dictionary<string, object>) ?? ctx.Effect(id);

        /// <summary>手牌区当前张数（普通 + 临时槽；干员 / 道具 / 召唤叠层都算）。</summary>
        static double BenchCount(IChoiceMetaCtx ctx)
            => ctx.Hand().Count(x => Json.Truthy(x)) + ctx.Temp().Count(x => Json.Truthy(x));

        static string RefIdFor(IChoiceMetaCtx ctx, string effectId)
            => "choice:" + effectId + "#" + Convert.ToString(ctx.IncCounter("choices:refSeq", 1), System.Globalization.CultureInfo.InvariantCulture);

        public static readonly Dictionary<string, object> BOUNTY_HANDLER = KitShared.M(
            "onChoicePick", (Action<IChoiceMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
            {
                if (Convert.ToString(G(ctx.source, "kind")) != "choice" || ev == null || G(ev, "card") == null
                    || Json.Truthy(G(ev, "forTeammate"))) return;
                string id = Convert.ToString(G(G(ev, "card"), "id"));
                var card = CardRecord(ctx.data, "bounty", id);
                var spec = BountyOf(EffectOf(ctx, id), card) ?? card;
                if (spec == null || ctx.Enemy(Convert.ToString(G(spec, "enemyKey"))) == null) return;
                ctx.AddBounty(spec);
            }));

        public static readonly Dictionary<string, object> ITEM_HANDLER = KitShared.M(
            "onChoicePick", (Action<IChoiceMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
            {
                if (Convert.ToString(G(ctx.source, "kind")) != "choice" || ev == null || G(ev, "card") == null
                    || Json.Truthy(G(ev, "forTeammate"))) return;
                string id = Convert.ToString(G(G(ev, "card"), "id"));
                if (ctx.Item(id) == null) return;
                ctx.GrantItem(id, "choice");
            }));

        public static readonly Dictionary<string, object> TACTIC_HANDLER = KitShared.M(
            "onChoicePick", (Action<IChoiceMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
            {
                if (Convert.ToString(G(ctx.source, "kind")) != "choice" || ev == null || G(ev, "card") == null) return;
                ApplyTactic(ctx, ev);
            }),
            "onPrepEnd", (Action<IChoiceMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
            {
                if (Convert.ToString(G(ctx.source, "kind")) != "effect" || G(ctx.source, "ref") == null) return;
                var refd = O(ctx.source, "ref");
                string effectId = G(O(refd, "data"), "effectId") as string
                                  ?? System.Text.RegularExpressions.Regex.Replace(Convert.ToString(G(refd, "key")) ?? "", "^choice:", "");
                var gate = GateOf(EffectOf(ctx, effectId));
                if (gate.kind != "benchAtLeast" && gate.kind != "benchAtMost") return;
                double n = BenchCount(ctx);
                var prms = new Dictionary<string, object>(O(refd, "params") ?? new Dictionary<string, object>(StringComparer.Ordinal),
                    StringComparer.Ordinal)
                {
                    ["prepOk"] = BenchGate(gate, n),
                    ["bench"] = n,
                };
                ctx.AddEffect(KitShared.M("id", G(refd, "id"), "params", prms));
            }));

        /// <summary>战术决策：选中时落效果（Prep 键当场结算，其余写成战斗 EffectRef）。</summary>
        public static void ApplyTactic(IChoiceMetaCtx ctx, Dictionary<string, object> ev)
        {
            string id = Convert.ToString(G(G(ev, "card"), "id"));
            var eff = EffectOf(ctx, id);
            if (eff == null || !(G(eff, "buffs") is List<object>)) return;
            var card = CardRecord(ctx.data, "tactic", id);
            bool team = Json.Truthy(card != null ? G(card, "team") : G(G(ev, "card"), "team"));
            object name = G(eff, "name") ?? G(G(ev, "card"), "name") ?? id;
            object desc = G(eff, "desc") ?? G(G(ev, "card"), "desc") ?? "";
            string iconKind = team ? "team" : "choice";
            object iconId = Json.Truthy(G(eff, "decoIconId")) ? G(eff, "decoIconId") : id;
            var dataObj = KitShared.M(
                "effectId", id,
                "tacticKind", card != null ? G(card, "kind") : G(G(ev, "card"), "tacticKind"),
                "team", team, "round", ctx.round);

            foreach (var bf in ContentSupport.BuffsOf(eff))
            {
                string key = Convert.ToString(G(bf, "key"));
                var p = O(bf, "p") ?? new Dictionary<string, object>(StringComparer.Ordinal);
                double count = Math.Max(0, Int(G(p, "count"), 1));
                switch (key)
                {
                    case KEY_GAIN_EQUIP:
                    {
                        double gain = Math.Min(GAIN_COUNT_MAX, count);
                        for (int i = 0; i < gain; i++)
                        {
                            var r = G(p, "pool") is string poolId ? ctx.RollPool(poolId) : null;
                            string itemId = r != null && Convert.ToString(G(r, "kind")) == "item"
                                ? Convert.ToString(G(r, "id")) : ctx.RollItem(1);
                            if (!string.IsNullOrEmpty(itemId)) ctx.GrantItem(itemId, "choice");
                        }
                        break;
                    }
                    case KEY_ADD_LAYER:
                    {
                        foreach (var bondId in (Convert.ToString(G(p, "bond_list")) ?? "").Split(',')
                                     .Select(s => s.Trim()).Where(s => s.Length > 0))
                            ctx.AddLayers(bondId, count, false, "choice");
                        break;
                    }
                    case KEY_GAIN_COIN:
                        ctx.AddFunds(count, "choice");
                        break;
                    case KEY_FREE_REFRESH:
                        ctx.GrantFreeRefresh(count);
                        break;
                    case KEY_GOLDEN_ITEM:
                        if (count > 0)
                            ctx.AddEffect(KitShared.M(
                                "id", RefIdFor(ctx, id), "key", BUILTIN_REFS["goldenItem"], "name", name, "desc", desc,
                                "iconKind", iconKind, "iconId", iconId, "counter", count, "battle", false,
                                "params", KitShared.M("count", count), "data", dataObj));
                        break;
                    case KEY_ELITE_CHESS:
                        if (count > 0)
                            ctx.AddEffect(KitShared.M(
                                "id", RefIdFor(ctx, id), "key", BUILTIN_REFS["eliteChess"], "name", name, "desc", desc,
                                "iconKind", iconKind, "iconId", iconId, "counter", count, "battle", false,
                                "params", KitShared.M("count", count), "data", dataObj));
                        break;
                    case KEY_BOND_CHESS:
                    {
                        string bond = G(p, "bond") as string;
                        if (bond == null) break;
                        double gain = Math.Min(GAIN_COUNT_MAX, count);
                        for (int i = 0; i < gain; i++)
                        {
                            string chessId = ctx.RollChess(bond, Math.Max(1, ctx.ShopLevel())) ?? ctx.RollChess(bond);
                            if (!string.IsNullOrEmpty(chessId)) ctx.GrantChess(chessId, "choice");
                        }
                        break;
                    }
                }
            }

            var aliases = MapAliases(eff);
            foreach (var kv in aliases) ctx.SetDeviceActive(kv.Key, kv.Value != 0);
            if (aliases.Count > 0 || HasBattlePart(eff))
            {
                var gate = GateOf(eff);
                var prms = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv in aliases) prms[kv.Key] = kv.Value;
                if (gate.kind == "benchAtLeast" || gate.kind == "benchAtMost")
                    prms["prepOk"] = BenchGate(gate, BenchCount(ctx));
                ctx.AddEffect(KitShared.M(
                    "id", RefIdFor(ctx, id), "key", "choice:" + id, "name", name, "desc", desc,
                    "iconKind", iconKind, "iconId", iconId, "battle", true, "params", prms, "data", dataObj));
            }
        }

        public static void RegisterMeta(MetaRegistry registry, Dictionary<string, object> data)
        {
            var ids = ChoiceCardIds(data);
            foreach (var id in (List<object>)ids["bounty"]) registry.Choice(Convert.ToString(id), BOUNTY_HANDLER);
            foreach (var id in (List<object>)ids["tactic"]) registry.Choice(Convert.ToString(id), TACTIC_HANDLER);
            foreach (var id in (List<object>)ids["items"]) registry.Choice(Convert.ToString(id), ITEM_HANDLER);
        }
    }
}
