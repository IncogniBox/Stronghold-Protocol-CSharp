// Stronghold.Sim / BossPlates.cs
//
// 逐行移植自 public/js/ui/bossPlates.js 的纯逻辑：领袖回合结束判定（bossRoundOver）、这一刻该出哪张结束板
//（endPlateOf）、最终攻势的行（finalPlateRows）、行的 Y 坐标（finalRowsY）、领袖头像（bossIconOf）与四个时长常量。
// 画板本体留在宿主；bosses 表与 enemies 查表由宿主注入。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class BossPlates
    {
        public const double FINAL_PLATE_MS = 3300;
        public const double CORE_PLATE_MS = 2500;
        public const double END_PLATE_MS = 2500;
        public const double LEAVE_MS = 250;
        public const double NODE_Y = 202;

        /// <summary>结局面板要预载的官方美术（settle/* 与 hudPanel/*）。</summary>
        public static readonly List<string> PLATE_ART = new List<string>
        {
            "settle/round_info_boss_icon", "settle/round_info_boss_icon_sp",
            "settle/round_info_boss_complete", "settle/round_info_boss_complete_sp",
            "settle/settlemen_personal_fail", "hudPanel/icon_hp", "hudPanel/icon_warn",
        };

        /// <summary>全尺寸纹章在本地美术清单里的名字（leader / core）。</summary>
        public static readonly Dictionary<string, object> HD_CRESTS = KitShared.M(
            "leader", "icon_boss_normal_white", "core", "boss_sp_icon");

        /// <summary>结局面板主美术的门。</summary>
        public static readonly ArtPreloadGate PlateGate = new ArtPreloadGate();
        /// <summary>全尺寸纹章的门（本地清单到位后才试）。</summary>
        public static readonly ArtPreloadGate HdGate = new ArtPreloadGate();

        /// <summary>`preloadBossPlateArt`：没有 Image / 已取过时什么都不做。</summary>
        public static bool PreloadBossPlateArt(IList<string> urls, bool hasImage = true)
            => PlateGate.Preload(urls, hasImage);

        /// <summary>
        /// `bossPlateArtReady`：顺手试一次全尺寸纹章（本地清单在、且还没取过时才试），返回结局面板主美术是否到齐。
        /// </summary>
        public static bool BossPlateArtReady(bool hasLocal, IList<string> hdUrls, bool hasImage = true)
        {
            if (hasLocal) HdGate.Preload(hdUrls, hasImage);
            return PlateGate.Ready;
        }

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static bool Truthy(object v) => Json.Truthy(v);

        static double Num(object v) => TestDock.JsNumber(v);

        /// <summary>领袖回合的战斗是否结束：领袖 0 HP 立刻算；否则倒计时清零且场上全部静默。</summary>
        public static bool BossRoundOver(Dictionary<string, object> pub)
        {
            object bossHp = Get(pub, "bossHp");
            if (!Truthy(bossHp)) return false;
            if (Num(Get(bossHp as Dictionary<string, object>, "hp")) <= 0) return true;
            var fields = Get(pub, "fields") as List<object> ?? new List<object>();
            return !Truthy(Get(pub, "deadline")) && fields.Count > 0
                && fields.All(f => !Truthy(Get(f as Dictionary<string, object>, "live")));
        }

        /// <summary>该出哪张结束板：allClear / coreFail / abort / null。</summary>
        public static string EndPlateOf(string phase, Dictionary<string, object> pub)
        {
            if (phase == Phase.HIDDEN_CORE && BossRoundOver(pub))
                return Num(Get(Get(pub, "bossHp") as Dictionary<string, object>, "hp")) <= 0 ? "allClear" : "coreFail";
            if (phase == Phase.FINAL_ASSAULT && BossRoundOver(pub)
                && Num(Get(Get(pub, "bossHp") as Dictionary<string, object>, "hp")) > 0) return "abort";
            var players = Get(pub, "players") as List<object> ?? new List<object>();
            if (phase == Phase.SETTLE && players.Count > 0
                && players.All(p => Get(p as Dictionary<string, object>, "alive") is bool a && !a)) return "abort";
            return null;
        }

        /// <summary>最终攻势的行：每个还活着的玩家与他带来的 LP（座位序），以及合并池（teamLp 未到时用行和）。</summary>
        public static Dictionary<string, object> FinalPlateRows(Dictionary<string, object> pub)
        {
            var rows = new List<object>();
            double sum = 0;
            foreach (var p in GameLogicShared.SortedPlayers(pub))
            {
                if (p == null) continue;
                if (Get(p, "alive") is bool alive && !alive) continue;
                double lp = Math.Max(0, NumOr0(Get(p, "lp")));
                sum += lp;
                rows.Add(new Dictionary<string, object>(StringComparer.Ordinal) { ["player"] = p, ["lp"] = lp });
            }
            object teamLp = Get(pub, "teamLp");
            double total = teamLp is double tl && !double.IsNaN(tl) && !double.IsInfinity(tl) ? Math.Max(0, tl) : sum;
            return new Dictionary<string, object>(StringComparer.Ordinal) { ["rows"] = rows, ["total"] = total };
        }

        static double NumOr0(object v)
        {
            double n = Num(v);
            return double.IsNaN(n) ? 0 : n;
        }

        /// <summary>行高（设计像素，从板顶算）：超过 4 行时挤进 312，否则 104。</summary>
        public static List<object> FinalRowsY(object n)
        {
            double raw = Num(n);
            double k = double.IsNaN(raw) ? 0 : Math.Truncate(raw);
            k = Math.Max(0, k);
            double gap = k > 4 ? Math.Floor(312 / (k - 1)) : 104;
            var ys = new List<object>();
            for (int i = 0; i < (int)k; i++)
                ys.Add(Math.Floor(NODE_Y + (i - (k - 1) / 2) * gap + 0.5));  // Math.round
            return ys;
        }

        /// <summary>领袖头像：只认 bosses 表的 enemyKey（0.4 去掉了按 enemy id 的回退），否则 null。</summary>
        public static string BossIconOf(object bossId, object assets, Func<object, object> getBoss)
        {
            var b = Truthy(bossId) && getBoss != null ? getBoss(bossId) as Dictionary<string, object> : null;
            object key = Get(b, "enemyKey");
            return Truthy(key) ? AssetUrls.EnemyIconUrl(assets, DataUtils.JsString(key)) : null;
        }
    }
}
