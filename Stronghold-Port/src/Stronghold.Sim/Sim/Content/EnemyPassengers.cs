// Stronghold.Sim / Content/EnemyPassengers.cs
//
// 逐行移植自原工程 server/sim/content/enemies/passengers.js（伊利昂的木驮兽 / “越长尘” 的载客）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class EnemyPassengers
    {
        const double BOARD_RADIUS = 0.5;
        const double UNLOAD_HALF = 0.2;
        const double CAMEL_SPEED_FLOOR = 0.1;

        static Dictionary<string, object> M(params object[] kv) => KitShared.M(kv);
        static double Num(object v, double d = 0) => KitShared.Num(v, d);

        static void ResetRoute(Unit e, IEnumerable<Leg> legs)
        {
            e.route = new Route
            {
                legs = legs.Select(l => new Leg { t = l.t, r = l.r, c = l.c, time = l.time, final = l.final }).ToList(),
                legIdx = 0, pts = null, ptIdx = 0, suffix = null, version = -1, waitLeft = null,
            };
        }

        static bool IsLeader(Unit p)
            => p.isBoss || Convert.ToString(KitShared.Get(p.def, "rank"), System.Globalization.CultureInfo.InvariantCulture) == "BOSS";

        static bool IsMachine(Unit p)
            => KitShared.Get(p.def, "tags") is List<object> tags && tags.Contains("machine");

        static bool CanBoard(Unit e, Unit p)
        {
            if (ReferenceEquals(p, e) || !p.alive || !p.deployed || p.hidden || p.mem.ContainsKey("carrier")) return false;
            if (IsLeader(p) || IsMachine(p) || p.motion == "FLY") return false;
            return DetMath.Hypot(p.x - e.x, p.y - e.y) <= BOARD_RADIUS + 1e-9;
        }

        static void Unload(Battle b, Unit e, EnemyAbility a)
        {
            foreach (var p in a.passengers)
            {
                if (p.mem.TryGetValue("carrier", out var cv) && ReferenceEquals(cv, e)) p.mem.Remove("carrier");
                if (!p.alive) continue;
                if (a.camel)
                {
                    // 上船顺序（先 x 后 y）；只用战场既有的随机流
                    p.x = e.x + b.rng.Range(-UNLOAD_HALF, UNLOAD_HALF);
                    p.y = e.y + b.rng.Range(-UNLOAD_HALF, UNLOAD_HALF);
                }
                else
                {
                    p.x = Math.Floor(e.x + 0.5);
                    p.y = Math.Floor(e.y + 0.5);
                }
                b.ClampPos(p);
                // 木驮兽把乘客的路径换成自己剩余路径（[ASSUMED] “越长尘” 保留乘客自己的）
                var r = a.camel ? e.route : p.route;
                var legs = r?.legs ?? new List<Leg>();
                int i = r != null && r.legIdx >= 0 ? r.legIdx : 0;
                // [ASSUMED] 跳过进行中的检查点等待
                if (i < legs.Count && legs[i].t == "wait") i++;
                ResetRoute(p, legs.Skip(i));
                p.swing = false;
                p.atkStandUntil = double.NegativeInfinity;
                b.SetHidden(p, false);
            }
            a.passengers = new List<Unit>();
            a.seats = 0;
        }

        /// <summary>一个载客能力；`camel` 选用木驮兽规则（速度、方格卸客、路径替换）。</summary>
        public static EnemyAbility PassengerBus(EnemyAbilities ab, bool camel = false)
        {
            double max = EnemyContent.T(ab, camel ? "bus.max_cnt" : "Bus.max_cnt", "bus.max_cnt", "Bus.max_cnt")
                         ?? (camel ? 5 : 4);
            double speed = EnemyContent.T(ab, "bus.move_speed") ?? -0.2;
            return new EnemyAbility
            {
                camel = camel,
                spawn = (ctx, b, e, a, ab2) =>
                {
                    if (camel)
                    {
                        e.mem["moveSpeedFloor"] = CAMEL_SPEED_FLOOR;
                        e.MarkDirty();
                    }
                    return null;
                },
                tick = (b, e, a, dt) =>
                {
                    // 被隐藏的乘客仍可能被不查 hidden 的东西移除 —— 让出座位
                    a.passengers = a.passengers.Where(p =>
                    {
                        if (p.alive && p.mem.TryGetValue("carrier", out var cv) && ReferenceEquals(cv, e)) return true;
                        if (p.mem.TryGetValue("carrier", out var cv2) && ReferenceEquals(cv2, e)) p.mem.Remove("carrier");
                        return false;
                    }).ToList();
                    bool picking = EnemyContent.CanCast(e, false, b)
                        && !(e.s.flags.TryGetValue("freeze", out var fz) && fz)
                        && !(e.s.flags.TryGetValue("sleep", out var sl) && sl)
                        && !(e.s.flags.TryGetValue("levitate", out var lv) && lv);
                    if (picking)
                    {
                        foreach (var p in b.enemies)
                        {
                            if (a.passengers.Count >= max) break;
                            if (!CanBoard(e, p)) continue;
                            p.mem["carrier"] = e;
                            p.swing = false;
                            b.CutAttackStand(p);
                            b.SetHidden(p, true);
                            a.passengers.Add(p);
                        }
                    }
                    foreach (var p in a.passengers)
                    {
                        p.x = e.x;
                        p.y = e.y;
                        p.moving = false;
                    }
                    if (camel && Math.Abs(a.seats - a.passengers.Count) > 1e-9)
                    {
                        a.seats = a.passengers.Count;
                        // 一条被替换的 buff，所以削减相加：mul = max(0, 1 + n·bus.move_speed)，不是 0.8^n
                        b.AddBuff(e, M("key", "ab:busSpeed", "persist", true,
                            "mods", M("moveMul", Math.Max(0, 1 + speed * a.seats))));
                    }
                    return null;
                },
                death = (ctx, b, e, a, ab2) => { Unload(b, e, a); return null; },
            };
        }
    }
}
