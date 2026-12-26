// Stronghold.Sim / PanelReads.cs
//
// 逐行移植自 public/js/ui/extensions.js 里 `panelContext` 的**只读读数**几格：
//   * `ctx.me.snapshot()` —— playerId / name / room 的展示面（mySeat / spectating / mods）；
//   * `ctx.me.voice` —— 设置库里的全局配音 + 逐干员覆盖（第二个读者再收窄一次）；
//   * `ctx.net.status()` —— 连接快照的规范化；
//   * `ctx.net.transport()` —— `welcome.transport` 的规范化（拿不到就是 null + 一行原因）；
//   * `ctx.battle.damage()` —— 逐单位 / 逐玩家伤害累计的规范化（冻结到第二层的形状）。
// 纯逻辑：数据由宿主注入，函数本身不碰 store / net / DOM。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class PanelReads
    {
        static readonly Regex VOICE_CHAR_ID_RE = new Regex("^char_[0-9]+_[a-z0-9]+$", RegexOptions.CultureInvariant);

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        /// <summary>JS 的 `typeof v === 'object'` 的那一半：数组也算对象（但没有可读属性）。</summary>
        static Dictionary<string, object> ObjOrNull(object v)
        {
            if (v is Dictionary<string, object> d) return d;
            if (v is List<object>) return new Dictionary<string, object>(StringComparer.Ordinal);
            return null;
        }

        /// <summary>JS 的 `Number(v)`（读数里的 num 助手）。</summary>
        static double JsNumber(object v)
        {
            if (v == null) return 0;
            if (v is bool b) return b ? 1 : 0;
            if (v is double d) return d;
            if (v is string s)
            {
                string t = s.Trim();
                if (t.Length == 0) return 0;
                return double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out var p) ? p : double.NaN;
            }
            if (v is List<object> l)
            {
                if (l.Count == 0) return 0;
                if (l.Count == 1) return JsNumber(l[0]);
                return double.NaN;
            }
            return double.NaN;
        }

        static double NumOrZero(object v)
        {
            double n = JsNumber(v);
            return double.IsNaN(n) || double.IsInfinity(n) ? 0 : n;
        }

        /// <summary>`Number.isFinite(v)`：只有数值（不是能转成数值的字符串）才算。</summary>
        static bool IsFiniteNum(object v) => v is double d && !double.IsNaN(d) && !double.IsInfinity(d);

        /// <summary>
        /// `ctx.me.snapshot()`：一次 `store.get()` 取全的三样读数 —— 只带展示面的房间快照。
        /// </summary>
        public static Dictionary<string, object> ReadMe(object state)
        {
            var snap = state != null && Json.Truthy(state) ? ObjOrNull(state) : null;
            if (snap == null) snap = new Dictionary<string, object>(StringComparer.Ordinal);
            var me = ObjOrNull(Get(snap, "me"));
            string meId = Get(me, "playerId") is string pid && pid.Length > 0 ? pid : null;
            string meName = Get(me, "name") is string pn && pn.Length > 0 ? pn : null;
            var rawRoom = ObjOrNull(Get(snap, "room"));
            object roomOut = null;
            if (rawRoom != null)
            {
                var seats = Get(rawRoom, "seats") as List<object>;
                int seatIdx = seats == null ? -1 : SeatsIndexOf(seats, meId);
                bool spectating = false;
                if (Get(rawRoom, "spectators") is List<object> spectators)
                {
                    foreach (var s in spectators)
                    {
                        var sd = s as Dictionary<string, object>;
                        if (sd != null && meId != null && Get(sd, "playerId") is string sp && sp == meId) { spectating = true; break; }
                    }
                }
                object mods = null;
                if (Get(rawRoom, "mods") is List<object> modList) mods = new List<object>(modList);
                roomOut = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["code"] = Get(rawRoom, "code") is string code ? code : null,
                    ["mode"] = Get(rawRoom, "mode") is string mode ? mode : null,
                    ["difficulty"] = Get(rawRoom, "difficulty") is string diff ? diff : null,
                    ["inMatch"] = Json.Truthy(Get(rawRoom, "inMatch")),
                    ["mySeat"] = seatIdx >= 0 ? (object)(double)seatIdx : null,
                    ["spectating"] = spectating,
                    ["mods"] = mods,
                };
            }
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["playerId"] = meId,
                ["name"] = meName,
                ["room"] = roomOut,
            };
        }

        static int SeatsIndexOf(List<object> seats, string meId)
        {
            for (int i = 0; i < seats.Count; i++)
            {
                var s = seats[i] as Dictionary<string, object>;
                if (s == null) continue;
                if (meId != null && Get(s, "playerId") is string pid && pid == meId) return i;
            }
            return -1;
        }

        /// <summary>
        /// `ctx.me.voice`：设置库里的 `{ global, byChar }`；设置库没注入 / 不成形时整格 null，
        /// 逐干员覆盖里形状不对的键与不在 `VOICE_PICKS` 里的值都不进快照。
        /// </summary>
        public static Dictionary<string, object> ReadVoice(object settingsState)
        {
            var s = ObjOrNull(settingsState);
            if (s == null) return null;
            var byChar = new Dictionary<string, object>(StringComparer.Ordinal);
            if (Get(s, "voiceOverrides") is Dictionary<string, object> raw)
            {
                foreach (var kv in raw)
                {
                    if (!VOICE_CHAR_ID_RE.IsMatch(kv.Key)) continue;
                    if (!(kv.Value is string lang) || Array.IndexOf(UiSettings.VOICE_PICKS, lang) < 0) continue;
                    byChar[kv.Key] = lang;
                }
            }
            string global = Get(s, "voiceLang") is string vl && Array.IndexOf(UiSettings.VOICE_LANGS, vl) >= 0 ? vl : null;
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["global"] = global,
                ["byChar"] = byChar,
            };
        }

        /// <summary>`ctx.net.status()`：连接快照的规范化；拿不到（不成形）就是 null。</summary>
        public static Dictionary<string, object> NetStatus(object snapshot)
        {
            var snap = snapshot as Dictionary<string, object>;
            if (snap == null || !(Get(snap, "status") is string status)) return null;
            object lastError = null;
            object rawErr = Get(snap, "lastError");
            var err = ObjOrNull(rawErr);
            if (err != null && Json.Truthy(rawErr))
            {
                lastError = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["code"] = Get(err, "code") is string code ? code : null,
                    ["text"] = Get(err, "text") is string text ? text : null,
                };
            }
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["status"] = status,
                ["attempt"] = IsFiniteNum(Get(snap, "attempt")) ? Get(snap, "attempt") : (object)0.0,
                ["retryAt"] = IsFiniteNum(Get(snap, "retryAt")) ? Get(snap, "retryAt") : (object)0.0,
                ["ping"] = IsFiniteNum(Get(snap, "ping")) ? Get(snap, "ping") : null,
                ["lastError"] = lastError,
            };
        }

        /// <summary>
        /// `ctx.net.transport()`：`welcome.transport` 的规范化。拿不到时返回 null 并把原因写进
        /// <paramref name="gap"/>（`absent` = 没有这一格 / `bad-max` = `maxPayload` 不成形）。
        /// </summary>
        public static Dictionary<string, object> NetTransport(object welcome, out string gap)
        {
            gap = null;
            if (welcome == null) return null;
            if (welcome is bool wb && !wb) return null;
            if (welcome is double wd && wd == 0) return null;
            if (welcome is string ws && ws.Length == 0) return null;
            object raw = Get(welcome as Dictionary<string, object>, "transport");
            if (!(raw is Dictionary<string, object> rawDict))
            {
                gap = "absent";
                return null;
            }
            object maxPayload = Get(rawDict, "maxPayload");
            if (!IsFiniteNum(maxPayload) || (double)maxPayload < 0)
            {
                gap = "bad-max";
                return null;
            }
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["deflate"] = Get(rawDict, "deflate") is bool deflate ? (object)deflate : null,
                ["params"] = Get(rawDict, "params") is string prms ? prms : null,
                ["maxPayload"] = maxPayload,
                ["threshold"] = IsFiniteNum(Get(rawDict, "threshold")) ? Get(rawDict, "threshold") : null,
            };
        }

        /// <summary>
        /// `ctx.battle.damage()`：逐玩家 / 逐单位的伤害累计。snapshot 为 null（没有可读的战斗）→ null 且不是缺件；
        /// 不是对象 → null + `gap = "bad-shape"`（半个读数比没有更危险）。
        /// </summary>
        public static Dictionary<string, object> BattleDamage(object snapshot, out string gap)
        {
            gap = null;
            if (snapshot == null) return null;
            if (!(snapshot is Dictionary<string, object> snap))
            {
                gap = "bad-shape";
                return null;
            }
            var units = new List<object>();
            if (Get(snap, "units") is List<object> unitList)
            {
                foreach (var u in unitList)
                {
                    var ud = ObjOrNull(u);
                    if (ud == null || !Json.Truthy(u)) continue;
                    units.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["id"] = IsInteger(Get(ud, "id")) ? Get(ud, "id") : null,
                        ["uid"] = IsInteger(Get(ud, "uid")) ? Get(ud, "uid") : null,
                        ["defId"] = Get(ud, "defId") is string defId ? defId : null,
                        ["ownerId"] = Get(ud, "ownerId") is string ownerId ? ownerId : null,
                        ["kind"] = Get(ud, "kind") is string kind ? kind : null,
                        ["dmg"] = NumOrZero(Get(ud, "dmg")),
                        ["kills"] = NumOrZero(Get(ud, "kills")),
                        ["heal"] = NumOrZero(Get(ud, "heal")),
                    });
                }
            }
            var players = new List<object>();
            if (Get(snap, "players") is List<object> playerList)
            {
                foreach (var p in playerList)
                {
                    var pd = p as Dictionary<string, object>;
                    if (pd == null || !(Get(pd, "playerId") is string playerId)) continue;
                    players.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["playerId"] = playerId,
                        ["dmg"] = NumOrZero(Get(pd, "dmg")),
                        ["bossDmg"] = NumOrZero(Get(pd, "bossDmg")),
                        ["kills"] = NumOrZero(Get(pd, "kills")),
                        ["heal"] = NumOrZero(Get(pd, "heal")),
                    });
                }
            }
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["battleId"] = Get(snap, "battleId") is string battleId ? battleId : null,
                ["fieldId"] = Get(snap, "fieldId") is string fieldId ? fieldId : null,
                ["kind"] = Get(snap, "kind") is string sk ? sk : null,
                ["authoritative"] = Json.Truthy(Get(snap, "authoritative")),
                ["own"] = Json.Truthy(Get(snap, "own")),
                ["gt"] = NumOrZero(Get(snap, "gt")),
                ["t0"] = NumOrZero(Get(snap, "t0")),
                ["players"] = players,
                ["units"] = units,
            };
        }

        static bool IsInteger(object v) => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && d == Math.Floor(d);
    }
}
