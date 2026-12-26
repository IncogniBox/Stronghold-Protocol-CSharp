// Stronghold.Sim / Content/StardustTraits/StardustTraits.cs
//
// 「规程·序列Ⅰ（重返星尘）」新增干员的文档特质（战斗中那一批）。
// 只按 charId 生效；官方版本没有这些棋子，因此不会影响原版对局。
//
// 已实现：
//   黑 char_340_shwaz      开技能 → 周围四格干员已激活盟约 +2/+4（同一盟约每回合 8/16）
//   刻俄柏 char_2013_cerber 击杀 → 崩解 +2/+4、精准 +1/+2（每场 16/32、8/16）
//   泥岩 char_311_mudrok   崩解每 3 层，生命上限与攻击力 +1%/2%
//   予愿安洁莉娜 char_1015_aglna2 叙拉古+雷姆必拓每 100 层，攻击追加 50%/100% 伤害
//   维什戴尔 char_1035_wisdel 部署时复制身前一格干员的第一/全部盟约（不改激活状态）
//   寒芒克洛丝 char_1021_kroos2 造成的物理/法术伤害转为目标防御与法抗中更弱点的一种
//   莱伊 char_4117_ray 复制身前一格“战斗中”特质（InstallRay）
//   谬因 char_4229_aphris 哥伦比亚每 10/5 层，装备效果 +1%（InstallItems）
//   白金 char_204_platnm 战斗开始时获得身前一格【卡西米尔】干员（精锐任意干员）的附加盟约（改变激活状态）
//   锡兰 char_348_ceylon 开技能 → 自身与身前一格哥伦比亚干员盟约 +2/+4（每回合 4/8）
//   焰影苇草 char_1020_reed2 任意塔拉干员击杀 → 该干员已激活盟约 +3/+6（每名塔拉干员每场 12/24 层）
//   死芒 char_450_necras 塔拉每 4/2 层攻击力 +1%；焰影苇草在场时维多利亚每 4/2 层伤害 +0.5%
//   珊比的特质是备战侧“售出时”触发，见 StardustBondsMeta
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class StardustTraits
    {
        const string SHWAZ = "char_340_shwaz";
        const string CERBER = "char_2013_cerber";
        const string AGLNA2 = "char_1015_aglna2";
        const string WISDEL = "char_1035_wisdel";
        const string RAY = "char_4117_ray";
        const string APHRIS = "char_4229_aphris";
        const string KROOS2 = "char_1021_kroos2";
        const string FROSTL = "char_193_frostl";
        const string CUTTER = "char_301_cutter";
        const string CTRAIL = "char_4165_ctrail";
        const string ASTESI = "char_274_astesi";
        const string CEYLON = "char_348_ceylon";
        const string KAFKA = "char_214_kafka";
        const string VULCAN = "char_163_hpsts";
        const string MORTIS = "char_4183_mortis";
        const string OBLVNS = "char_4182_oblvns";
        const string MUDROK = "char_311_mudrok";
        const string AMIYA3 = "char_1037_amiya3";
        const string REED2 = "char_1020_reed2";
        const string NECRAS = "char_450_necras";
        const string HSGMA2 = "char_1044_hsgma2";
        const string CHEN3 = "char_1050_chen3";
        const string PHILAE = "char_4148_philae";
        const string GVIAL2 = "char_1026_gvial2";
        const string GUMMY = "char_196_sunbr";
        const string ZAOLU = "char_197_poca";
        const string CROSLY = "char_1502_crosly";
        const string IRIS = "char_338_iris";
        const string AURORA = "char_422_aurora";
        const string SKADI2 = "char_1012_skadi2";
        const string MIZUKI = "char_437_mizuki";
        const string ULPIA = "char_4145_ulpia";
        const string YATO2 = "char_1029_yato2";
        const string BENA = "char_369_bena";
        const string CQBW = "char_113_cqbw";
        const string DEMKNI = "char_202_demkni";
        const string TALULAH = "char_4247_oxi";
        const string HARUKA = "char_4202_haruka";
        const string INES = "char_4087_ines";
        const string PHENXI = "char_300_phenxi";
        const string PLATNM = "char_204_platnm";
        const string GRACEB = "char_4187_graceb";
        const string MANTRA = "char_4204_mantra";
        const string PHATM2 = "char_1042_phatm2";

        const string TAG_AGLNA2 = "trait:stardust:aglna2";

        static object G(object o, string k) => KitShared.Get(o, k);
        static double Num(object v, double d = 0) => KitShared.Num(v, d);
        static string Str(object v) => Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture);

        static bool Mine(Unit u, string charId)
            => u != null && u.kind == "op" && Equals(Str(G(u.def, "charId")), charId);

        static bool Elite(Unit u) => ContentSupport.IsElite(u);

        static Dictionary<string, object> Store(Battle b)
            => ContentSupport.BattleStore(b, "stardust:traits", () => new Dictionary<string, object>(StringComparer.Ordinal))
                as Dictionary<string, object>;

        static int Awarded(Dictionary<string, object> st, string key)
            => st != null && st.TryGetValue(key, out var v) && v is double d ? (int)d : 0;

        static void SetAwarded(Dictionary<string, object> st, string key, int n)
        {
            if (st != null) st[key] = (double)n;
        }

        public static void Install(Battle b)
        {
            if (b == null || b.allyUnits == null || !StardustBonds.IsStardust(b)) return;
            foreach (var u in b.allyUnits.ToList())
            {
                string charId = Str(G(u.def, "charId"));
                if (charId == RAY) { InstallRay(b, u); continue; }
                if (TRAITS.TryGetValue(charId, out var fn)) fn(b, u);
            }
        }

        static readonly Dictionary<string, Action<Battle, Unit>> TRAITS =
            new Dictionary<string, Action<Battle, Unit>>(StringComparer.Ordinal)
            {
                [SHWAZ] = InstallShwaz,
                [CERBER] = InstallCerber,
                [AGLNA2] = InstallAglna2,
                [WISDEL] = InstallWisdel,
                [CUTTER] = InstallCutter,
                [CTRAIL] = InstallCtrail,
                [ASTESI] = InstallAstesi,
                [CEYLON] = InstallCeylon,
                [KAFKA] = InstallKafka,
                [VULCAN] = InstallVulcan,
                [MORTIS] = InstallMortis,
                [OBLVNS] = InstallOblvns,
                [MUDROK] = InstallMudrok,
                [AMIYA3] = InstallAmiya3,
                [KROOS2] = InstallKroos2,
                [REED2] = InstallReed2Tara,
                [NECRAS] = InstallNecrasTara,
                [HSGMA2] = InstallHsgma2Yan,
                [CHEN3] = InstallChen3Yan,
                [PHILAE] = InstallPhilae,
                [GVIAL2] = InstallGvial2,
                [IRIS] = InstallIris,
                [AURORA] = InstallAurora,
                [SKADI2] = InstallSkadi2,
                [MIZUKI] = InstallMizuki,
                [ULPIA] = InstallUlpia,
                [GUMMY] = InstallGummy,
                [ZAOLU] = InstallZaolu,
                [CROSLY] = InstallCrosly,
                [YATO2] = InstallYato2,
                [BENA] = InstallBena,
                [CQBW] = InstallW,
                [DEMKNI] = InstallSaria,
                [TALULAH] = InstallTalulah,
                [HARUKA] = InstallHaruka,
                [INES] = InstallInes,
                [PHENXI] = InstallPhenxi,
                [PLATNM] = InstallPlatnm,
                [GRACEB] = InstallGraceb,
                [MANTRA] = InstallMantra,
                [PHATM2] = InstallPhatm2,
            };

        /// <summary>给这名干员自己的已激活盟约加层（战斗内临时层）。</summary>
        static void AddOwnActive(Battle b, Unit u, int n, string reason, double capTimes)
        {
            if (!(n > 0)) return;
            var st = Store(b);
            string ck = "own:" + u.id;
            int used = Awarded(st, ck);
            if (capTimes > 0 && used >= capTimes) return;
            int add = capTimes > 0 ? Math.Min(n, (int)capTimes - used) : n;
            if (add <= 0) return;
            if (capTimes > 0) SetAwarded(st, ck, used + add);
            var ps = b.GetPlayer(u.ownerId);
            if (ps?.bonds == null) return;
            foreach (var kv in ps.bonds)
            {
                var rec = kv.Value as Dictionary<string, object>;
                if (rec == null || !Json.Truthy(G(rec, "active"))) continue;
                b.AddLayers(u.ownerId, kv.Key, add, reason, KitShared.M("source", u));
            }
        }

        /// <summary>范围内友军各自的已激活盟约加层（每名友军最多 capTimes 次）。</summary>
        static void AddAroundActive(Battle b, Unit u, IEnumerable<int[]> offsets, int n, string reason, double capTimes)
        {
            var st = Store(b);
            foreach (var ally in ContentSupport.AlliesAround(b, u, offsets))
            {
                if (ally.kind != "op") continue;
                string ck = "around:" + u.id + ":" + ally.id;
                int used = Awarded(st, ck);
                if (capTimes > 0 && used >= capTimes) continue;
                if (capTimes > 0) SetAwarded(st, ck, used + 1);
                var ps = b.GetPlayer(ally.ownerId);
                if (ps?.bonds == null) continue;
                foreach (var kv in ps.bonds)
                {
                    var rec = kv.Value as Dictionary<string, object>;
                    if (rec == null || !Json.Truthy(G(rec, "active"))) continue;
                    b.AddLayers(ally.ownerId, kv.Key, n, reason, KitShared.M("source", u));
                }
            }
        }

        // ---- 浊心斯卡蒂：开启技能时击倒攻击范围内未开启技能的【阿戈尔】干员并重新部署，每击倒一名【阿戈尔】+4/+8（每回合 20/40） ----
        static void InstallSkadi2(Battle b, Unit u)
        {
            b.On("skillStart", (ctx, _) =>
            {
                if (!(G(ctx, "unit") is Unit x) || !ReferenceEquals(x, u)) return;
                if (!u.alive || !u.deployed) return;
                int n = Elite(u) ? 8 : 4;
                int cap = Elite(u) ? 40 : 20;
                var st = Store(b);
                string key = "skadi2:" + u.id;
                int got = Awarded(st, key);
                if (got >= cap) return;
                var targets = new List<Unit>();
                foreach (var a in b.allyUnits)
                {
                    if (a == null || a.kind != "op" || a.side != "ally" || !Equals(a.ownerId, u.ownerId)) continue;
                    if (ReferenceEquals(a, u) || !ContentSupport.OnField(a)) continue;
                    if (!ContentSupport.InRange(u, a)) continue;
                    if (!ContentSupport.UnitBonds(b, a).Contains("egirShip")) continue;
                    if (a.skill != null && a.skill.active) continue;
                    targets.Add(a);
                }
                int killed = 0;
                foreach (var a in targets)
                {
                    b.Kill(a);
                    if (!a.alive && !a.removed)
                    {
                        killed++;
                        b.Redeploy(a, true);
                    }
                }
                if (killed <= 0) return;
                if (!ContentSupport.BondActive(b, u.ownerId, "egirShip")) return;
                int add = Math.Min(n * killed, cap - got);
                if (add <= 0) return;
                double real = b.AddLayers(u.ownerId, "egirShip", add, "trait:skadi2", KitShared.M("source", u));
                if (real > 0) SetAwarded(st, key, got + add);
            }, 0, u);
        }

        // ---- 水月：自身及身前一格干员受到伤害时已激活【阿戈尔】【东】+2/+4（每场 12/24） ----
        static void InstallMizuki(Battle b, Unit u)
        {
            b.On("damaged", (ctx, _) =>
            {
                var c = ctx as DamagedCtx;
                if (c == null || c.target == null || !(c.amount > 0)) return;
                if (!ContentSupport.OnField(u)) return;
                bool hit = ReferenceEquals(c.target, u);
                if (!hit)
                {
                    var front = ContentSupport.FrontTile(u, 1);
                    var ally = b.UnitAt(front.r, front.c);
                    hit = ally != null && ally.kind == "op" && ReferenceEquals(c.target, ally);
                }
                if (!hit) return;
                if (b.GetPlayer(u.ownerId)?.bonds == null) return;
                int n = Elite(u) ? 4 : 2;
                int cap = Elite(u) ? 24 : 12;
                var st = Store(b);
                foreach (var bondId in new[] { "egirShip", StardustBonds.HIGASHI })
                {
                    if (!ContentSupport.BondActive(b, u.ownerId, bondId)) continue;
                    string ck = "mizuki:" + u.id + ":" + bondId;
                    int got = Awarded(st, ck);
                    if (got >= cap) continue;
                    int add = Math.Min(n, cap - got);
                    double real = b.AddLayers(u.ownerId, bondId, add, "trait:mizuki", KitShared.M("source", u));
                    if (real > 0) SetAwarded(st, ck, got + (int)real);
                }
            }, 0, u);
        }

        // ---- 乌尔比安：部署时使全场【深海猎人】【阿戈尔】干员回复 10/20 点技力 ----
        static void InstallUlpia(Battle b, Unit u)
        {
            b.On("deploy", (ctx, _) =>
            {
                if (!(G(ctx, "unit") is Unit x) || !ReferenceEquals(x, u)) return;
                if (!ContentSupport.OnField(u)) return;
                double sp = Elite(u) ? 20 : 10;
                foreach (var a in b.allyUnits)
                {
                    if (a == null || a.kind != "op" || a.side != "ally" || !Equals(a.ownerId, u.ownerId)) continue;
                    if (!ContentSupport.OnField(a)) continue;
                    var ab = ContentSupport.UnitBonds(b, a);
                    if (!ab.Contains("egirShip") && !ab.Contains("deepseaShip")) continue;
                    if (a.skill != null && !a.skill.noSkill) a.skill.GainSp(sp, "trait:ulpia");
                }
            }, 0, u);
        }

        // ---- 极光：攻击命中寒冷/冻结目标 → 目标及周围四格敌人陷入 3/6 秒寒冷 ----
        static void InstallAurora(Battle b, Unit u)
        {
            b.On("hit", (ctx, _) =>
            {
                var hc = ctx as HitCtx;
                if (hc == null || hc.source == null || hc.target == null) return;
                if (!ReferenceEquals(hc.source, u)) return;
                if (hc.dmg == null || !hc.dmg.isAttack) return;
                var t = hc.target;
                if (t.side != "enemy" || !t.alive) return;
                if (!t.hasFlag("cold") && !t.hasFlag("freeze")) return;
                double dur = Elite(u) ? 6 : 3;
                void Apply(Unit e)
                {
                    if (e == null || e.side != "enemy" || !e.alive) return;
                    b.ApplyStatus(e, "cold", new StatusOpts { duration = dur, source = u });
                }
                Apply(t);
                foreach (var off in ContentSupport.N4)
                {
                    var e = b.UnitAt(t.tileR + off[0], t.tileC + off[1]);
                    if (e != null && !ReferenceEquals(e, t)) Apply(e);
                }
            }, 0, u);
        }

        // ---- 爱丽丝：战斗开始时身后一名干员获得特质「攻击命中沉睡敌人时自身已激活盟约 +1/+2（每回合 5/10）」 ----
        static void InstallIris(Battle b, Unit u)
        {
            Unit ally = null;
            b.On("battleStart", (_, __) =>
            {
                if (u == null || !u.alive) return;
                var behind = ContentSupport.FrontTile(u, -1);
                var a = b.UnitAt(behind.r, behind.c);
                if (a != null && a.kind == "op" && a.side == "ally" && a.alive) ally = a;
            }, 0, u);
            b.On("hit", (ctx, _) =>
            {
                if (ally == null) return;
                var hc = ctx as HitCtx;
                if (hc == null || hc.source == null || hc.target == null) return;
                if (!ReferenceEquals(hc.source, ally)) return;
                if (hc.dmg == null || !hc.dmg.isAttack) return;
                if (hc.target.side != "enemy" || !hc.target.alive) return;
                if (hc.target.FindBuff("sleep") == null) return;
                int n = Elite(u) ? 2 : 1;
                int cap = Elite(u) ? 10 : 5;
                var st = Store(b);
                string key = "iris:" + u.id + ":" + ally.id;
                int got = Awarded(st, key);
                if (got >= cap) return;
                int add = Math.Min(n, cap - got);
                if (add <= 0) return;
                var ps = b.GetPlayer(ally.ownerId);
                if (ps?.bonds == null) return;
                double real = 0;
                foreach (var kv in ps.bonds)
                {
                    var rec = kv.Value as Dictionary<string, object>;
                    if (rec == null || !Json.Truthy(G(rec, "active"))) continue;
                    real = Math.Max(real, b.AddLayers(ally.ownerId, kv.Key, add, "trait:iris",
                        KitShared.M("source", u)));
                }
                if (real > 0) SetAwarded(st, key, got + add);
            }, 0, u);
        }

        // ---- 刻刀：每次开启技能使已激活的【哥伦比亚】【迅捷】+1/+2（每回合至多 2/4） ----
        static void InstallCutter(Battle b, Unit u)
        {
            b.On("skillStart", (ctx, _) =>
            {
                if (!(G(ctx, "unit") is Unit x) || !ReferenceEquals(x, u)) return;
                if (!u.alive || !u.deployed) return;
                int n = Elite(u) ? 2 : 1;
                int cap = Elite(u) ? 4 : 2;
                var st = Store(b);
                string key = "cutter:" + u.id;
                int got = Awarded(st, key);
                if (got >= cap) return;
                int add = Math.Min(n, cap - got);
                bool any = false;
                if (ContentSupport.BondActive(b, u.ownerId, StardustBonds.COLUMBIA))
                    any |= b.AddLayers(u.ownerId, StardustBonds.COLUMBIA, add, "trait:cutter", KitShared.M("source", u)) > 0;
                if (ContentSupport.BondActive(b, u.ownerId, "swiftShip"))
                    any |= b.AddLayers(u.ownerId, "swiftShip", add, "trait:cutter", KitShared.M("source", u)) > 0;
                if (any) SetAwarded(st, key, got + add);
            }, 0, u);
        }

        // ---- 云迹：开启技能时使自身及身前一名干员已激活的盟约 +2/+4（每回合至多 6/12） ----
        static void InstallCtrail(Battle b, Unit u)
        {
            b.On("skillStart", (ctx, _) =>
            {
                if (!(G(ctx, "unit") is Unit x) || !ReferenceEquals(x, u)) return;
                if (!u.alive || !u.deployed) return;
                int n = Elite(u) ? 4 : 2;
                int cap = Elite(u) ? 12 : 6;
                var targets = new List<Unit> { u };
                var front = ContentSupport.FrontTile(u, 1);
                var ally = b.UnitAt(front.Item1, front.Item2);
                if (ally != null && ally.kind == "op" && ally.side == "ally" && Equals(ally.ownerId, u.ownerId)
                    && ContentSupport.OnField(ally) && !ReferenceEquals(ally, u)) targets.Add(ally);
                var st = Store(b);
                foreach (var t in targets)
                {
                    string key = "ctrail:" + t.id;
                    int got = Awarded(st, key);
                    if (got >= cap) continue;
                    int add = Math.Min(n, cap - got);
                    int applied = 0;
                    var ps = b.GetPlayer(t.ownerId);
                    if (ps?.bonds == null) continue;
                    foreach (var kv in ps.bonds)
                    {
                        var rec = kv.Value as Dictionary<string, object>;
                        if (rec == null || !Json.Truthy(G(rec, "active"))) continue;
                        applied = Math.Max(applied, (int)b.AddLayers(t.ownerId, kv.Key, add, "trait:ctrail",
                            KitShared.M("source", u)));
                    }
                    if (applied > 0) SetAwarded(st, key, got + add);
                }
            }, 0, u);
        }

        // ---- 星极：战斗开始时自身与周围八格获得护盾；开技能使周围八格盟约 +4/+8（最多 2 次） ----
        static void InstallAstesi(Battle b, Unit u)
        {
            void Shield()
            {
                if (!ContentSupport.OnField(u)) return;
                int layers = Elite(u) ? 3 : 2;
                foreach (var a in new[] { u }.Concat(ContentSupport.AlliesAround(b, u, ContentSupport.N8)))
                {
                    if (a == null || a.kind != "op" || !a.alive) continue;
                    var bf = a.FindBuff("trait:astesi:shield");
                    if (bf != null) { bf.shieldHits += layers; a.MarkDirty(); }
                    else b.AddBuff(a, KitShared.M("key", "trait:astesi:shield", "shieldHits", (double)layers,
                        "visible", true, "keepEmptyShield", true, "duration", double.PositiveInfinity));
                }
            }
            b.On("battleStart", (_, __) => Shield(), 0, u);
            b.On("deploy", (c, _) =>
            {
                if (G(c, "unit") is Unit x && ReferenceEquals(x, u)) Shield();
            }, 0, u);
            b.On("skillStart", (c, _) =>
            {
                if (G(c, "unit") is Unit x && ReferenceEquals(x, u))
                    AddAroundActive(b, u, ContentSupport.N8, 4, "trait:astesi", 2);
            }, 0, u);
        }

        // ---- 锡兰：【哥伦比亚】每 6/3 层，自身及身前一格干员攻击力 +2% ----
        static void InstallCeylon(Battle b, Unit u)
        {
            void Recompute()
            {
                if (b == null || u == null) return;
                double L = ContentSupport.BondLayers(b, u.ownerId, StardustBonds.COLUMBIA);
                int step = Elite(u) ? 3 : 6;
                double pct = 0.02 * Math.Floor(L / step);
                var st = Store(b);
                double lastPct = st.TryGetValue("ceylon:pct:" + u.id, out var lp) ? Num(lp, -1) : -1;
                var front = ContentSupport.FrontTile(u, 1);
                Unit fa = b.UnitAt(front.Item1, front.Item2);
                if (fa != null && (fa.kind != "op" || fa.side != "ally" || !ContentSupport.OnField(fa))) fa = null;
                double lastFront = st.TryGetValue("ceylon:front:" + u.id, out var lf) ? Num(lf, -1) : -1;
                double faId = fa != null ? fa.id : -1;
                if (Math.Abs(lastPct - pct) < 1e-9 && Math.Abs(lastFront - faId) < 1e-9) return;
                if (lastFront >= 0 && Math.Abs(lastFront - faId) > 0.5)
                {
                    var prev = b.UnitById((int)lastFront);
                    if (prev != null)
                        ContentSupport.PassiveBuff(b, prev, "trait:ceylon:front", ContentSupport.DirectMods(atk: 0));
                }
                if (pct > 0)
                {
                    ContentSupport.PassiveBuff(b, u, "trait:ceylon:self", ContentSupport.DirectMods(atk: pct));
                    if (fa != null)
                        ContentSupport.PassiveBuff(b, fa, "trait:ceylon:front", ContentSupport.DirectMods(atk: pct));
                }
                else
                {
                    ContentSupport.PassiveBuff(b, u, "trait:ceylon:self", ContentSupport.DirectMods(atk: 0));
                    if (fa != null)
                        ContentSupport.PassiveBuff(b, fa, "trait:ceylon:front", ContentSupport.DirectMods(atk: 0));
                }
                st["ceylon:pct:" + u.id] = pct;
                st["ceylon:front:" + u.id] = faId;
            }
            Recompute();
            b.On("deploy", (c, _) => { if (G(c, "unit") is Unit x && ReferenceEquals(x, u)) Recompute(); }, 0, u);
            b.On("layerGain", (c, _) =>
            {
                if (Equals(Str(G(c, "playerId")), Str(u.ownerId))) Recompute();
            });
            b.Every(0.5, (_, __) => Recompute(), u);
        }

        static bool HasBondOf(Battle b, Unit u, string bondId)
            => ContentSupport.UnitBonds(b, u).Contains(bondId);

        // ---- 卡夫卡：首次被击倒时复活；周围四格每有敌人/干员进入沉睡，哥伦比亚 +2/+4（每场至多 8/16） ----
        static void InstallKafka(Battle b, Unit u)
        {
            b.On("fatal", (ctx, _) =>
            {
                var c = ctx as FatalCtx;
                if (c == null || !ReferenceEquals(c.unit, u) || c.prevented) return;
                var st = Store(b);
                if (Awarded(st, "kafka:revive:" + u.id) > 0) return;
                SetAwarded(st, "kafka:revive:" + u.id, 1);
                c.prevented = true;
            }, 0, u);
            b.On("statusApplied", (ctx, _) =>
            {
                if (!(ctx is Dictionary<string, object> c) || !Equals(G(c, "status") as string, "sleep")) return;
                if (!(G(c, "target") is Unit t) || !t.alive) return;
                bool near = ContentSupport.N4.Any(o => u.tileR + o[0] == t.tileR && u.tileC + o[1] == t.tileC);
                if (!near) return;
                var st = Store(b);
                string key = "kafka:sleep:" + u.id;
                int cap = Elite(u) ? 16 : 8;
                int got = Awarded(st, key);
                if (got >= cap) return;
                int add = Math.Min(Elite(u) ? 4 : 2, cap - got);
                double real = b.AddLayers(u.ownerId, StardustBonds.COLUMBIA, add, "trait:kafka", KitShared.M("source", u));
                if (real > 0) SetAwarded(st, key, got + (int)real);
            }, 0, u);
        }

        // ---- 火神「自我防护」：技能开启时每秒恢复 4%/5% 最大生命 ----
        static void InstallVulcan(Battle b, Unit u)
        {
            b.Every(1, (_, __) =>
            {
                if (!u.alive || !u.deployed || u.skill == null || !u.skill.active) return;
                double pct = Elite(u) ? 0.05 : 0.04;
                double heal = u.s.maxHp * pct;
                if (heal > 0 && u.hp < u.s.maxHp) b.Heal(u, u, heal);
            }, u);
        }

        // ---- 黑：开启技能时使自身及周围四格干员已激活的盟约层数 +3/+6（每场战斗至多触发 1 次） ----
        static void InstallShwaz(Battle b, Unit u)
        {
            b.On("skillStart", (ctx, _) =>
            {
                if (!(G(ctx, "unit") is Unit x) || !ReferenceEquals(x, u)) return;
                if (!u.alive || !u.deployed) return;
                var st = Store(b);
                string onceKey = "shwaz:once:" + u.id;
                if (Awarded(st, onceKey) > 0) return;
                SetAwarded(st, onceKey, 1);
                int n = Elite(u) ? 6 : 3;
                int r = u.tileR, c = u.tileC;
                var targets = new List<Unit> { u };
                foreach (var off in ContentSupport.N4)
                {
                    var ally = b.UnitAt(r + off[0], c + off[1]);
                    if (ally != null && ally.kind == "op" && ally.side == "ally"
                        && Equals(ally.ownerId, u.ownerId) && ContentSupport.OnField(ally))
                        targets.Add(ally);
                }
                foreach (var ally in targets)
                {
                    var ps = b.GetPlayer(ally.ownerId);
                    if (ps?.bonds == null) continue;
                    foreach (var kv in ps.bonds)
                    {
                        var rec = kv.Value as Dictionary<string, object>;
                        if (rec == null || !Json.Truthy(G(rec, "active"))) continue;
                        b.AddLayers(ally.ownerId, kv.Key, n, "trait:shwaz", KitShared.M("source", u));
                    }
                }
            }, 0, u);
        }

        // ---- 刻俄柏 ----
        static void InstallCerber(Battle b, Unit u)
        {
            b.On("kill", (ctx, _) =>
            {
                if (!(G(ctx, "killer") is Unit killer) || !ReferenceEquals(killer, u)) return;
                var ps = b.GetPlayer(u.ownerId);
                if (ps == null) return;
                Grant(b, ps, u, "quassusShip", Elite(u) ? 4 : 2, Elite(u) ? 32 : 16);
                Grant(b, ps, u, "preciShip", Elite(u) ? 2 : 1, Elite(u) ? 16 : 8);
            }, 0, u);
        }

        static void Grant(Battle b, PlayerState ps, Unit src, string bondId, int n, int cap)
        {
            var st = Store(b);
            string key = "cerber:" + Str(ps.playerId) + ":" + bondId;
            int got = Awarded(st, key);
            if (got >= cap) return;
            int add = Math.Min(n, cap - got);
            if (add <= 0) return;
            double real = b.AddLayers(ps.playerId, bondId, add, "trait:cerber", KitShared.M("source", src));
            if (real > 0) SetAwarded(st, key, got + (int)real);
        }

        // ---- 予愿安洁莉娜 ----
        static void InstallAglna2(Battle b, Unit u)
        {
            b.On("hit", (c, _) =>
            {
                var hc = c as HitCtx;
                if (hc == null || hc.dmg == null || hc.source == null || hc.target == null) return;
                if (!ReferenceEquals(hc.source, u) || hc.target.side != "enemy" || !hc.target.alive) return;
                if (hc.dmg.cancel || !KitShared.IsMainHit(hc.dmg)) return;
                if (hc.dmg.tags != null && hc.dmg.tags.Contains(TAG_AGLNA2)) return;
                double L = ContentSupport.BondLayers(b, u.ownerId, "siracusaShip")
                         + ContentSupport.BondLayers(b, u.ownerId, StardustBonds.RIMBILLITON);
                int hits = (int)Math.Floor(L / 100);
                if (hits <= 0) return;
                double scale = Elite(u) ? 1.0 : 0.5;
                string dmgType = string.IsNullOrEmpty(hc.dmg.type) ? "phys" : hc.dmg.type;
                for (int i = 0; i < hits && hc.target.alive; i++)
                {
                    var dmg = b.MakeDamage(KitShared.M(
                        "amount", u.s.atk * scale,
                        "type", dmgType,
                        "canDodge", false,
                        "tags", KitShared.Tags(TAG_AGLNA2)));
                    b.DealDamage(u, hc.target, dmg);
                }
            }, 0, u);
        }

        // ---- 白金：战斗开始时获得身前一格【卡西米尔】干员（精锐任意干员）的附加盟约（会改变当前盟约的激活状态） ----
        static void InstallPlatnm(Battle b, Unit u)
        {
            void Apply()
            {
                if (u == null || u.removed) return;
                var st = Store(b);
                string key = "platnm:" + u.id;
                if (st != null && st.ContainsKey(key)) return;
                var front = ContentSupport.FrontTile(u, 1);
                Unit ally = null;
                foreach (var a in b.allyUnits)
                {
                    if (a == null || ReferenceEquals(a, u) || a.kind != "op" || !Equals(a.ownerId, u.ownerId)) continue;
                    if (a.tileR == front.Item1 && a.tileC == front.Item2) { ally = a; break; }
                }
                if (ally == null) return;
                if (!Elite(u) && !ContentSupport.UnitBonds(b, ally).Contains("kazimierzShip")) return;
                var own = ContentSupport.UnitBonds(b, u);
                // 附加盟约 = 非核心盟约
                var grants = ContentSupport.UnitBonds(b, ally)
                    .Where(id => !own.Contains(id))
                    .Where(id =>
                    {
                        var rec = ContentSupport.BondRecord(b, id);
                        return rec != null && !Json.Truthy(G(rec, "isCore"));
                    }).Distinct().ToList();
                if (grants.Count == 0) return;
                if (st != null) st[key] = true;
                var pd = u.pieceData ?? (u.pieceData = new Dictionary<string, object>(StringComparer.Ordinal));
                var list = pd.TryGetValue("bondGrants", out var bg) && bg is List<object> l ? l : new List<object>();
                foreach (var id in grants) if (!list.Contains(id)) list.Add(id);
                pd["bondGrants"] = list;
                GrantBondActivation(b, u, grants);
            }
            Apply();
            b.On("battleStart", (_, __) => Apply(), 0, u);
        }

        /// <summary>白金：把获得的附加盟约计入玩家盟约成员数，并按阈值重算激活状态（tier / active）。</summary>
        static void GrantBondActivation(Battle b, Unit u, List<string> grants)
        {
            var ps = ContentSupport.Player(b, u.ownerId);
            if (ps?.bonds == null) return;
            string myBase = ContentSupport.BaseChessId(u);
            foreach (var bondId in grants)
            {
                var rec = ContentSupport.BondRecord(b, bondId);
                if (rec == null) continue;
                // 同一基础棋子的其他干员已计入该盟约时，成员数不重复增加
                bool dup = b.allyUnits.Any(a => a != null && !ReferenceEquals(a, u) && a.kind == "op"
                    && Equals(a.ownerId, u.ownerId) && ContentSupport.BaseChessId(a) == myBase
                    && ContentSupport.UnitBonds(b, a).Contains(bondId));
                if (!(ps.bonds.TryGetValue(bondId, out var raw) && raw is Dictionary<string, object> state))
                {
                    state = KitShared.M("count", 0.0, "active", false, "tier", 0.0, "layers", 0.0);
                    ps.bonds[bondId] = state;
                }
                double count = Num(G(state, "count")) + (dup ? 0 : 1);
                double tier = BondTierFor(rec, count);
                state["count"] = count;
                state["tier"] = tier;
                state["active"] = tier >= 1;
            }
        }

        /// <summary>盟约成员数 → 档位（与 MatchBondsMeta.TierFor 同口径）。</summary>
        static double BondTierFor(Dictionary<string, object> rec, double count)
        {
            var raw = G(rec, "thresholds") as List<object>;
            var th = raw != null && raw.Count > 0
                ? raw.Select(v => Num(v, double.NaN)).Where(v => !double.IsNaN(v) && !double.IsInfinity(v)).OrderBy(v => v).ToList()
                : new List<double>();
            if (th.Count == 0) th.Add(Num(G(rec, "activeCount"), 2));
            if (Equals(G(rec, "thresholdTemplate") as string, "count_threshold_downward"))
            {
                double max = Num(G(rec, "maxCount"), th[0]);
                return count >= th[0] && count <= max ? 1 : 0;
            }
            double t = 0;
            foreach (var n in th) if (count >= n) t++;
            return t;
        }

        // ---- 聆音：开启技能时使已激活的【激发】层数 +3/+6（每回合至多 6/12 层） ----
        static void InstallGraceb(Battle b, Unit u)
        {
            b.On("skillStart", (ctx, _) =>
            {
                if (!(G(ctx, "unit") is Unit x) || !ReferenceEquals(x, u)) return;
                if (!u.alive || !u.deployed) return;
                if (!ContentSupport.BondActive(b, u.ownerId, StardustBonds.PROVOKE)) return;
                int n = Elite(u) ? 6 : 3;
                int cap = Elite(u) ? 12 : 6;
                var st = Store(b);
                string key = "graceb:" + u.id;
                int got = Awarded(st, key);
                if (got >= cap) return;
                int add = Math.Min(n, cap - got);
                double real = b.AddLayers(u.ownerId, StardustBonds.PROVOKE, add, "trait:graceb", KitShared.M("source", u));
                if (real > 0) SetAwarded(st, key, got + (int)real);
            }, 0, u);
        }

        // ---- 真言：攻击范围内的敌人触发元素损伤爆发，使自身已激活的盟约层数 +2/+4（每回合至多 12/24 层） ----
        static void InstallMantra(Battle b, Unit u)
        {
            b.On("elementBurst", (ctx, _) =>
            {
                if (!(ctx is ElementBurstCtx ec) || ec.target == null || ec.target.side != "enemy") return;
                if (!u.alive || !u.deployed || !ContentSupport.OnField(u)) return;
                if (!ContentSupport.InRange(u, ec.target)) return;
                int n = Elite(u) ? 4 : 2;
                int cap = Elite(u) ? 24 : 12;
                var st = Store(b);
                string key = "mantra:" + u.id;
                int got = Awarded(st, key);
                if (got >= cap) return;
                int add = Math.Min(n, cap - got);
                int applied = 0;
                var ps = b.GetPlayer(u.ownerId);
                if (ps?.bonds == null) return;
                foreach (var kv in ps.bonds)
                {
                    var rec = kv.Value as Dictionary<string, object>;
                    if (rec == null || !Json.Truthy(G(rec, "active"))) continue;
                    applied = Math.Max(applied,
                        (int)b.AddLayers(u.ownerId, kv.Key, add, "trait:mantra", KitShared.M("source", u)));
                }
                if (applied > 0) SetAwarded(st, key, got + applied);
            }, 0, u);
        }

        // ---- 酒神：战斗开始时【激发】每叠加 20/10 层，使场上所有敌人受到的元素伤害 +1% ----
        static void InstallPhatm2(Battle b, Unit u)
        {
            double pct = 0;
            bool snap = false;
            void Apply()
            {
                if (!snap)
                {
                    snap = true;
                    double L = ContentSupport.BondLayers(b, u.ownerId, StardustBonds.PROVOKE);
                    double step = Elite(u) ? 10 : 20;
                    pct = step > 0 ? Math.Floor(L / step) * 0.01 : 0;
                }
                if (!(pct > 0)) return;
                foreach (var e in b.enemies)
                {
                    if (e == null || !e.alive || e.removed) continue;
                    if (e.FindBuff("trait:phatm2:elem") != null) continue;
                    ContentSupport.PassiveBuff(b, e, "trait:phatm2:elem",
                        ContentSupport.DirectMods(extra: KitShared.M("elementalTakenMul", 1 + pct)));
                }
            }
            b.On("battleStart", (_, __) => Apply(), 0, u);
            b.Every(1, (_, __) => Apply());
        }

        // ---- 维什戴尔：战斗开始时获得身前一格干员的第一/全部盟约（写入 pieceData.bondGrants，不改激活状态） ----
        static void InstallWisdel(Battle b, Unit u)
        {
            void Copy()
            {
                if (u == null || u.removed) return;
                var front = ContentSupport.FrontTile(u, 1);
                Unit ally = null;
                foreach (var a in b.allyUnits)
                {
                    if (a == null || ReferenceEquals(a, u) || a.kind != "op" || !Equals(a.ownerId, u.ownerId)) continue;
                    // 开战部署前按初始站位（home）判断，部署后按当前站位
                    bool here = ContentSupport.OnField(a)
                        ? a.tileR == front.Item1 && a.tileC == front.Item2
                        : a.homeR == front.Item1 && a.homeC == front.Item2;
                    if (here) { ally = a; break; }
                }
                if (ally == null) return;
                var src = ContentSupport.UnitBonds(b, ally);
                if (src.Count == 0) return;
                var own = ContentSupport.UnitBonds(b, u);
                var grants = Elite(u)
                    ? src.Where(id => !own.Contains(id)).Distinct().ToList()
                    : (own.Contains(src[0]) ? new List<string>() : new List<string> { src[0] });
                if (grants.Count == 0) return;
                var pd = u.pieceData ?? (u.pieceData = new Dictionary<string, object>(StringComparer.Ordinal));
                var list = pd.TryGetValue("bondGrants", out var bg) && bg is List<object> l ? l : new List<object>();
                foreach (var id in grants) if (!list.Contains(id)) list.Add(id);
                pd["bondGrants"] = list;
            }
            Copy();
            b.On("battleStart", (_, __) => Copy(), 0, u);
            b.On("deploy", (c, _) => { if (G(c, "unit") is Unit x && ReferenceEquals(x, u)) Copy(); }, 0, u);
        }

        // ---- 莱伊：复制身前一格干员的“战斗中”特质 ----
        static void InstallRay(Battle b, Unit u)
        {
            void Copy()
            {
                if (!ContentSupport.OnField(u)) return;
                var front = ContentSupport.FrontTile(u, 1);
                var ally = b.UnitAt(front.Item1, front.Item2);
                if (ally == null || ally.kind != "op" || ally.side != "ally" || ReferenceEquals(ally, u)) return;
                string id = Str(G(ally.def, "charId"));
                if (id == RAY || !TRAITS.TryGetValue(id, out var fn)) return;
                var st = Store(b);
                string key = "ray:" + u.id + ":" + id;
                if (st != null && st.ContainsKey(key)) return;
                if (st != null) st[key] = true;
                fn(b, u);
            }
            Copy();
            b.On("deploy", (c, _) => { if (G(c, "unit") is Unit x && ReferenceEquals(x, u)) Copy(); }, 0, u);
        }

        // ---- 若叶睦：每受到一次伤害，使自身已激活盟约 +2/+4（每场至多 16/32） ----
        static void InstallMortis(Battle b, Unit u)
        {
            b.On("damaged", (ctx, _) =>
            {
                var c = ctx as DamagedCtx;
                if (c == null || !ReferenceEquals(c.target, u) || !(c.amount > 0)) return;
                var st = Store(b);
                string key = "mortis:" + u.id;
                int cap = Elite(u) ? 32 : 16;
                int got = Awarded(st, key);
                if (got >= cap) return;
                int add = Math.Min(Elite(u) ? 4 : 2, cap - got);
                int applied = 0;
                var ps = b.GetPlayer(u.ownerId);
                if (ps?.bonds == null) return;
                foreach (var kv in ps.bonds)
                {
                    var rec = kv.Value as Dictionary<string, object>;
                    if (rec == null || !Json.Truthy(G(rec, "active"))) continue;
                    applied = Math.Max(applied,
                        (int)b.AddLayers(u.ownerId, kv.Key, add, "trait:mortis", KitShared.M("source", u)));
                }
                if (applied > 0) SetAwarded(st, key, got + applied);
            }, 0, u);
        }

        // ---- 丰川祥子：攻击范围内每有一名敌人被击倒，所有颂乐人偶已激活盟约 +1/+2（每场至多 4/8） ----
        static void InstallOblvns(Battle b, Unit u)
        {
            b.On("kill", (ctx, _) =>
            {
                if (ctx is not Dictionary<string, object> c) return;
                if (!(G(c, "victim") is Unit victim) || victim.side != "enemy") return;
                int key = victim.tileR * Constants.COLS + victim.tileC;
                var keys = u.rangeKeySet ?? new HashSet<int>(u.rangeKeys ?? new List<int>());
                if (!keys.Contains(key)) return;
                var st = Store(b);
                string ck = "oblvns:" + u.id;
                int cap = 4;
                int got = Awarded(st, ck);
                if (got >= cap) return;
                int add = Math.Min(Elite(u) ? 2 : 1, cap - got);
                // 场上存在【颂乐人偶】干员时，团结盟约按玩家共享，每次击倒只加一次
                bool hasMember = ContentSupport.PlayerOps(b, u.ownerId, true)
                    .Any(ally => ContentSupport.UnitBonds(b, ally).Contains(StardustBonds.AVEMUJICA));
                if (!hasMember) return;
                var ps = b.GetPlayer(u.ownerId);
                if (ps?.bonds == null) return;
                int applied = 0;
                foreach (var kv in ps.bonds)
                {
                    var rec = kv.Value as Dictionary<string, object>;
                    if (rec == null || !Json.Truthy(G(rec, "active"))) continue;
                    applied = Math.Max(applied,
                        (int)b.AddLayers(u.ownerId, kv.Key, add, "trait:oblvns", KitShared.M("source", u)));
                }
                if (applied > 0) SetAwarded(st, ck, got + applied);
            }, 0, u);
        }

        // ---- 泥岩：获得或消耗护盾时使已激活的【不屈】层数 +4（每回合至多 16 层）；开启技能时使已激活的【整合运动】层数 +3（每回合至多 12 层） ----
        static void InstallMudrok(Battle b, Unit u)
        {
            void Grant(string bondId, int n, int cap, string capKey)
            {
                if (!ContentSupport.BondActive(b, u.ownerId, bondId)) return;
                var st = Store(b);
                int got = Awarded(st, capKey);
                if (got >= cap) return;
                int add = Math.Min(n, cap - got);
                if (add <= 0) return;
                double real = b.AddLayers(u.ownerId, bondId, add, "trait:mudrok", KitShared.M("source", u));
                if (real > 0) SetAwarded(st, capKey, got + (int)real);
            }
            double ShieldTotal()
            {
                double total = 0;
                foreach (var bf in u.buffs)
                {
                    if (bf == null) continue;
                    if (bf.shield > 0) total += bf.shield;
                    if (bf.shieldHits > 0) total += bf.shieldHits;
                }
                return total;
            }
            double last = 0;
            b.On("tick", (_, __) =>
            {
                if (!u.alive) { last = 0; return; }
                double now = ShieldTotal();
                if (now > last + 1e-9 || now < last - 1e-9)
                    Grant("indomShip", 4, 16, "mudrok:shield:" + u.id);
                last = now;
            }, 0, u);
            b.On("deploy", (c, _) => { if (G(c, "unit") is Unit x && ReferenceEquals(x, u)) last = 0; }, 0, u);
            b.On("skillStart", (ctx, _) =>
            {
                if (!(G(ctx, "unit") is Unit x) || !ReferenceEquals(x, u)) return;
                if (!u.alive || !u.deployed) return;
                Grant(StardustBonds.REUNION, 3, 12, "mudrok:skill:" + u.id);
            }, 0, u);
        }

        // ---- 塔露拉：每有一名敌人触发元素损伤时使已激活的【整合运动】层数 +2/+4（每回合至多 18/36 层） ----
        static void InstallTalulah(Battle b, Unit u)
        {
            b.On("elementBurst", (ctx, _) =>
            {
                if (!(ctx is ElementBurstCtx ec) || ec.target == null) return;
                if (ec.target.side != "enemy") return;
                if (!u.alive || !u.deployed || !ContentSupport.OnField(u)) return;
                if (!ContentSupport.BondActive(b, u.ownerId, StardustBonds.REUNION)) return;
                int n = Elite(u) ? 4 : 2;
                int cap = Elite(u) ? 36 : 18;
                var st = Store(b);
                string key = "talulah:" + u.id + ":reunionShip";
                int got = Awarded(st, key);
                if (got >= cap) return;
                int add = Math.Min(n, cap - got);
                double real = b.AddLayers(u.ownerId, StardustBonds.REUNION, add, "trait:talulah", KitShared.M("source", u));
                if (real > 0) SetAwarded(st, key, got + (int)real);
            }, 0, u);
        }

        // ---- 阿米娅：身前一格干员提升盟约层数时，其额外 +1/+2 ----
        static void InstallAmiya3(Battle b, Unit u)
        {
            b.On("layerGain", (ctx, _) =>
            {
                if (ctx is not Dictionary<string, object> c) return;
                if (!(G(c, "source") is Unit src) || !ReferenceEquals(u.ownerId, G(c, "playerId"))) return;
                var front = ContentSupport.FrontTile(u, 1);
                if (b.UnitAt(front.Item1, front.Item2) != src) return;
                c["n"] = Num(G(c, "n")) + (Elite(u) ? 2 : 1);
            });
        }


        // ---- 焰影苇草：任意【塔拉】干员击倒敌人 → 该干员已激活的盟约 +4/+8（每名塔拉干员每回合 8/16 层） ----
        static void InstallReed2Tara(Battle b, Unit u)
        {
            b.On("kill", (ctx, _) =>
            {
                if (!(G(ctx, "killer") is Unit killer)) return;
                if (killer.kind != "op" || !Equals(killer.ownerId, u.ownerId)) return;
                if (!HasBondOf(b, killer, StardustBonds.TARA)) return;
                AddOwnActive(b, killer, Elite(u) ? 8 : 4, "trait:reed2:tara", Elite(u) ? 16 : 8);
            }, 0, u);
        }

        // ---- 死芒：塔拉每 4/2 层攻击力 +1%；焰影苇草在场时，维多利亚每 4/2 层伤害 +0.5% ----
        static void InstallNecrasTara(Battle b, Unit u)
        {
            void Apply()
            {
                double step = Elite(u) ? 2 : 4;
                double atkPct = 0.01 * Math.Floor(ContentSupport.BondLayers(b, u.ownerId, StardustBonds.TARA) / step);
                bool reed2 = ContentSupport.PlayerOps(b, u.ownerId, true).Any(a => Mine(a, REED2));
                double dmgPct = reed2
                    ? 0.005 * Math.Floor(ContentSupport.BondLayers(b, u.ownerId, "victoriaShip") / step) : 0;
                if (atkPct <= 0 && dmgPct <= 0) return;
                var mods = ContentSupport.DirectMods(atk: atkPct);
                if (dmgPct > 0) mods["dmgDealtMul"] = 1 + dmgPct;
                ContentSupport.PassiveBuff(b, u, "trait:necras:tara", mods);
            }
            Apply();
            b.On("deploy", (c, _) => { if (ReferenceEquals(G(c, "unit"), u)) Apply(); }, 0, u);
            b.On("layerGain", (c, _) => { if (Equals(Str(G(c, "playerId")), Str(u.ownerId))) Apply(); });
        }

        // ---- 斩业星熊：首次被击倒立刻重新部署；每名东/炎干员首次受到攻击时，东/炎 +3/+6（每场 18/36） ----
        static void InstallHsgma2Yan(Battle b, Unit u)
        {
            b.On("death", (ctx, _) =>
            {
                if (!(ctx is Dictionary<string, object> c)) return;
                if (!(G(c, "unit") is Unit x) || !ReferenceEquals(x, u)) return;
                if ((G(c, "reason") as string) != "killed") return;
                var st = Store(b);
                string key = "hsgma2:redeploy:" + u.id;
                if (Awarded(st, key) > 0) return;
                SetAwarded(st, key, 1);
                if (b.Redeploy(u, true)) ContentSupport.FxOn(b, "revive", u, "trait:hsgma2", "redeploy");
            }, 10, u);
            b.On("hit", (ctx, _) =>
            {
                var hc = ctx as HitCtx;
                if (hc == null || hc.source == null || hc.target == null || hc.dmg == null) return;
                if (hc.source.side != "enemy" || hc.dmg.cancel) return;
                var t = hc.target;
                if (t.kind != "op" || !Equals(t.ownerId, u.ownerId) || !ContentSupport.OnField(t)) return;
                if (!ContentSupport.OnField(u)) return;
                var bonds = ContentSupport.UnitBonds(b, t);
                bool east = bonds.Contains(StardustBonds.HIGASHI);
                bool yan = bonds.Contains("yanShip");
                if (!east && !yan) return;
                var st = Store(b);
                string seen = "hsgma2:attacked:" + t.id;
                if (Awarded(st, seen) > 0) return;
                SetAwarded(st, seen, 1);
                int n = Elite(u) ? 6 : 3;
                int cap = Elite(u) ? 36 : 18;
                var ps = b.GetPlayer(u.ownerId);
                if (ps?.bonds == null) return;
                foreach (var kv in ps.bonds)
                {
                    var rec = kv.Value as Dictionary<string, object>;
                    if (rec == null || !Json.Truthy(G(rec, "active"))) continue;
                    string ck = "hsgma2:cap:" + u.id + ":" + kv.Key;
                    int used = Awarded(st, ck);
                    if (used >= cap) continue;
                    int add = Math.Min(n, cap - used);
                    double real = b.AddLayers(u.ownerId, kv.Key, add, "trait:hsgma2", KitShared.M("source", t));
                    if (real > 0) SetAwarded(st, ck, used + (int)real);
                }
            }, 0, u);
        }

        // ---- 伊内丝：攻击范围内有敌人陷入束缚时，已激活的【远见】【调度员】+1/+2（每回合至多 6/12） ----
        static void InstallInes(Battle b, Unit u)
        {
            b.On("statusApplied", (ctx, _) =>
            {
                if (!(ctx is Dictionary<string, object> c)) return;
                if (Str(G(c, "status")) != "bind") return;
                if (!Json.Truthy(G(c, "entered"))) return;
                if (!(G(c, "target") is Unit t) || t.side != "enemy" || !t.alive) return;
                if (!u.alive || !u.deployed || !ContentSupport.OnField(u)) return;
                if (!ContentSupport.InRange(u, t)) return;
                int n = Elite(u) ? 2 : 1;
                int cap = Elite(u) ? 12 : 6;
                var st = Store(b);
                string ck = "ines:" + u.id;
                int got = Awarded(st, ck);
                if (got >= cap) return;
                int add = Math.Min(n, cap - got);
                bool any = false;
                foreach (var bondId in new[] { "visiShip", "traderShip" })
                {
                    if (!ContentSupport.BondActive(b, u.ownerId, bondId)) continue;
                    double real = b.AddLayers(u.ownerId, bondId, add, "trait:ines", KitShared.M("source", u));
                    if (real > 0) any = true;
                }
                if (any) SetAwarded(st, ck, got + add);
            }, 0, u);
        }

        // ---- 菲亚梅塔：开启技能时使已激活的【精准】【崩解】+4/+8（每回合至多 8/16） ----
        static void InstallPhenxi(Battle b, Unit u)
        {
            b.On("skillStart", (ctx, _) =>
            {
                if (!(G(ctx, "unit") is Unit x) || !ReferenceEquals(x, u)) return;
                if (!u.alive || !u.deployed) return;
                int n = Elite(u) ? 8 : 4;
                int cap = Elite(u) ? 16 : 8;
                var st = Store(b);
                string ck = "phenxi:" + u.id;
                int got = Awarded(st, ck);
                if (got >= cap) return;
                int add = Math.Min(n, cap - got);
                bool any = false;
                foreach (var bondId in new[] { "preciShip", StardustBonds.QUASSUS })
                {
                    if (!ContentSupport.BondActive(b, u.ownerId, bondId)) continue;
                    double real = b.AddLayers(u.ownerId, bondId, add, "trait:phenxi", KitShared.M("source", u));
                    if (real > 0) any = true;
                }
                if (any) SetAwarded(st, ck, got + add);
            }, 0, u);
        }

        // ---- 遥：攻击范围内每有敌人被击倒，已激活的【东】【聚合】+4/+8（每回合至多 16/32），【奇迹】+2/+4（每回合至多 12/24） ----
        static void InstallHaruka(Battle b, Unit u)
        {
            b.On("kill", (ctx, _) =>
            {
                if (!(ctx is Dictionary<string, object> c)) return;
                if (!(G(c, "victim") is Unit victim) || victim.side != "enemy") return;
                if (!ContentSupport.OnField(u)) return;
                if (!ContentSupport.InRange(u, victim)) return;
                var st = Store(b);
                void Grant(string bondId, int n, int cap, string tag)
                {
                    if (!ContentSupport.BondActive(b, u.ownerId, bondId)) return;
                    string ck = "haruka:" + u.id + ":" + tag;
                    int got = Awarded(st, ck);
                    if (got >= cap) return;
                    int add = Math.Min(n, cap - got);
                    double real = b.AddLayers(u.ownerId, bondId, add, "trait:haruka", KitShared.M("source", u));
                    if (real > 0) SetAwarded(st, ck, got + (int)real);
                }
                int n = Elite(u) ? 8 : 4;
                int cap = Elite(u) ? 32 : 16;
                Grant(StardustBonds.HIGASHI, n, cap, "higashi");
                Grant("docShip", n, cap, "doc");
                Grant("miraShip", Elite(u) ? 4 : 2, Elite(u) ? 24 : 12, "mira");
            }, 0, u);
        }

        // ---- 赤刃明霄陈：【炎】每 6/3 层，技力自然回复 +0.01/秒、造成伤害 +0.5% ----
        static void InstallChen3Yan(Battle b, Unit u)
        {
            void Apply()
            {
                double step = Elite(u) ? 3 : 6;
                int k = (int)Math.Floor(ContentSupport.BondLayers(b, u.ownerId, "yanShip") / step);
                if (k <= 0) { b.RemoveBuff(u, "trait:chen3:yan"); return; }
                ContentSupport.PassiveBuff(b, u, "trait:chen3:yan", ContentSupport.DirectMods(extra: KitShared.M(
                    "spRecoveryFlat", 0.01 * k, "dmgDealtMul", 1 + 0.005 * k)));
            }
            Apply();
            b.On("deploy", (c, _) => { if (ReferenceEquals(G(c, "unit"), u)) Apply(); }, 0, u);
            b.On("layerGain", (c, _) => { if (Equals(Str(G(c, "playerId")), Str(u.ownerId))) Apply(); });
        }

        // ---- 菲莱：阻挡敌人时使自身已激活盟约 +5/+10（每回合至多 5/10） ----
        static void InstallPhilae(Battle b, Unit u)
        {
            b.On("blocked", (c, _) =>
            {
                if (!(G(c, "blocker") is Unit blocker) || !ReferenceEquals(blocker, u)) return;
                if (!u.alive || !u.deployed) return;
                int n = Elite(u) ? 10 : 5;
                AddOwnActive(b, u, n, "trait:philae", n);
            }, 0, u);
        }

        // ---- 百炼嘉维尔：技能开启时每击倒一名敌人，萨尔贡/不屈 +3/+6（每回合至多 15/30） ----
        static void InstallGvial2(Battle b, Unit u)
        {
            b.On("kill", (ctx, _) =>
            {
                if (!(G(ctx, "killer") is Unit killer) || !ReferenceEquals(killer, u)) return;
                if (!(G(ctx, "victim") is Unit victim) || victim.side != "enemy") return;
                if (!u.alive || !u.deployed || u.skill == null || !u.skill.active) return;
                var st = Store(b);
                int n = Elite(u) ? 6 : 3;
                int cap = Elite(u) ? 30 : 15;
                foreach (var bondId in new[] { "sargonShip", "indomShip" })
                {
                    if (!ContentSupport.BondActive(b, u.ownerId, bondId)) continue;
                    string ck = "gvial2:" + u.id + ":" + bondId;
                    int used = Awarded(st, ck);
                    if (used >= cap) continue;
                    int add = Math.Min(n, cap - used);
                    double real = b.AddLayers(u.ownerId, bondId, add, "trait:gvial2", KitShared.M("source", u));
                    if (real > 0) SetAwarded(st, ck, used + (int)real);
                }
            }, 0, u);
        }

        // ---- 谬因：哥伦比亚每 10/5 层，携带装备效果 +1% ----
        // 必须在 ContentItems.Install 之后调用（Battle.Init）。
        public static void InstallItems(Battle b)
        {
            if (b?.allyUnits == null || !StardustBonds.IsStardust(b)) return;
            foreach (var u in b.allyUnits.ToList())
            {
                if (!Mine(u, APHRIS)) continue;
                u.mem["aphris:factor"] = 1.0;
                ScaleItemBuffs(b, u, 1.0, Factor(b, u));
                b.On("layerGain", (c, _) =>
                {
                    if (!Equals(Str(G(c, "playerId")), Str(u.ownerId))) return;
                    double from = u.mem.TryGetValue("aphris:factor", out var fv) && fv is double f ? f : 1.0;
                    ScaleItemBuffs(b, u, from, Factor(b, u));
                });
            }
            StardustItems.Install(b);
        }

        static double Factor(Battle b, Unit u)
        {
            double L = ContentSupport.BondLayers(b, u.ownerId, StardustBonds.COLUMBIA);
            double step = Elite(u) ? 5 : 10;
            return 1 + 0.01 * Math.Floor(L / step);
        }

        static void ScaleItemBuffs(Battle b, Unit u, double from, double to)
        {
            if (!(to > 0) || double.IsNaN(to) || double.IsInfinity(to)) return;
            double ratio = to / (from > 0 ? from : 1);
            if (Math.Abs(ratio - 1) < 1e-9) { u.mem["aphris:factor"] = to; return; }
            if (u.buffs != null)
            {
                foreach (var bf in u.buffs)
                {
                    if (bf?.mods == null || bf.key == null || !bf.key.StartsWith("item:", StringComparison.Ordinal)) continue;
                    foreach (var k in bf.mods.Keys.ToList()) bf.mods[k] *= ratio;
                }
            }
            u.MarkDirty();
            u.mem["aphris:factor"] = to;
        }
        // ---- 古米：开启技能时转化 2/4 层学生/乌萨斯临时层数为固定层数（每回合 4/8） ----
        static void InstallGummy(Battle b, Unit u)
        {
            b.On("skillStart", (c, _) =>
            {
                if (!(G(c, "unit") is Unit x) || !ReferenceEquals(x, u)) return;
                if (!u.alive || !u.deployed) return;
                int n = Elite(u) ? 4 : 2;
                int cap = Elite(u) ? 8 : 4;
                foreach (var bondId in new[] { StardustBonds.URSUS_STUDENT, StardustBonds.URSUS })
                {
                    if (!ContentSupport.BondActive(b, u.ownerId, bondId)) continue;
                    ConvertTempToFixed(b, u, bondId, n, cap, "trait:gummy", "gummy:" + u.id + ":" + bondId);
                }
            }, 0, u);
        }

        // ---- 早露：战斗开始时使身前一格干员获得「获得临时层数时转化 1/2 层为固定层数」（每场 8/16） ----
        static void InstallZaolu(Battle b, Unit u)
        {
            Unit target = null;
            void Pick()
            {
                var front = ContentSupport.FrontTile(u, 1);
                var ally = b.UnitAt(front.Item1, front.Item2);
                if (ally == null || ally.kind != "op" || ally.side != "ally" || !ally.alive) return;
                target = ally;
                if (ally.FindBuff("trait:zaolu") == null)
                    b.AddBuff(ally, KitShared.M("key", "trait:zaolu", "duration", double.PositiveInfinity,
                        "refresh", "replace", "visible", false));
            }
            b.On("battleStart", (_, __) => Pick(), 0, u);
            if (b.started) Pick();
            b.On("deploy", (c, _) =>
            {
                if (G(c, "unit") is Unit x && ReferenceEquals(x, u)) Pick();
            }, 0, u);
            b.On("tempLayers", (ctx, _) =>
            {
                if (target == null || !target.alive || !target.deployed) return;
                if (Str(G(ctx, "playerId")) != Str(u.ownerId)) return;
                string bondId = Str(G(ctx, "bondId"));
                if (string.IsNullOrEmpty(bondId)) return;
                int n = Elite(u) ? 2 : 1;
                int cap = Elite(u) ? 16 : 8;
                ConvertTempToFixed(b, u, bondId, n, cap, "trait:zaolu", "zaolu:" + u.id);
            }, 0, u);
        }

        // ---- 弑君者：攻击范围内敌人陷入眩晕时，自身已激活盟约 +4/+8（每场 12/24） ----
        static void InstallCrosly(Battle b, Unit u)
        {
            b.On("statusApplied", (ctx, _) =>
            {
                if (!(ctx is Dictionary<string, object> c)) return;
                if (Str(G(c, "status")) != "stun") return;
                if (!Json.Truthy(G(c, "entered"))) return;
                if (!(G(c, "target") is Unit t) || t.side != "enemy" || !t.alive) return;
                if (!u.alive || !u.deployed || !ContentSupport.OnField(u)) return;
                if (!ContentSupport.InRange(u, t)) return;
                int n = Elite(u) ? 6 : 3;
                int cap = Elite(u) ? 24 : 12;
                AddOwnActive(b, u, n, "trait:crosly", cap);
            }, 0, u);
        }

        /// <summary>把 pp.tempLayerGains 里至多 want 层（并受 capKey 的每场上限约束）转为固定层数。</summary>
        static int ConvertTempToFixed(Battle b, Unit u, string bondId, int want, int cap, string reason, string capKey)
        {
            if (b == null || u == null || u.ownerId == null || string.IsNullOrEmpty(bondId) || !(want > 0) || !(cap > 0)) return 0;
            var pp = b.PP(u.ownerId);
            if (pp?.tempLayerGains == null) return 0;
            var st = Store(b);
            int used = Awarded(st, capKey);
            int room = cap - used;
            if (room <= 0) return 0;
            if (!pp.tempLayerGains.TryGetValue(bondId, out var raw)) return 0;
            double have = Math.Floor(Num(raw));
            if (!(have >= 1)) return 0;
            int take = Math.Min(Math.Min(want, room), (int)have);
            if (take <= 0) return 0;
            double real = b.AddLayers(u.ownerId, bondId, take, reason, KitShared.M("source", u));
            int added = (int)Math.Floor(real);
            if (added <= 0) return 0;
            SetAwarded(st, capKey, used + added);
            double left = Num(raw) - added;
            if (left > 0) pp.tempLayerGains[bondId] = left;
            else pp.tempLayerGains.Remove(bondId);
            return added;
        }

        // ---- 麒麟R夜刀：攻击命中时减少 1%/2% 当前生命值，累计减少达到 100% 时立刻重新部署 ----
        static void InstallYato2(Battle b, Unit u)
        {
            b.On("hit", (ctx, _) =>
            {
                var hc = ctx as HitCtx;
                if (hc == null || hc.source == null || hc.target == null || hc.dmg == null) return;
                if (!ReferenceEquals(hc.source, u)) return;
                if (!hc.dmg.isAttack || hc.dmg.cancel) return;
                if (hc.target.side != "enemy" || !hc.target.alive) return;
                if (!u.alive) return;
                double loss = u.hp * (Elite(u) ? 0.02 : 0.01);
                if (!(loss > 0)) return;
                double real = b.LoseHp(u, loss, new LoseHpOpts { source = u });
                if (!(real > 0)) return;
                var st = Store(b);
                string key = "yato2:loss:" + u.id;
                double acc = st != null && st.TryGetValue(key, out var av) ? Num(av) : 0;
                acc += real;
                double maxHp = Math.Max(1, u.s.maxHp);
                if (acc >= maxHp)
                {
                    if (st != null) st[key] = acc - maxHp;
                    if (u.alive && !u.removed)
                    {
                        b.Kill(u);
                        if (!u.alive && !u.removed && b.Redeploy(u, true))
                            ContentSupport.FxOn(b, "revive", u, "trait:yato2", "redeploy");
                    }
                    return;
                }
                if (st != null) st[key] = acc;
            }, 0, u);
        }

        // ---- 贝娜：自身被击倒或与替身发生替换时，已激活的【梦城堡】【不屈】层数 +2（每场至多 10 层） ----
        static void InstallBena(Battle b, Unit u)
        {
            void Grant()
            {
                int n = 2, cap = 10;
                var st = Store(b);
                foreach (var bondId in new[] { StardustBonds.DREAM_CASTLE, "indomShip" })
                {
                    if (!ContentSupport.BondActive(b, u.ownerId, bondId)) continue;
                    string ck = "bena:" + u.id + ":" + bondId;
                    int got = Awarded(st, ck);
                    if (got >= cap) continue;
                    int add = Math.Min(n, cap - got);
                    double real = b.AddLayers(u.ownerId, bondId, add, "trait:bena", KitShared.M("source", u));
                    if (real > 0) SetAwarded(st, ck, got + (int)real);
                }
            }
            b.On("death", (ctx, _) =>
            {
                if (!(G(ctx, "unit") is Unit x) || !ReferenceEquals(x, u)) return;
                if ((G(ctx, "reason") as string) != "killed") return;
                Grant();
            }, 0, u);
            b.On("dollSwap", (ctx, _) =>
            {
                if (!(G(ctx, "unit") is Unit x) || !ReferenceEquals(x, u)) return;
                Grant();
            }, 0, u);
        }

        // ---- W：开启技能时使已激活的【整合运动】层数 +4/+8（每回合至多叠加 12/24 层） ----
        static void InstallW(Battle b, Unit u)
        {
            b.On("skillStart", (ctx, _) =>
            {
                if (!(G(ctx, "unit") is Unit x) || !ReferenceEquals(x, u)) return;
                if (!u.alive || !u.deployed) return;
                if (!ContentSupport.BondActive(b, u.ownerId, StardustBonds.REUNION)) return;
                int n = Elite(u) ? 8 : 4;
                int cap = Elite(u) ? 24 : 12;
                var st = Store(b);
                string key = "w:" + u.id + ":reunionShip";
                int got = Awarded(st, key);
                if (got >= cap) return;
                int add = Math.Min(n, cap - got);
                double real = b.AddLayers(u.ownerId, StardustBonds.REUNION, add, "trait:w", KitShared.M("source", u));
                if (real > 0) SetAwarded(st, key, got + (int)real);
            }, 0, u);
        }

        // ---- 塞雷娅：对干员进行治疗时使已激活的【莱茵生命】层数 +3/+6（每回合至多叠加 15/30 层） ----
        static void InstallSaria(Battle b, Unit u)
        {
            b.On("heal", (ctx, _) =>
            {
                var h = ctx as HealCtx;
                if (h == null || h.source == null || h.target == null) return;
                if (!ReferenceEquals(h.source, u)) return;
                if (!(h.amount > 0) || double.IsNaN(h.amount) || double.IsInfinity(h.amount)) return;
                if (h.target.kind != "op" || h.target.side != "ally") return;
                if (!ContentSupport.BondActive(b, u.ownerId, StardustBonds.RHINE)) return;
                int n = Elite(u) ? 6 : 3;
                int cap = Elite(u) ? 30 : 15;
                var st = Store(b);
                string key = "saria:" + u.id + ":rhine";
                int got = Awarded(st, key);
                if (got >= cap) return;
                int add = Math.Min(n, cap - got);
                double real = b.AddLayers(u.ownerId, StardustBonds.RHINE, add, "trait:saria", KitShared.M("source", u));
                if (real > 0) SetAwarded(st, key, got + (int)real);
            }, 0, u);
        }

        // ---- 寒芒克洛丝：攻击命中同一目标时使下一击伤害 +5%（雷姆必拓每 20 层 +1%），至多 10 层，换目标重置 ----
        static void InstallKroos2(Battle b, Unit u)
        {
            b.On("hit", (c, _) =>
            {
                var hc = c as HitCtx;
                if (hc?.source == null || hc.target == null || hc.dmg == null) return;
                if (!ReferenceEquals(hc.source, u)) return;
                if (hc.dmg.cancel || !hc.dmg.isAttack) return;
                if (hc.target.side != "enemy" || !hc.target.alive) return;
                if (!KitShared.IsMainHit(hc.dmg)) return;
                var st = Store(b);
                if (st == null) return;
                string tgtKey = "kroos2:tgt:" + u.id;
                string stackKey = "kroos2:stacks:" + u.id;
                double lastTgt = st.TryGetValue(tgtKey, out var tv) ? Num(tv, -1) : -1;
                int stacks = Awarded(st, stackKey);
                if (lastTgt != hc.target.id)
                {
                    stacks = 0;
                    st[tgtKey] = (double)hc.target.id;
                }
                double L = ContentSupport.BondLayers(b, u.ownerId, StardustBonds.RIMBILLITON);
                double pct = 0.05 + 0.01 * Math.Floor(L / 20);
                if (stacks > 0) hc.dmg.mul *= 1 + stacks * pct;
                SetAwarded(st, stackKey, Math.Min(10, stacks + 1));
            }, 5, u);
        }
    }
}
